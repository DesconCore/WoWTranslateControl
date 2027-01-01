using System;
using System.Collections.Generic;
using System.Linq;

namespace WoWTranslateControl.Models;

/// <summary>Um idioma do seletor: código interno + códigos de cada serviço.</summary>
public sealed record LanguageOption(
    string Code, string DisplayName,
    string DeepLSource, string DeepLTarget, string MyMemoryCode, string Prefix);

/// <summary>
/// Catálogo de idiomas do seletor (idioma do servidor × meu idioma).
/// Padrão continua inglês → português (Brasil), igual ao fork pt-BR.
/// DeepL: source sem variante (PT, EN, ZH), target com variante quando
/// existe (PT-BR, EN-US, ZH-HANS). MyMemory: pt-BR/zh-CN com região.
/// </summary>
public static class LanguageCatalog
{
    public const string DefaultServer = "en";
    public const string DefaultMine = "pt-BR";

    public static readonly IReadOnlyList<LanguageOption> All = new[]
    {
        new LanguageOption("en",    "Inglês",              "EN", "EN-US",   "en",    "[EN]"),
        new LanguageOption("pt-BR", "Português (Brasil)",  "PT", "PT-BR",   "pt-BR", "[PT]"),
        new LanguageOption("es",    "Espanhol",            "ES", "ES",      "es",    "[ES]"),
        new LanguageOption("fr",    "Francês",             "FR", "FR",      "fr",    "[FR]"),
        new LanguageOption("de",    "Alemão",              "DE", "DE",      "de",    "[DE]"),
        new LanguageOption("it",    "Italiano",            "IT", "IT",      "it",    "[IT]"),
        new LanguageOption("ru",    "Russo",               "RU", "RU",      "ru",    "[RU]"),
        new LanguageOption("zh",    "Chinês simplificado", "ZH", "ZH-HANS", "zh-CN", "[ZH]"),
        new LanguageOption("ja",    "Japonês",             "JA", "JA",      "ja",    "[JA]"),
        new LanguageOption("ko",    "Coreano",             "KO", "KO",      "ko",    "[KO]"),
        new LanguageOption("nl",    "Holandês",            "NL", "NL",      "nl",    "[NL]"),
        new LanguageOption("pl",    "Polonês",             "PL", "PL",      "pl",    "[PL]"),
        new LanguageOption("tr",    "Turco",               "TR", "TR",      "tr",    "[TR]"),
        new LanguageOption("uk",    "Ucraniano",           "UK", "UK",      "uk",    "[UK]"),
        new LanguageOption("ar",    "Árabe",               "AR", "AR",      "ar",    "[AR]"),
    };

    /// <summary>Acha pelo código interno (aceita "pt", "zh-CN", caixa alta...).</summary>
    public static LanguageOption? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var c = code.Trim();
        return All.FirstOrDefault(l =>
            string.Equals(l.Code, c, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(l.MyMemoryCode, c, StringComparison.OrdinalIgnoreCase) ||
            (c.Equals("pt", StringComparison.OrdinalIgnoreCase) && l.Code == "pt-BR") ||
            (c.StartsWith("zh", StringComparison.OrdinalIgnoreCase) && l.Code == "zh"));
    }

    public static LanguageOption ServerOrDefault(string? code) =>
        Find(code) ?? Find(DefaultServer)!;

    public static LanguageOption MineOrDefault(string? code) =>
        Find(code) ?? Find(DefaultMine)!;

    /// <summary>Par padrão do fork: servidor inglês, meu idioma pt-BR.
    /// Atalhos/detecção pt-BR só valem neste par.</summary>
    public static bool IsPtEnPair(string? server, string? mine) =>
        ServerOrDefault(server).Code == "en" && MineOrDefault(mine).Code == "pt-BR";

    /// <summary>Prefixo automático tipo [PT]/[ES] (prefixo personalizado
    /// do usuário não é mexido).</summary>
    public static bool IsAutoPrefix(string? prefix) =>
        All.Any(l => l.Prefix == (prefix ?? "").Trim());
}
