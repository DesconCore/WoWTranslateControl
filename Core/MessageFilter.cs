using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core;

/// <summary>过滤判定结果。</summary>
public sealed record FilterDecision(bool Filtered, string RuleId, string RuleName, string Detail);

/// <summary>
/// 消息过滤引擎（3.0：R1-R6 用户内容规则已随 GS 插件链路移除——
/// Direct 引擎只捕获玩家聊天事件，战斗/拾取等系统播报根本不会进请求）。
/// 保留 R0/R7/R8 内部质检规则与 C0-C8 频道过滤。
/// </summary>
public static class MessageFilter
{
    private static readonly Regex ReMarkupH = new(@"\|H[^|]*\|h", RegexOptions.Compiled);
    // ---- R7 乱码兜底：DLL 编码损坏把非 ASCII 逐字转成 '?'，连续 4+ 个 ? 即损坏文本 ----
    private static readonly Regex ReMangled = new(@"\?{4,}", RegexOptions.Compiled);
    private static readonly Regex ReMarkupT = new(@"\|T[^|]*\|t", RegexOptions.Compiled);
    private static readonly Regex ReMarkupColor = new(@"\|c[0-9a-fA-F]{8}|\|r|\|h", RegexOptions.Compiled);
    private static readonly Regex ReUrl = new(@"https?://\S+", RegexOptions.Compiled);
    // CJK só é usado na checagem de qualidade da saída (modelo devolveu chinês
    // numa tradução pt→en; a regra R8 de entrada é sobre português, não CJK.
    private static readonly Regex ReCjk = new(@"[\u4e00-\u9fff]", RegexOptions.Compiled);
    private static readonly Regex RePlaceholder = new(@"⟦[GP]\d+⟧", RegexOptions.Compiled);
    private static readonly Regex ReWord = new(@"[\p{L}']+", RegexOptions.Compiled);

    // ---- R8 / qualidade de saída: detecção de português (pt-BR) ----
    // Acentos fortes: ã/õ/ç praticamente só existem em português.
    // Acentos comuns: áàâéêíóôú também aparecem em espanhol/francês, valem menos.
    private const string StrongPtAccents = "ãõç";
    private const string CommonAccents = "áàâéêíóôú";

