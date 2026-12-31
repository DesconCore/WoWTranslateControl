using System;
using System.Collections.Generic;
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
    };

    // Palavras que sozinhas já denunciam português (não existem em EN/ES).
    private static readonly HashSet<string> StrongPtWords = new(StringComparer.Ordinal)
    {
        "você", "voce", "obrigado", "obrigada", "não", "nao", "então", "entao",
        "alguém", "alguem", "amanhã", "amanha", "missão", "missao", "guilda",
        "ninguém", "ninguem", "masmorra", "curandeiro",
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

        if (channel == null)
        {
            return cfg.ChannelUntagged ? null : new FilterDecision(
                true, "C0", "未标记频道",
                "请求无频道标签（旧版 Lua 或外发翻译），按未标记频道规则跳过");
        }

        // 自定义频道按编号归类（v46 驱动上报 CHANNEL:编号）：综合（含世界）/
        // 本地防务/其他自定义。无编号的旧式 CHANNEL 归其他自定义。
        if (channel.StartsWith("CHANNEL", StringComparison.Ordinal))
        {
            var numText = channel.Length > 7 ? channel[8..] : "";
            var hasNum = int.TryParse(numText, out var num);
            if (hasNum && NumListContains(cfg.ChannelSynthNums, num))
                return cfg.ChannelSynth ? null : new FilterDecision(
                    true, "C9", "综合频道关闭",
                    $"自定义频道 {num}（综合/世界）已禁用翻译，直接回显原文");
            return cfg.ChannelWorld ? null : new FilterDecision(
                true, "C8", "其他自定义频道关闭",
                $"自定义频道 {(numText == "" ? "(未识别编号)" : numText)} 已禁用翻译，直接回显原文");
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
                true, ruleId, $"{cnName}频道关闭",
                $"{wowName} 频道已禁用翻译，直接回显原文");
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
            return new FilterDecision(true, "R0", "空消息", "内容为空，无需翻译");

        // R7 放最前：乱码文本连内容判定都没意义
        if (cfg.RuleMangled)
        {
            var m7 = ReMangled.Match(content);
            if (m7.Success)
                return new FilterDecision(true, "R7", "乱码兜底",
                    $"命中 {m7.Value.Length} 连'?'（DLL 编码损坏文本，翻译无意义）");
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

        return new FilterDecision(false, "-", "需要翻译", "判定为玩家聊天，转发模型");
    }
}
