using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WoWTranslateControl.Core.Pipeline;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core.Providers;

/// <summary>
/// 谷歌免费翻译 Provider（translate.googleapis.com client=gtx 公开端点，无需密钥）。
/// 与插件内置 google_free 走同一公开端点；作为兜底/轻量档位使用。
/// 响应形如 [[["译","orig",null,null,10],["文","text",...]],null,"en",...]。
/// </summary>
public sealed class GoogleFreeProvider : ITranslationProvider
{
    public const string ProviderId = "google-free";

    private readonly AppConfig _cfg;
    private readonly ProviderEntry _entry;

    public GoogleFreeProvider(AppConfig cfg, ProviderEntry entry)
    {
        _cfg = cfg;
        _entry = entry;
    }

    public string Id => ProviderId;

    public async Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
    {
        try
        {
            var url = "https://translate.googleapis.com/translate_a/single" +
                      "?client=gtx&dt=t" +
                      $"&sl={Uri.EscapeDataString(ctx.SourceLang ?? _entry.GoogleSl)}" +
                      $"&tl={Uri.EscapeDataString(ctx.TargetLang ?? _entry.GoogleTl)}" +
                      $"&q={Uri.EscapeDataString(ctx.Text)}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) WoWTranslateControl/3.0");

            using var resp = await ProxyServer.SharedHttp
                .SendAsync(req, Math.Max(10, _cfg.UpstreamTimeoutSec), ct).ConfigureAwait(false);
            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var translated = ParseGoogleResponse(text);
            if (string.IsNullOrEmpty(translated))
            {
                // Página "Sorry..." = bloqueio anti-robô do Google gratuito;
                // mensagem clara em vez de despejar o HTML no log.
                var blocked = text.Contains("<title>Sorry", StringComparison.OrdinalIgnoreCase) ||
                              text.Contains("unusual traffic", StringComparison.OrdinalIgnoreCase);
                return new ProviderReply(false, text, ctx.OriginalText, blocked
                    ? "Google gratuito bloqueou a tradução automática (página Sorry); use o modelo local ou tente mais tarde"
                    : $"não consegui ler a resposta do Google: {Trunc(text)}");
            }
            return new ProviderReply(true, text, translated!, "");
        }
        catch (Exception ex)
        {
            var msg = ex is OperationCanceledException && !ct.IsCancellationRequested
                ? "tempo esgotado no Google gratuito"
                : ex.Message;
            return new ProviderReply(false, "", ctx.OriginalText, msg);
        }
    }

    /// <summary>解析 translate_a/single 响应，拼接所有分段的译文。纯函数，可单测。</summary>
    public static string? ParseGoogleResponse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 1)
                return null;
            if (root[0].ValueKind != JsonValueKind.Array)
                return null;

            var sb = new StringBuilder();
            foreach (var seg in root[0].EnumerateArray())
            {
                if (seg.ValueKind == JsonValueKind.Array && seg.GetArrayLength() > 0 &&
                    seg[0].ValueKind == JsonValueKind.String)
                    sb.Append(seg[0].GetString());
            }
            var s = sb.ToString();
            return string.IsNullOrWhiteSpace(s) ? null : s;
        }
        catch
        {
            return null;
        }
    }

    private static string Trunc(string s) => s.Length <= 120 ? s : s[..120] + "…";
}