    // Palavras comuns e distintivas do português. Ficam FORA, de propósito:
    //  - ambíguas com inglês: a, no, do, me, as, um, ai;
    //  - iguais em espanhol (mensagem em espanhol DEVE ser traduzida p/ pt-BR):
    //    grupo, para, porque, ajuda, gente, favor, antes, sempre, nunca,
    //    vamos, tanque, dos, todo/toda, cada, sobre, entre, hora, semana.
    private static readonly HashSet<string> PtWords = new(StringComparer.Ordinal)
    {
        "você", "voce", "obrigado", "obrigada", "não", "nao", "então", "entao",
        "alguém", "alguem", "amanhã", "amanha", "missão", "missao", "guilda",
        "preciso", "precisa", "precisamos", "procurando", "procuro", "quero",
        "quer", "quem", "onde", "quando", "também", "tambem", "sim", "já",
        "isso", "esse", "essa", "esses", "essas", "agora", "hoje", "ontem",
        "qualquer", "quanto", "quantos", "muito", "pouco", "mais", "depois",
        "comigo", "com", "sem", "uma", "uns", "umas", "pelo", "pela", "pelos",
        "pelas", "das", "mas", "vem", "vou", "vai", "tem", "têm", "foi",
        "fazer", "jogar", "jogando", "curandeiro", "masmorra", "saque",
        "consegue", "posso", "pode", "valeu", "beleza", "galera", "pessoal",
        "ninguém", "ninguem", "tudo", "bem", "bom", "boa", "noite", "estou",
        "estão", "estao", "são", "sao", "ter", "chegar", "sair", "ficar",
        "falar", "dizer", "achar", "coisa", "vezes", "mesmo", "mesma", "outro",
        "outra", "algum", "alguma", "nenhum", "nenhuma", "até", "ate", "perto",
        "longe", "fora", "cima", "baixo", "atrás", "atras", "sozinho",
        "sozinha", "pronto", "pronta", "certo", "errado", "forte", "fraco",
        "pequeno", "novo", "nova", "velho", "primeiro", "melhor", "pior",
        "maior", "cheio", "vazio", "livre",
        "eai", "eae", "opa", "salve", "falae", "blz", "vlw", "obg", "pfv", "pq", "tbm", "hj", "agr", "dps", "qnd", "mt", "mto", "brigado", "brigada", "valeuu", "boraa", "oii", "oiii", "simm", "naoo", "ajudaa", "esperaa", "vemmm", "obrigadoo", "tchauu", "flw", "falou", "tmj", "show", "top", "massa", "legal", "tranquilo", "suave", "demorou", "fechou", "combinado", "entendido", "perfeito", "otimo", "ótimo", "excelente", "maravilha", "parabéns", "felicidades", "saudade", "saudades", "abraço", "abraco", "beijo", "beijos", "oi", "ola", "olá", "bora", "valeu", "obrigado", "obrigada", "sim", "nao", "não", "espera", "esperem", "vem", "venham", "vamos", "ajuda", "ajudem", "socorro", "cura", "puxa", "puxem", "mata", "matem", "convida", "chama", "tchau", "desculpa", "desculpe", "calma", "beleza", "galera", "pessoal", "pronto", "pronta", "cuidado", "parabens", "feliz", "entendi", "favor", "licenca", "licença",
        "quase", "morro", "morri", "morrendo", "morre", "morrem", "morra", "morrer", "morte", "morto", "morta", "mortos", "mortas", "vida", "vivo", "viva", "revive", "reviver", "revivam", "ressuscita", "ressuscitar", "ressuscitem", "ressurreicao", "ressurreição", "levanta", "levantem", "caido", "caído", "caida", "caída", "caiu", "apanhando", "fugindo", "foge", "fogem", "curar", "curando", "curado", "dano", "machucado", "ferido", "sangrando", "perigo",
    };

    // Palavras que sozinhas já denunciam português (não existem em EN/ES).
    private static readonly HashSet<string> StrongPtWords = new(StringComparer.Ordinal)
    {
        "você", "voce", "obrigado", "obrigada", "não", "nao", "então", "entao",
        "alguém", "alguem", "amanhã", "amanha", "missão", "missao", "guilda",
        "ninguém", "ninguem", "masmorra", "curandeiro",
        // Curtas/saudação/gíria: sozinhas já são pt-BR (oi, bora, valeu...).
        // Fora de propósito as ambíguas com inglês (a, no, do, me, as, ai).
        "oi", "oii", "oiii", "ola", "olá", "eai", "eae", "opa", "salve", "falae", "bora", "boraa", "valeu", "vlw", "obrigado", "obrigada", "obrigadoo", "brigado", "brigada", "obg", "sim", "simm", "nao", "não", "naoo", "espera", "esperaa", "esperem", "vem", "venham", "vamos", "ajuda", "ajudaa", "ajudem", "socorro", "cura", "puxa", "puxem", "mata", "matem", "convida", "chama", "tchau", "tchauu", "flw", "falou", "desculpa", "desculpe", "calma", "beleza", "blz", "galera", "pessoal", "pronto", "pronta", "cuidado", "parabens", "parabéns", "feliz", "entendi", "entendido", "combinado", "fechou", "demorou", "tmj", "pfv", "favor", "licenca", "licença", "saudade", "saudades",
        "quase", "morro", "morri", "morrendo", "morre", "morrem", "morra", "morrer", "morte", "morto", "morta", "mortos", "mortas", "vida", "vivo", "viva", "revive", "reviver", "revivam", "ressuscita", "ressuscitar", "ressuscitem", "ressurreicao", "ressurreição", "levanta", "levantem", "caido", "caído", "caida", "caída", "caiu", "apanhando", "fugindo", "foge", "fogem", "curar", "curando", "curado", "dano", "machucado", "ferido", "sangrando", "perigo",
    };

