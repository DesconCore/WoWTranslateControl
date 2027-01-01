using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using WoWTranslateControl.Core.Pipeline;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core.Providers;

/// <summary>
/// LibreTranslate rodando no próprio PC (self-hosted, gratuito e sem
/// limite): POST {URL}/translate {"q","source","target","format":"text"}
/// -> {"translatedText"}. URL padrão http://localhost:5000, configurável
/// em Gerenciar serviços; chave opcional (só se o servidor local exigir).
/// Se o servidor local estiver fechado, erro em pt-BR e a reserva
/// (DeepL/MyMemory) assume.
/// </summary>
public sealed class LibreTranslateProvider : ITranslationProvider
{
    public const string ProviderId = "libretranslate";
    public const string DefaultUrl = "http://localhost:5000";

    private readonly AppConfig _cfg;
    private readonly ProviderEntry _entry;

    public LibreTranslateProvider(AppConfig cfg, ProviderEntry entry)
    {
        _cfg = cfg;
        _entry = entry;
    }

    public string Id => ProviderId;

    public static string NormalizeUrl(string? url)
    {
        var u = (url ?? "").Trim().TrimEnd('/');
        if (u.Length == 0) return DefaultUrl;
        if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            u = "http://" + u;
        return u;
    }

    public async Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
    {
        var src = LanguageCatalog.Find(ctx.SourceLang) ??
                  LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage);
        var dst = LanguageCatalog.Find(ctx.TargetLang) ??
                  LanguageCatalog.MineOrDefault(_cfg.MyLanguage);
        try
        {
            var (status, body) = await SendAsync(
                ProtectPlaceholders(ctx.Text), src.LibreCode, dst.LibreCode,
                NormalizeUrl(_entry.BaseUrl), (_entry.ApiKey ?? "").Trim(),
                _cfg.ProviderTimeoutSec, ct).ConfigureAwait(false);
            var (ok, translated, error) = ParseResponse(status, body);
            if (!ok) return new ProviderReply(false, body, ctx.OriginalText, error);
            var joined = RestorePlaceholders(translated.Trim());
            if (joined.Length == 0)
                return new ProviderReply(false, body, ctx.OriginalText,
                    "resposta do LibreTranslate sem tradução");
            return new ProviderReply(true, body, joined, "");
        }
        catch (Exception ex)
        {
            return new ProviderReply(false, "", ctx.OriginalText, FriendlyError(ex, _entry.BaseUrl));
        }
    }

    private static string FriendlyError(Exception ex, string? url) =>
        ex is HttpRequestException or IOException
            ? $"LibreTranslate não respondeu em {NormalizeUrl(url)} (o servidor local está aberto?)"
            : ex.Message;

    private static async Task<(int Status, string Body)> SendAsync(
        string text, string source, string target, string baseUrl, string apiKey,
        int timeoutSec, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("q", text);
            w.WriteString("source", source);
            w.WriteString("target", target);
            w.WriteString("format", "text");
            if (apiKey.Length > 0) w.WriteString("api_key", apiKey);
            w.WriteEndObject();
        }
        using var req = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/translate")
        {
            Content = new StringContent(Encoding.UTF8.GetString(ms.ToArray()),
                Encoding.UTF8, "application/json"),
        };
        using var resp = await ProxyServer.SharedHttp.SendAsync(req, timeoutSec, ct).ConfigureAwait(false);
        return ((int)resp.StatusCode, await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }

    internal static (bool Ok, string Text, string Error) ParseResponse(int httpStatus, string body)
    {
        string translated = "", error = "";
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("translatedText", out var t))
                translated = t.GetString() ?? "";
            if (root.TryGetProperty("error", out var e))
                error = e.GetString() ?? "";
        }
        catch { /* corpo não-JSON cai nas mensagens abaixo */ }
        if (httpStatus < 200 || httpStatus >= 300)
            return (false, "", $"LibreTranslate respondeu HTTP {httpStatus}" +
                (error.Length > 0 ? $": {Trunc(error)}" : ""));
        if (string.IsNullOrWhiteSpace(translated))
            return (false, "", $"resposta do LibreTranslate sem tradução: {Trunc(body)}");
        return (true, translated, "");
    }

    private static readonly Regex PlaceholderRx =
        new(@"⟦([PG]\d+)⟧", RegexOptions.Compiled);
    private static readonly Regex TokenRx =
        new(@"WTC_?\s*([PG]\d+)\s*_?\s*WTC", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    internal static string ProtectPlaceholders(string text) =>
        PlaceholderRx.Replace(text, m => $"WTC_{m.Groups[1].Value}_WTC");

    internal static string RestorePlaceholders(string text) =>
        TokenRx.Replace(text, m => $"⟦{m.Groups[1].Value.ToUpperInvariant()}⟧");

    /// <summary>Teste pela janela de serviços: traduz uma frase curta.</summary>
    public static async Task<string> TestAsync(string? url, string? apiKey, int timeoutSec,
        string? serverLanguage = null, string? myLanguage = null)
    {
        var baseUrl = NormalizeUrl(url);
        try
        {
            var src = LanguageCatalog.ServerOrDefault(serverLanguage).LibreCode;
            var dst = LanguageCatalog.MineOrDefault(myLanguage).LibreCode;
            var (status, body) = await SendAsync("Hello, how are you?", src, dst,
                baseUrl, (apiKey ?? "").Trim(), timeoutSec, CancellationToken.None)
                .ConfigureAwait(false);
            var (ok, translated, error) = ParseResponse(status, body);
            return ok
                ? $"OK ({baseUrl}): \"Hello, how are you?\" → \"{translated.Trim()}\""
                : error;
        }
        catch (Exception ex)
        {
            return $"Falha ao falar com o LibreTranslate: {FriendlyError(ex, url)}";
        }
    }

    private static string Trunc(string s) => s.Length <= 120 ? s : s[..120] + "…";
}
