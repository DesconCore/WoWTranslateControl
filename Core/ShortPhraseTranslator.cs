using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WoWTranslateControl.Core;

/// <summary>
/// Tradução determinística de palavras/frases curtas pt-BR → inglês.
///
/// Por que existe: palavra única ("oi", "bora") o modelo pequeno costuma
/// devolver igual, e a checagem de qualidade rejeita a saída ainda em
/// português, então o original saía sem traduzir. Frase um pouco maior
/// ("vamos") o modelo acerta. Aqui as curtas mais comuns traduzem direto,
/// sem gastar o modelo, sem cache e sem passar pela qualidade.
/// Só vale para a mensagem INTEIRA (com pontuação); frase maior com a
/// palavra no meio continua indo para o modelo normalmente.
/// </summary>
public static class ShortPhraseTranslator
{
    // Chaves sem acento, minúsculas, espaços simples.
    private static readonly Dictionary<string, string> Map = new(StringComparer.Ordinal)
    {
        // saudações
        ["oi"] = "hi", ["oii"] = "hi", ["oiii"] = "hi", ["ola"] = "hello",
        ["eai"] = "hey", ["eae"] = "hey", ["opa"] = "hey", ["salve"] = "hey",
        ["falae"] = "hey", ["bom dia"] = "good morning",
        ["boa tarde"] = "good afternoon", ["boa noite"] = "good evening",
        ["tchau"] = "bye", ["flw"] = "bye", ["falou"] = "bye",
        ["ate mais"] = "see you later", ["ate logo"] = "see you soon",
        // agradecimento / cortesia
        ["valeu"] = "thanks", ["vlw"] = "thanks", ["obrigado"] = "thank you",
        ["obrigada"] = "thank you", ["brigado"] = "thanks",
        ["brigada"] = "thanks", ["obg"] = "thanks",
        ["por favor"] = "please", ["pfv"] = "please",
        ["desculpa"] = "sorry", ["desculpe"] = "sorry",
        ["com licenca"] = "excuse me", ["licenca"] = "excuse me",
        ["parabens"] = "congrats", ["boa sorte"] = "good luck",
        ["feliz aniversario"] = "happy birthday",
        // respostas curtas
        ["sim"] = "yes", ["simm"] = "yes", ["nao"] = "no", ["naoo"] = "no",
        ["beleza"] = "alright", ["blz"] = "alright", ["combinado"] = "deal",
        ["fechou"] = "deal", ["entendi"] = "got it", ["entendido"] = "got it",
        ["pronto"] = "ready", ["pronta"] = "ready", ["calma"] = "calm down",
        ["cuidado"] = "careful", ["galera"] = "guys", ["pessoal"] = "guys",
        // grupo / combate
        ["bora"] = "let's go", ["boraa"] = "let's go", ["vamos"] = "let's go",
        ["espera"] = "wait", ["esperem"] = "wait", ["espera ai"] = "wait a sec",
        ["vem"] = "come here", ["venham"] = "come here",
        ["ajuda"] = "help", ["ajudem"] = "help", ["socorro"] = "help me",
        ["preciso de ajuda"] = "I need help", ["me ajuda"] = "help me",
        ["cura"] = "heal me", ["me cura"] = "heal me",
        ["puxa"] = "pull", ["puxem"] = "pull", ["mata"] = "kill it",
        ["matem"] = "kill them", ["convida"] = "invite me",
        ["me convida"] = "invite me", ["chama"] = "call me",
        ["corre"] = "run", ["foge"] = "run away", ["fogem"] = "run away",
        ["volta"] = "come back", ["para"] = "stop", ["segue"] = "follow me",
        ["me segue"] = "follow me", ["fica aqui"] = "stay here",
        ["ja vou"] = "coming", ["estou chegando"] = "I'm coming",
        ["to chegando"] = "I'm coming", ["cheguei"] = "I'm here",
        ["quase morro"] = "I almost died", ["quase morri"] = "I almost died",
        ["morri"] = "I died", ["estou morrendo"] = "I'm dying",
        ["to morrendo"] = "I'm dying", ["me revive"] = "revive me",
        ["revive"] = "revive me", ["levanta"] = "get up",
        ["perigo"] = "danger", ["apanhando"] = "I'm getting beaten up",
    };

    private static readonly Regex ReCore = new(
        @"^(?<lead>[\s\p{P}]*)(?<core>[\p{L}][\p{L}\s']*?)(?<trail>[\s\p{P}]*)$",
        RegexOptions.Compiled);

    /// <summary>
    /// Se a mensagem inteira é uma palavra/frase curta conhecida, devolve a
    /// tradução preservando pontuação e caixa (Oi! → Hi!, BORA → LET'S GO).
    /// </summary>
    public static bool TryTranslate(string? text, out string translated)
    {
        translated = string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var m = ReCore.Match(text.Trim());
        if (!m.Success) return false;
        var core = m.Groups["core"].Value.Trim();
        var key = Normalize(core);
        if (!Map.TryGetValue(key, out var en)) return false;

        // Caixa: TUDO MAIÚSCULO vira maiúsculo; Primeira maiúscula capitaliza.
        if (core.Length > 1 && core == core.ToUpperInvariant())
            en = en.ToUpperInvariant();
        else if (char.IsUpper(core[0]))
            en = char.ToUpperInvariant(en[0]) + en[1..];

        translated = m.Groups["lead"].Value + en + m.Groups["trail"].Value;
        return true;
    }

    private static string Normalize(string s)
    {
        var decomposed = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) ==
                UnicodeCategory.NonSpacingMark)
                continue; // tira acento: olá -> ola, não -> nao
            sb.Append(ch);
        }
        return Regex.Replace(sb.ToString().Trim(), @"\s+", " ");
    }
}
