using System;
using System.IO;
using System.Linq;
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
/// Direções: entrada servidor→meu idioma, saída meu idioma→servidor
/// (padrão EN→PT-BR / PT→EN-US; códigos em LanguageCatalog).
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

    /// <summary>Remove espaços/aspas colados junto com a chave (cópia da
    /// página da conta). Nunca registra a chave em log.</summary>
    public static string CleanKey(string apiKey) =>
        new string((apiKey ?? "").Where(c => !char.IsWhiteSpace(c) && c != '"' && c != '\'').ToArray());

    public static string PlanLabel(string apiKey) =>
        string.IsNullOrWhiteSpace(apiKey) ? "sem chave"
        : IsFreeKey(apiKey) ? "DeepL Free" : "DeepL Pro";

    public async Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
    {
        var key = CleanKey(_entry.ApiKey);
        if (key.Length == 0)
            return new ProviderReply(false, "", ctx.OriginalText,
                "DeepL sem chave de API: abra Gerenciar serviços e cole sua chave DeepL");

        try
        {
            // 1ª tentativa: pedido completo (tags XML pros placeholders).
            var (status, text) = await SendAsync(key, EndpointFor(key), BuildRequest(ctx, xml: true), ct).ConfigureAwait(false);
            if (status == 403)
            {
                // Chave Developer/Free nova pode morar no outro host:
                // tenta o endpoint alternativo uma vez antes de desistir.
                var alt = IsFreeKey(key) ? "https://api.deepl.com/v2/translate" : "https://api-free.deepl.com/v2/translate";
                var (s2, t2) = await SendAsync(key, alt, BuildRequest(ctx, xml: true), ct).ConfigureAwait(false);
                if (s2 >= 200 && s2 < 300) { status = s2; text = t2; }
                else if (s2 != 403) { status = s2; text = t2; }
            }
            if (status == 400)
            {
                // 400 costuma ser o tag_handling=xml recusando algo do
                // texto do chat. Repete simples, sem XML: placeholders
                // vão como texto e o Restore continua funcionando.
                var (s3, t3) = await SendAsync(key, EndpointFor(key), BuildRequest(ctx, xml: false), ct).ConfigureAwait(false);
                status = s3; text = t3;
            }
            if (status < 200 || status >= 300)
                return new ProviderReply(false, text, ctx.OriginalText, DescribeError(status, text));
            var translated = ExtractText(text);
            if (string.IsNullOrWhiteSpace(translated))
                return new ProviderReply(false, text, ctx.OriginalText,
                    $"resposta do DeepL sem translations[0].text: {Trunc(text)}");
            return new ProviderReply(true, text, RestorePlaceholders(translated), "");
        }
        catch (Exception ex)
        {
            var msg = ex is OperationCanceledException && !ct.IsCancellationRequested
                ? $"tempo esgotado no DeepL ({_cfg.ProviderTimeoutSec}s)"
                : ex.Message;
            return new ProviderReply(false, "", ctx.OriginalText, msg);
        }
    }

    private async Task<(int Status, string Body)> SendAsync(string key, string url, byte[] body, CancellationToken ct)
    {
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        req.Headers.Authorization = new("DeepL-Auth-Key", key);
        using var resp = await ProxyServer.SharedHttp.SendAsync(req, _cfg.ProviderTimeoutSec, ct).ConfigureAwait(false);
        return ((int)resp.StatusCode, await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }

    internal byte[] BuildRequest(TranslationContext ctx, bool xml = true)
    {
        // SourceLang/TargetLang do contexto mandam (seletor de idiomas);
        // sem eles, padrão do fork: entrada EN→PT-BR, saída PT→EN-US.
        var src = LanguageCatalog.Find(ctx.SourceLang) ??
                  LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage);
        var dst = LanguageCatalog.Find(ctx.TargetLang) ??
                  LanguageCatalog.MineOrDefault(_cfg.MyLanguage);
        var source = src.DeepLSource;
        var target = dst.DeepLTarget;

        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WritePropertyName("text");
            w.WriteStartArray();
            w.WriteStringValue(xml ? ProtectPlaceholders(ctx.Text) : ctx.Text);
            w.WriteEndArray();
            w.WriteString("source_lang", source);
            w.WriteString("target_lang", target);
            if (xml) w.WriteString("tag_handling", "xml");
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

    private static string DescribeError(int status, string body)
    {
        var detail = ExtractMessage(body);
        var suffix = detail.Length > 0 ? $" Motivo do DeepL: {detail}" : "";
        return status switch
        {
            400 => $"DeepL recusou o pedido (HTTP 400, parâmetro inválido).{suffix}",
            401 or 403 => $"DeepL recusou a chave (HTTP {status}): chave inválida, apagada ou de outro plano (Free/Developer termina em :fx). Gere outra em deepl.com e cole em Gerenciar serviços.{suffix}",
            404 => $"DeepL não achou o recurso (HTTP 404): confira o plano da chave.{suffix}",
            413 => "DeepL: mensagem grande demais (HTTP 413)",
            429 or 529 => $"DeepL: muitas requisições, aguarde um pouco (HTTP {status})",
            456 => "DeepL: cota do plano esgotada (HTTP 456) — a reserva local assume",
            503 => "DeepL indisponível no momento (HTTP 503)",
            _ => $"DeepL respondeu HTTP {status}.{suffix}",
        };
    }

    private static string ExtractMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var m))
                return Trunc(m.GetString() ?? "");
        }
        catch { }
        return Trunc(body.Trim());
    }

    /// <summary>
    /// Teste da chave pela janela de serviços: traduz uma frase curta e
    /// devolve texto pronto pra mostrar (plano detectado + resultado).
    /// </summary>
    public static async Task<string> TestKeyAsync(string apiKey, int timeoutSec,
        string? serverLanguage = null, string? myLanguage = null)
    {
        var key = CleanKey(apiKey);
        if (key.Length == 0) return "Cole a chave de API do DeepL primeiro.";
        try
        {
            var src = LanguageCatalog.ServerOrDefault(serverLanguage);
            var dst = LanguageCatalog.MineOrDefault(myLanguage);
            var json = "{\"text\":[\"Hello, how are you?\"],\"source_lang\":\"" +
                       src.DeepLSource + "\",\"target_lang\":\"" + dst.DeepLTarget + "\"}";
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
