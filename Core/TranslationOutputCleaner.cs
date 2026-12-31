using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WoWTranslateControl.Core;

/// <summary>
/// Limpeza da saída do modelo antes de exibir no jogo e de gravar no cache.
///
/// O modelo pequeno às vezes vaza prefixo de assistente
/// ("Aqui está a tradução: ...") e, no pior caso, entra em loop repetindo
/// só "Aqui está a tradução." dezenas de vezes (print do Alan no World).
/// O prompt já proíbe o prefixo; esta é a segunda defesa, determinística:
///
///   1. remove prefixos conhecidos no começo de cada linha (PT e EN),
///      repetidamente ("Tradução: Aqui está a tradução: texto" → "texto");
///   2. colapsa linhas idênticas repetidas (loop) em uma só;
///   3. se sobrar vazio (saída era só prefixo), devolve "" e quem chama
///      mostra o texto original sem gravar no cache.
///
/// Também é aplicado na leitura do cache, então entradas antigas já
/// envenenadas com o prefixo são limpas sem precisar apagar o cache.json.
/// </summary>
public static class TranslationOutputCleaner
{
    private static readonly Regex Prefix = new(
        @"^\s*(?:aqui\s+est[áa]\s+a\s+tradu[çc][ãa]o|aqui\s+vai\s+a\s+tradu[çc][ãa]o|" +
        @"tradu[çc][ãa]o|here(?:'s|\s+is)\s+the\s+translation|translation|" +
        @"translated\s+text|tradu[çc][ãa]o\s+para\s+(?:portugu[êe]s|ingl[êe]s))\s*[:.\-–—]?\s*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var kept = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            // Prefixo pode vir empilhado; remove até estabilizar.
            string before;
            do
            {
                before = line;
                line = Prefix.Replace(line, "").Trim();
            } while (line != before && line.Length > 0);

            if (line.Length == 0) continue;

            // Loop do modelo: mesma linha repetida vira uma só. A chave
            // ignora pontuação final pra "frase." e "frase" contarem iguais.
            var key = line.TrimEnd('.', '!', '?', '…', ' ');
            if (!seen.Add(key)) continue;

            kept.Add(line);
        }

        return string.Join(" ", kept).Trim();
    }
}
