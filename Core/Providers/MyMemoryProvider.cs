using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using WoWTranslateControl.Core.Pipeline;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core.Providers;

/// <summary>
/// MyMemory pela API oficial (https://mymemory.translated.net/doc/spec.php),
/// gratuito e sem chave nem cartão:
///   sem e-mail de contato → 5.000 caracteres/dia
///   com e-mail válido (parâmetro de=) → 50.000 caracteres/dia
/// Direções: entrada servidor→meu idioma, saída meu idioma→servidor
/// (padrão EN→PT-BR / PT→EN; códigos em LanguageCatalog).
/// Placeholders ⟦Pn⟧/⟦Gn⟧ viram tokens WTC_Pn_WTC (texto puro, a API não
/// tem tag_handling) e voltam ao formato original na resposta.
/// Cota esgotada/erro → Ok=false com motivo em pt-BR e o ProviderManager
/// o DeepL assume como reserva.
/// </summary>
public sealed class MyMemoryProvider : ITranslationProvider
{
    public const string ProviderId = "mymemory";
    private const string ApiUrl = "https://api.mymemory.translated.net/get";

    private readonly AppConfig _cfg;
    private readonly ProviderEntry _entry;

    public MyMemoryProvider(AppConfig cfg, ProviderEntry entry)
    {
        _cfg = cfg;
        _entry = entry;
    }

    public string Id => ProviderId;

    public static bool IsValidEmail(string email)
    {
        email = (email ?? "").Trim();
        return email.Length >= 5 && email.Contains("@") &&
               email.IndexOf('.', email.IndexOf('@')) > email.IndexOf('@') + 1 &&
               !email.Contains(" ");
    }

    public static string QuotaLabel(string email) =>
        IsValidEmail(email) ? "50.000 caracteres/dia" : "5.000 caracteres/dia (sem e-mail)";

