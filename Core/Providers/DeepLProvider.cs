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
/// DeepL pela API oficial (https://developers.deepl.com), com a chave do
/// próprio usuário. Nada de raspar o site deepl.com nem contornar anti-bot:
/// sem chave de API, este provedor simplesmente não funciona.
///
/// Endpoint automático pelo formato da chave:
///   chave terminando em ":fx"  → plano Free  → api-free.deepl.com
///   qualquer outra chave       → plano Pro   → api.deepl.com
///
/// Direções do fork: entrada EN→PT-BR, saída PT→EN (EN-US).
/// Os placeholders do pipeline (⟦Pn⟧ link protegido, ⟦Gn⟧ termo do
/// glossário) viram tags XML &lt;wtcN/&gt; com tag_handling=xml, que o
/// DeepL preserva, e voltam ao formato original na resposta — o Restore
/// do GlossaryApplier continua valendo igual aos outros provedores.
/// </summary>
public sealed class DeepLProvider : ITranslationProvider
{
    public const string ProviderId = "deepl";

    private readonly AppConfig _cfg;
    private readonly ProviderEntry _entry;

    public DeepLProvider(AppConfig cfg, ProviderEntry entry)
    {
        _cfg = cfg;
        _entry = entry;
    }

    public string Id => ProviderId;

    /// <summary>Chave do plano Free termina em ":fx" (documentação DeepL).</summary>
    public static bool IsFreeKey(string apiKey) =>
        apiKey.TrimEnd().EndsWith(":fx", StringComparison.OrdinalIgnoreCase);

    public static string EndpointFor(string apiKey) =>
        IsFreeKey(apiKey)
            ? "https://api-free.deepl.com/v2/translate"
            : "https://api.deepl.com/v2/translate";

    public static string PlanLabel(string apiKey) =>
        string.IsNullOrWhiteSpace(apiKey) ? "sem chave"
        : IsFreeKey(apiKey) ? "DeepL Free" : "DeepL Pro";

    public async Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
    {
        var key = _entry.ApiKey.Trim();
        if (key.Length == 0)
            return new ProviderReply(false, "", ctx.OriginalText,
                "DeepL sem chave de API: abra Gerenciar serviços e cole sua chave DeepL");

        try
        {
            var body = BuildRequest(ctx);
            using var content = new ByteArrayContent(body);
            content.Headers.ContentType = new("application/json");
            using var req = new HttpRequestMessage(HttpMethod.Post, EndpointFor(key))
            {
                Content = content
            };
            req.Headers.Authorization = new("DeepL-Auth-Key", key);

            using var resp = await ProxyServer.SharedHttp
                .SendAsync(req, _cfg.UpstreamTimeoutSec, ct).ConfigureAwait(false);
            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
                return new ProviderReply(false, text, ctx.OriginalText,
                    DescribeError((int)resp.StatusCode, text));

            var translated = ExtractText(text);
            if (string.IsNullOrWhiteSpace(translated))
                return new ProviderReply(false, text, ctx.OriginalText,
                    $"resposta do DeepL sem translations[0].text: {Trunc(text)}");
            return new ProviderReply(true, text, RestorePlaceholders(translated), "");
        }
        catch (Exception ex)
        {
            var msg = ex is OperationCanceledException && !ct.IsCancellationRequested
                ? $"tempo esgotado no DeepL ({_cfg.UpstreamTimeoutSec}s)"
                : ex.Message;
            return new ProviderReply(false, "", ctx.OriginalText, msg);
        }
    }

    internal byte[] BuildRequest(TranslationContext ctx)
    {
        // Saída (jogador falando português): PT → EN-US.
        // Entrada: EN → PT-BR. SourceLang/TargetLang do contexto mandam.
        var outgoing = ctx.TargetLang == "en";
        var source = outgoing ? "PT" : "EN";
        var target = outgoing ? "EN-US" : "PT-BR";

        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WritePropertyName("text");
            w.WriteStartArray();
            w.WriteStringValue(ProtectPlaceholders(ctx.Text));
            w.WriteEndArray();
            w.WriteString("source_lang", source);
            w.WriteString("target_lang", target);
            w.WriteString("tag_handling", "xml");
            w.WriteBoolean("preserve_formatting", true);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    // ⟦P0⟧ / ⟦G3⟧ → <wtcP0/> / <wtcG3/> (tag XML que o DeepL não traduz).
    private static readonly Regex PlaceholderRx =
        new(@"⟦([PG]\d+)⟧", RegexOptions.Compiled);
    private static readonly Regex TagRx =
        new(@"<\s*wtc([PG]\d+)\s*/\s*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    internal static string ProtectPlaceholders(string text) =>
        PlaceholderRx.Replace(text, m => $"<wtc{m.Groups[1].Value}/>");

    internal static string RestorePlaceholders(string text) =>
        TagRx.Replace(text, m => $"⟦{m.Groups[1].Value.ToUpperInvariant()}⟧");

    private static string? ExtractText(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("translations", out var tr) &&
                tr.ValueKind == JsonValueKind.Array && tr.GetArrayLength() > 0 &&
                tr[0].TryGetProperty("text", out var t))
                return t.GetString();
        }
        catch { }
        return null;
    }

    private static string DescribeError(int status, string body) => status switch
    {
        400 => $"DeepL recusou o pedido (400): {Trunc(body)}",
        403 => "DeepL recusou a chave (403): chave inválida ou de outro plano — confira em Gerenciar serviços",
        404 => "DeepL não achou o recurso (404): confira se a chave é Free (:fx) ou Pro",
        413 => "DeepL: mensagem grande demais (413)",
        429 => "DeepL: muitas requisições, aguarde um pouco (429)",
        456 => "DeepL: cota do plano esgotada (456) — o fallback local assume",
        503 => "DeepL indisponível no momento (503)",
        _ => $"DeepL respondeu HTTP {status}: {Trunc(body)}",
    };

    /// <summary>
    /// Teste da chave pela janela de serviços: traduz uma frase curta e
    /// devolve texto pronto pra mostrar (plano detectado + resultado).
    /// </summary>
    public static async Task<string> TestKeyAsync(string apiKey, int timeoutSec)
    {
        var key = apiKey.Trim();
        if (key.Length == 0) return "Cole a chave de API do DeepL primeiro.";
        try
        {
            var json = "{\"text\":[\"Hello, how are you?\"],\"source_lang\":\"EN\",\"target_lang\":\"PT-BR\"}";
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var req = new HttpRequestMessage(HttpMethod.Post, EndpointFor(key))
            {
                Content = content
            };
            req.Headers.Authorization = new("DeepL-Auth-Key", key);
            using var resp = await ProxyServer.SharedHttp
                .SendAsync(req, timeoutSec, CancellationToken.None).ConfigureAwait(false);
            var text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return DescribeError((int)resp.StatusCode, text);
            var translated = ExtractText(text);
            return translated == null
                ? $"Resposta inesperada do DeepL: {Trunc(text)}"
                : $"OK ({PlanLabel(key)}): \"Hello, how are you?\" → \"{translated}\"";
        }
        catch (Exception ex)
        {
            return $"Falha ao falar com o DeepL: {ex.Message}";
        }
    }

    private static string Trunc(string s) => s.Length <= 120 ? s : s[..120] + "…";
}