    /// <summary>
    /// O texto (já sem marcações do WoW) parece português? Conta palavras
    /// portuguesas distintas e acentos. Critério (minWords = limiar do R8):
    /// palavra forte sozinha, OU ≥ minWords palavras PT, OU ≥1 palavra PT com
    /// acento forte (ã/õ/ç), OU ≥1 palavra PT com ≥2 acentos comuns.
    /// Inglês normal ("LFM ICC 25 need tank, pst", "don't", "can't") não tem
    /// nenhuma dessas palavras/acentos e nunca é barrado aqui.
    /// </summary>
    public static bool LooksPortuguese(string plain, int minWords, out string detail)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        var strongWord = false;
        foreach (Match m in ReWord.Matches(plain ?? string.Empty))
        {
            var w = m.Value.Trim('\'').ToLowerInvariant();
            if (w.Length < 2) continue;
            if (PtWords.Contains(w)) words.Add(w);
            if (StrongPtWords.Contains(w)) strongWord = true;
        }
        var strongAccents = 0;
        var commonAccents = 0;
        foreach (var ch in (plain ?? string.Empty).ToLowerInvariant())
        {
            if (StrongPtAccents.IndexOf(ch) >= 0) strongAccents++;
            else if (CommonAccents.IndexOf(ch) >= 0) commonAccents++;
        }
        detail = $"palavras PT={words.Count}, acentos fortes(ãõç)={strongAccents}, " +
                 $"acentos comuns={commonAccents}";
        if (strongWord) return true;
        if (words.Count >= Math.Max(1, minWords)) return true;
        if (words.Count >= 1 && strongAccents >= 1) return true;
        if (words.Count >= 1 && commonAccents >= 2) return true;
        return false;
    }

    /// <summary>
    /// Qualidade da tradução de SAÍDA (pt-BR → inglês): aceita inglês normal,
    /// inclusive apóstrofos/contrações (don't, can't, it's) e as abreviações
    /// do WoW (LFM/WTS/pst); rejeita se o modelo devolveu texto ainda em
    /// português (mesmos marcadores do R8), chinês/CJK, ou vazio. Rejeitar
    /// aqui faz o ProxyServer enviar o original em vez de uma "tradução"
    /// que continua em português — e não grava isso no cache.
    /// </summary>
    public static bool IsAcceptableOutgoingEnglish(string? translated, out string reason)
    {
        var plain = RePlaceholder.Replace(StripWoWMarkup(translated ?? string.Empty),
            string.Empty);
        if (string.IsNullOrWhiteSpace(plain))
        {
            reason = "tradução vazia";
            return false;
        }
        if (ReCjk.IsMatch(plain))
        {
            reason = "tradução contém caracteres CJK (modelo respondeu em chinês)";
            return false;
        }
        if (LooksPortuguese(plain, minWords: 2, out var detail))
        {
            reason = $"tradução ainda parece português ({detail})";
            return false;
        }
        reason = "";
        return true;
    }

    // ---- 频道标签：插件 Lua 补丁在文本前加 \1<频道>\1，控制台无条件剥离并据此过滤 ----
    // [A-Z0-9_]：外发翻译用 PT2EN 作频道名（含数字；旧 ZH2EN ainda é aceito no ProxyServer)
    private static readonly Regex ReChannelTag =
        new(@"^\x01([A-Z0-9_:]+)\x01", RegexOptions.Compiled);

    /// <summary>
    /// 解析并剥离频道标签前缀（\1CH\1）。无论频道过滤开关与否都必须剥离——
    /// 标签是控制台内部协议，绝不能进模型、进缓存、进游戏。
    /// </summary>
    /// <returns>频道名（如 GUILD）；无标签返回 null。</returns>
    public static string? ParseChannelTag(string content, out string stripped)
    {
        content ??= string.Empty;
        var m = ReChannelTag.Match(content);
        if (m.Success)
        {
            stripped = content[m.Length..];
            return m.Groups[1].Value;
        }
        stripped = content ?? string.Empty;
        return null;
    }

    /// <summary>
    /// 频道过滤判定（C0-C8）。命中关闭的频道返回"已过滤"决策，放行返回 null。
    /// 在内部质检规则（R0/R7/R8）之前执行：频道不要的消息连内容判定都不必做。
    /// </summary>
    public static FilterDecision? CheckChannel(string? channel, AppConfig cfg)
    {
        if (!cfg.ChannelFilterEnabled) return null;
        // Aviso de raide segue a chave do canal Raide (C6).
        if (channel == "RAID_WARNING") channel = "RAID";

        if (channel == null)
        {
            return cfg.ChannelUntagged ? null : new FilterDecision(
                true, "C0", "sem tag de canal",
                "pedido sem tag de canal (Lua antigo ou tradução de saída), pulado pela regra de canal sem tag");
        }

        // 自定义频道按编号归类（v46 驱动上报 CHANNEL:编号）：综合（含世界）/
        // 本地防务/其他自定义。无编号的旧式 CHANNEL 归其他自定义。
        if (channel.StartsWith("CHANNEL", StringComparison.Ordinal))
        {
            var numText = channel.Length > 7 ? channel[8..] : "";
            var hasNum = int.TryParse(numText, out var num);
            if (hasNum && NumListContains(cfg.ChannelSynthNums, num))
                return cfg.ChannelSynth ? null : new FilterDecision(
                    true, "C9", "canal geral/world desligado",
                    $"canal personalizado {num} (geral/world) com tradução desligada, mostrando o original");
            return cfg.ChannelWorld ? null : new FilterDecision(
                true, "C8", "outros canais personalizados desligados",
                $"canal personalizado {(numText == "" ? "(número não identificado)" : numText)} com tradução desligada, mostrando o original");
        }

        foreach (var (ruleId, wowName, cnName, cfgKey) in AppConfig.ChannelCatalog)
        {
            if (ruleId == "C0" || wowName != channel) continue;
            var enabled = cfgKey switch
            {
                "ChannelSay" => cfg.ChannelSay,
                "ChannelYell" => cfg.ChannelYell,
                "ChannelWhisper" => cfg.ChannelWhisper,
                "ChannelParty" => cfg.ChannelParty,
                "ChannelGuild" => cfg.ChannelGuild,
                "ChannelRaid" => cfg.ChannelRaid,
                "ChannelBattleground" => cfg.ChannelBattleground,
                "ChannelWorld" => cfg.ChannelWorld,
                _ => true,
            };
            return enabled ? null : new FilterDecision(
                true, ruleId, $"canal {cnName} desligado",
                $"canal {wowName} com tradução desligada, mostrando o original");
        }

        // 未知频道名（插件新增事件映射）默认放行，交内容规则处理
        return null;
    }

    /// <summary>"2,7" 式编号列表是否包含 n（中英文逗号均可，容忍空白）。</summary>
    private static bool NumListContains(string list, int n)
    {
        foreach (var part in (list ?? "").Split(',', '，'))
            if (int.TryParse(part.Trim(), out var v) && v == n) return true;
        return false;
    }

    /// <summary>
    /// 剥离所有魔兽标记，只留下可能需要翻译的自然语言文本。
    /// 反复迭代以处理嵌套链接（插件正是因为处理不了嵌套才泄漏标记的）。
    /// </summary>
    public static string StripWoWMarkup(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var s = text;
        for (var i = 0; i < 8; i++)
        {
            var before = s;
            s = ReMarkupT.Replace(s, string.Empty);
            s = ReMarkupH.Replace(s, string.Empty);
            s = ReMarkupColor.Replace(s, string.Empty);
            s = ReUrl.Replace(s, string.Empty);
            if (s == before) break;
        }
        return s;
    }

    /// <summary>
    /// 判定一条待译文本是否属于系统噪音。
    /// 规则按"最具体 → 最宽泛"顺序短路，命中即返回。
    /// </summary>
    public static FilterDecision Classify(string content, AppConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(content))
            return new FilterDecision(true, "R0", "mensagem vazia", "conteúdo vazio, sem necessidade de tradução");

        // R7 放最前：乱码文本连内容判定都没意义
        if (cfg.RuleMangled)
        {
            var m7 = ReMangled.Match(content);
            if (m7.Success)
                return new FilterDecision(true, "R7", "texto corrompido",
                    $"sequência de {m7.Value.Length} '?' (texto corrompido pela codificação da DLL, tradução sem sentido)");
        }

        // R8 já em português: a mensagem de entrada já está em pt-BR (outro
        // brasileiro no canal, aviso de addon em português — traduzir para
        // pt-BR seria só gastar o modelo. Inglês/espanhol não batem nos
        // marcadores (ver LooksPortuguese) e seguem para tradução.
        if (cfg.RulePortuguesePresent)
        {
            var plain = StripWoWMarkup(content);
            if (LooksPortuguese(plain, cfg.PortuguesePresentMinWords, out var detail))
                return new FilterDecision(true, "R8", "já em português",
                    $"mensagem já parece pt-BR ({detail}), sem necessidade de tradução");
        }

        // R9 trivial: gg/lol/ty, só abreviações ("LFM ICC 25"), só link de
        // item, só números/emoticon — o original já é compreensível e gastar
        // o modelo nisso só atrasa a fila no flood do World.
        if (cfg.SkipTrivialMessages && IsTrivial(content, out var trivialDetail))
            return new FilterDecision(true, "R9", "mensagem trivial", trivialDetail);

        return new FilterDecision(false, "-", "traduzir", "chat de jogador, encaminhando ao modelo");
    }

    // ---- R9: mensagens triviais que não precisam do modelo ----
    private static readonly HashSet<string> TrivialWords = new(StringComparer.Ordinal)
    {
        "gg", "wp", "gz", "gratz", "lol", "lmao", "rofl", "haha", "hahaha",
        "hehe", "xd", "ty", "thx", "thanks", "np", "ok", "okay", "yes", "no",
        "yep", "nope", "sure", "hi", "hello", "hey", "bye", "cya", "afk",
        "brb", "omw", "inc", "oom", "gl", "hf", "glhf", "rip", "f", "o7",
        "lfm", "lfg", "lf", "lf1m", "lf2m", "lf3m", "wts", "wtb", "wtt",
        "pst", "dps", "tank", "healer", "heal", "gs", "ilvl", "ms", "os",
        "sr", "hr", "gdkp", "pug", "icc", "toc", "ulduar", "naxx", "os25",
        "voa", "rs", "eoe", "ony", "kara", "bt", "swp", "heroic", "hc",
        "nm", "hm", "normal", "raid", "dungeon", "daily", "weekly",
    };

    /// <summary>
    /// A mensagem é trivial a ponto de o original já bastar? Verdadeiro para:
    /// vazio depois de tirar marcações/links (só link de item), só
    /// números/pontuação/emoticon, risada repetida, ou todos os tokens sendo
    /// abreviações/números conhecidos ("LFM ICC 25"). Qualquer palavra de
    /// verdade fora da lista manda traduzir.
    /// </summary>
    public static bool IsTrivial(string content, out string detail)
    {
        var plain = StripWoWMarkup(content ?? string.Empty).Trim();
        if (plain.Length == 0)
        {
            detail = "só link/marcação, sem texto para traduzir";
            return true;
        }
        var tokens = Regex.Matches(plain.ToLowerInvariant(), @"[\p{L}0-9']+")
            .Select(m => m.Value.Trim('\''))
            .Where(w => w.Length > 0)
            .ToList();
        if (tokens.Count == 0)
        {
            detail = "só números/pontuação/emoticon";
            return true;
        }
        if (tokens.All(w => w.All(char.IsDigit) || TrivialWords.Contains(w) ||
                            Regex.IsMatch(w, @"^(ha|he|rs)+$")))
        {
            detail = $"só abreviações/números ({string.Join(" ", tokens.Take(6))})";
            return true;
        }
        if (plain.Length <= 2)
        {
            detail = "mensagem curtíssima";
            return true;
        }
        detail = "";
        return false;
    }
}
