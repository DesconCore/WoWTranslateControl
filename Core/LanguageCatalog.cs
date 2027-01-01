using System;
using System.Collections.Generic;
using System.Linq;

namespace WoWTranslateControl.Models;

/// <summary>Um idioma do seletor: código interno + códigos de cada serviço.</summary>
public sealed record LanguageOption(
    string Code, string DisplayName,
    string DeepLSource, string DeepLTarget, string MyMemoryCode, string Prefix, string LibreCode = "en");

/// <summary>
/// Catálogo de idiomas do seletor (idioma do servidor × meu idioma).
/// Locales que o cliente WoW 3.3.5 aceita + turco (extra, pedido do
/// Alan; não é locale do cliente). Padrão continua inglês
/// (EUA) → português (Brasil). DeepL: source sem variante, target com
/// variante quando existe. MyMemory: código com região.
/// </summary>
public static class LanguageCatalog
{
    public const string DefaultServer = "en-US";
    public const string DefaultMine = "pt-BR";

    /// <summary>Idioma do servidor: somente inglês (EUA), pedido do Alan.
    /// O seletor "Meu idioma" continua com todas as opções de All.</summary>
    public static readonly IReadOnlyList<LanguageOption> ServerOptions = new[]
    {
        new LanguageOption("en-US", "Inglês (EUA)",        "EN", "EN-US",   "en-US", "[EN]", "en"),
    };

    public static readonly IReadOnlyList<LanguageOption> All = new[]
    {
        new LanguageOption("en-US", "Inglês (EUA)",        "EN", "EN-US",   "en-US", "[EN]", "en"),
        new LanguageOption("en-GB", "Inglês (Reino Unido)","EN", "EN-GB",   "en-GB", "[EN]", "en"),
        new LanguageOption("de-DE", "Alemão",              "DE", "DE",      "de-DE", "[DE]", "de"),
        new LanguageOption("es-ES", "Espanhol (Espanha)",  "ES", "ES",      "es-ES", "[ES]", "es"),
        new LanguageOption("es-MX", "Espanhol (México)",   "ES", "ES-419",  "es-MX", "[ES]", "es"),
        new LanguageOption("fr-FR", "Francês",             "FR", "FR",      "fr-FR", "[FR]", "fr"),
        new LanguageOption("it-IT", "Italiano",            "IT", "IT",      "it-IT", "[IT]", "it"),
        new LanguageOption("ko-KR", "Coreano",             "KO", "KO",      "ko-KR", "[KO]", "ko"),
        new LanguageOption("pt-BR", "Português (Brasil)",  "PT", "PT-BR",   "pt-BR", "[PT]", "pt"),
        new LanguageOption("ru-RU", "Russo",               "RU", "RU",      "ru-RU", "[RU]", "ru"),
        new LanguageOption("zh-CN", "Chinês simplificado", "ZH", "ZH-HANS", "zh-CN", "[ZH]", "zh"),
        new LanguageOption("zh-TW", "Chinês tradicional",  "ZH", "ZH-HANT", "zh-TW", "[ZH]", "zt"),
        new LanguageOption("tr-TR", "Turco",               "TR", "TR",      "tr-TR", "[TR]", "tr"),
    };

    /// <summary>Acha pelo locale do jogo; aceita códigos antigos
    /// ("en", "es", "zh") migrando pra variante padrão do cliente.</summary>
    public static LanguageOption? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var c = code.Trim();
        var exact = All.FirstOrDefault(l =>
            string.Equals(l.Code, c, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(l.MyMemoryCode, c, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;
        return c.ToLowerInvariant() switch
        {
            "en" => Find("en-US"),
            "de" => Find("de-DE"),
            "es" => Find("es-ES"),
            "fr" => Find("fr-FR"),
            "it" => Find("it-IT"),
            "ko" => Find("ko-KR"),
            "pt" => Find("pt-BR"),
            "ru" => Find("ru-RU"),
            "zh" => Find("zh-CN"),
            "tr" => Find("tr-TR"),
            _ => null,
        };
    }

    /// <summary>Servidor é sempre inglês (EUA): qualquer código salvo
    /// de versões anteriores (turco, alemão etc.) volta pra en-US.</summary>
    public static LanguageOption ServerOrDefault(string? code) =>
        Find(DefaultServer)!;

    public static LanguageOption MineOrDefault(string? code) =>
        Find(code) ?? Find(DefaultMine)!;

    /// <summary>Par padrão do fork: servidor inglês (EUA ou Reino Unido), meu idioma pt-BR.
    /// Atalhos/detecção pt-BR só valem neste par.</summary>
    public static bool IsPtEnPair(string? server, string? mine) =>
        ServerOrDefault(server).Code.StartsWith("en-") && MineOrDefault(mine).Code == "pt-BR";

    /// <summary>Prefixo automático tipo [PT]/[ES] (prefixo personalizado
    /// do usuário não é mexido).</summary>
    public static bool IsAutoPrefix(string? prefix) =>
        All.Any(l => l.Prefix == (prefix ?? "").Trim());
}