    public async Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
    {
        var email = (_entry.ContactEmail ?? "").Trim();
        if (email.Length > 0 && !IsValidEmail(email))
            return new ProviderReply(false, "", ctx.OriginalText,
                "MyMemory: e-mail de contato inválido em Gerenciar serviços (corrija ou deixe vazio)");

        var src = LanguageCatalog.Find(ctx.SourceLang) ??
                  LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage);
        var dst = LanguageCatalog.Find(ctx.TargetLang) ??
                  LanguageCatalog.MineOrDefault(_cfg.MyLanguage);
        var langpair = src.MyMemoryCode + "|" + dst.MyMemoryCode;
        try
        {
            var parts = new List<string>();
            string lastBody = "";
            foreach (var chunk in SplitChunks(ProtectPlaceholders(ctx.Text)))
            {
                var (status, body) = await SendAsync(chunk, langpair, email, ct).ConfigureAwait(false);
                lastBody = body;
                var (ok, translated, error) = ParseResponse(status, body);
                if (!ok)
                    return new ProviderReply(false, body, ctx.OriginalText, error);
                parts.Add(translated);
            }
            var joined = RestorePlaceholders(string.Join(" ", parts).Trim());
            if (joined.Length == 0)
                return new ProviderReply(false, lastBody, ctx.OriginalText,
                    "resposta do MyMemory sem tradução");
            return new ProviderReply(true, lastBody, joined, "");
        }
        catch (Exception ex)
        {
            var msg = ex is OperationCanceledException && !ct.IsCancellationRequested
                ? $"tempo esgotado no MyMemory ({_cfg.ProviderTimeoutSec}s)"
                : ex.Message;
            return new ProviderReply(false, "", ctx.OriginalText, msg);
        }
    }

    private async Task<(int Status, string Body)> SendAsync(
        string text, string langpair, string email, CancellationToken ct)
    {
        var url = $"{ApiUrl}?q={Uri.EscapeDataString(text)}&langpair={Uri.EscapeDataString(langpair)}";
        if (email.Length > 0) url += $"&de={Uri.EscapeDataString(email)}";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await ProxyServer.SharedHttp.SendAsync(req, _cfg.ProviderTimeoutSec, ct).ConfigureAwait(false);
        return ((int)resp.StatusCode, await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }

    /// <summary>Interpreta a resposta: HTTP, responseStatus, quotaFinished
    /// e avisos no texto (o MyMemory devolve aviso de cota dentro da
    /// "tradução" com status 403/429).</summary>
    internal static (bool Ok, string Text, string Error) ParseResponse(int httpStatus, string body)
    {
        string translated = "", details = "";
        int status = httpStatus;
        bool quotaFinished = false;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("responseData", out var data) &&
                data.TryGetProperty("translatedText", out var t))
                translated = t.GetString() ?? "";
            if (root.TryGetProperty("responseStatus", out var s))
            {
                if (s.ValueKind == JsonValueKind.Number) status = s.GetInt32();
                else int.TryParse(s.GetString(), out status);
            }
            if (root.TryGetProperty("responseDetails", out var d))
                details = d.GetString() ?? "";
            if (root.TryGetProperty("quotaFinished", out var q) &&
                q.ValueKind == JsonValueKind.True)
                quotaFinished = true;
        }
        catch { /* corpo não-JSON cai nas mensagens abaixo */ }

        var probe = (details + " " + translated).ToUpperInvariant();
        if (quotaFinished || probe.Contains("QUOTA") || probe.Contains("MYMEMORY WARNING") ||
            status == 429)
            return (false, "", "MyMemory: limite diário gratuito esgotado (cota) — " +
                "informe um e-mail de contato para 50.000 caracteres/dia; a reserva local assume");
        if (probe.Contains("INVALID EMAIL") || probe.Contains("INVALID DE"))
            return (false, "", "MyMemory: e-mail de contato inválido em Gerenciar serviços");
        if (probe.Contains("INVALID SOURCE LANGUAGE") || probe.Contains("INVALID TARGET LANGUAGE") ||
            probe.Contains("INVALID LANGUAGE PAIR"))
            return (false, "", "MyMemory recusou o par de idiomas (HTTP " + status + ")");
        if (status < 200 || status >= 300 || httpStatus < 200 || httpStatus >= 300)
            return (false, "", $"MyMemory respondeu HTTP {Math.Max(status, httpStatus)}" +
                (details.Length > 0 ? $": {Trunc(details)}" : ""));
        if (string.IsNullOrWhiteSpace(translated))
            return (false, "", $"resposta do MyMemory sem tradução: {Trunc(body)}");
        return (true, translated.Trim(), "");
    }

    // A API aceita ~500 bytes por consulta; chat de WoW é curto, mas
    // mensagem longa é fatiada em pedaços de até 400 caracteres.
    internal static IEnumerable<string> SplitChunks(string text)
    {
        if (text.Length <= 400) { yield return text; yield break; }
        var rest = text;
        while (rest.Length > 400)
        {
            var cut = rest.LastIndexOf(' ', 400);
            if (cut < 100) cut = 400;
            yield return rest[..cut].Trim();
            rest = rest[cut..].Trim();
        }
        if (rest.Length > 0) yield return rest;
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
    public static async Task<string> TestAsync(string email, int timeoutSec,
        string? serverLanguage = null, string? myLanguage = null)
    {
        email = (email ?? "").Trim();
        if (email.Length > 0 && !IsValidEmail(email))
            return "E-mail de contato inválido. Corrija ou deixe vazio (5.000 caracteres/dia).";
        try
        {
            var pair = LanguageCatalog.ServerOrDefault(serverLanguage).MyMemoryCode + "|" +
                       LanguageCatalog.MineOrDefault(myLanguage).MyMemoryCode;
            var url = $"{ApiUrl}?q={Uri.EscapeDataString("Hello, how are you?")}&langpair={Uri.EscapeDataString(pair)}";
            if (email.Length > 0) url += $"&de={Uri.EscapeDataString(email)}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var resp = await ProxyServer.SharedHttp
                .SendAsync(req, timeoutSec, CancellationToken.None).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            var (ok, translated, error) = ParseResponse((int)resp.StatusCode, body);
            return ok
                ? $"OK ({QuotaLabel(email)}): \"Hello, how are you?\" → \"{translated}\""
                : error;
        }
        catch (Exception ex)
        {
            return $"Falha ao falar com o MyMemory: {ex.Message}";
        }
    }

    private static string Trunc(string s) => s.Length <= 120 ? s : s[..120] + "…";
}
