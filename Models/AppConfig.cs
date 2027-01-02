using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoWTranslateControl.Models;

/// <summary>
/// 持久化配置。保存为工程目录下的 settings.json，程序启动时读取。
/// </summary>
public sealed class AppConfig
{
    /// <summary>Espera curta antes de traduzir canal de baixa prioridade
    /// (World), pra frases repetidas do flood coalescerem numa só chamada.</summary>
    public int LowPriorityDebounceMs { get; set; } = 120;
    


    // ---------- 代理 ----------
    public int ListenPort { get; set; } = 8080;
    public bool ProxyAutoStart { get; set; } = true;


    /// <summary>Tempo limite de cada serviço (DeepL/MyMemory), em segundos.</summary>
    public int ProviderTimeoutSec { get; set; } = 30;

    /// <summary>是否启用响应缓存。日志显示请求重复率达 3.9 倍，缓存可直接吃掉大部分负载。</summary>
    public bool CacheEnabled { get; set; } = true;



    /// <summary>Fila do modelo: máximo de mensagens de baixa prioridade
    /// (canais numerados/World e sem tag) esperando tradução. Acima disso,
    /// a mensagem nova é mostrada no original em vez de enfileirar atrás de
    /// um flood do World e chegar atrasada. Sussurro/grupo/guilda/raide e a
    /// tradução de saída nunca são descartados por esta regra.</summary>
    public int MaxQueuedLowPriority { get; set; } = 16;

    /// <summary>R9: pular mensagens triviais (gg, lol, ty, só abreviações
    /// tipo "LFM ICC 25", só link de item, só números) sem gastar cota do serviço;
    /// elas aparecem no original, que já é compreensível.</summary>
    public bool SkipTrivialMessages { get; set; } = true;

    // ---------- 术语表 ----------

    /// <summary>是否启用本地术语表（⟦Gn⟧ 占位符保护替换）。</summary>
    public bool GlossaryEnabled { get; set; } = true;

    /// <summary>Idioma do servidor (chat dos outros). Padrão: inglês.
    /// Ver LanguageCatalog; código inválido/ausente volta ao padrão.</summary>
    public string ServerLanguage { get; set; } = LanguageCatalog.DefaultServer;

    /// <summary>Meu idioma (tradução que eu leio e língua em que eu falo).
    /// Padrão: português (Brasil).</summary>
    public string MyLanguage { get; set; } = LanguageCatalog.DefaultMine;

    /// <summary>Idioma do programa (interface): "pt-BR", "en-US" ou "tr-TR".
    /// Padrão português; troca ao vivo, sem reiniciar.</summary>
    public string UiLanguage { get; set; } = "pt-BR";

    /// <summary>Legado: espelho de MyLanguage (chave de cache antiga).
    /// Mantido sincronizado em NormalizeLanguages.</summary>
    public string InTargetLang { get; set; } = "pt-BR";

    // ---------- 过滤规则开关 ----------





    /// <summary>
    /// R7 乱码兜底：最大连续段 4+ 个 '?' 判定为编码损坏文本（GS DLL 把中文逐字转成 ? 的产物），
    /// 翻译它毫无意义，直接拦截。真实玩家聊天分散 3 连问号（"what??? really???"）不误杀，可单独关闭。
    /// </summary>
    public bool RuleMangled { get; set; } = true;

    /// <summary>
    /// R8 já em português: mensagem de entrada que já está em pt-BR (acentos
    /// característicos + palavras comuns do português, ver MessageFilter) não
    /// precisa de tradução — ex.: outro jogador brasileiro no canal, ou aviso
    /// de addon já em português. Traduzir seria só gastar cota.
    /// </summary>
    public bool RulePortuguesePresent { get; set; } = true;

    /// <summary>R8: mínimo de palavras portuguesas distintas para considerar a
    /// mensagem já em português (acentos fortes podem reduzir a exigência,
    /// ver MessageFilter.LooksPortuguese).</summary>
    public int PortuguesePresentMinWords { get; set; } = 2;

    // ---------- 频道过滤（C0-C8） ----------
    /// <summary>频道过滤总开关。频道标签由插件 Lua 补丁注入（\1CH\1 前缀），控制台无条件剥离。</summary>
    public bool ChannelFilterEnabled { get; set; } = true;

    /// <summary>C1 综合（SAY）。false = 该频道消息不翻译，直接回显原文。</summary>
    public bool ChannelSay { get; set; } = true;
    /// <summary>C2 喊话（YELL）。</summary>
    public bool ChannelYell { get; set; } = true;
    /// <summary>C3 密语（WHISPER）。</summary>
    public bool ChannelWhisper { get; set; } = true;
    /// <summary>C4 队伍（PARTY）。</summary>
    public bool ChannelParty { get; set; } = true;
    /// <summary>C5 公会（GUILD/OFFICER）。</summary>
    public bool ChannelGuild { get; set; } = true;
    /// <summary>C6 团队（RAID/RAID_LEADER/RAID_WARNING）。</summary>
    public bool ChannelRaid { get; set; } = true;
    /// <summary>C7 战场（BATTLEGROUND）。</summary>
    public bool ChannelBattleground { get; set; } = true;
    /// <summary>C8 世界/本地（CHANNEL 自定义频道）。</summary>
    public bool ChannelWorld { get; set; } = true;
    /// <summary>C0 未标记（旧版 Lua 未打频道标签，或外发翻译请求）。</summary>
    public bool ChannelUntagged { get; set; } = true;

    // ---------- 翻译服务（Provider，v50 添加模式） ----------
    /// <summary>Serviço ativo: Id de um item de Providers (DeepL/MyMemory).</summary>
    public string ActiveProviderId { get; set; } = "";

    /// <summary>已添加的远程翻译服务列表（主窗口「服务控制 → 管理…」维护）。</summary>
    public List<ProviderEntry> Providers { get; set; } = new();

    // ---------- 游戏目录与部署 ----------
    /// <summary>游戏客户端根目录（含 Wow.exe / Interface / WTF）。</summary>
    public string GameDir { get; set; } = "";

    /// <summary>频道说明目录（供界面展示）。</summary>
    [JsonIgnore]
    public static readonly (string RuleId, string WowName, string CnName, string CfgKey)[] ChannelCatalog =
    {
        ("C1", "SAY",         "Local",     "ChannelSay"),
        ("C2", "YELL",        "Gritar",    "ChannelYell"),
        ("C3", "WHISPER",     "Sussurrar", "ChannelWhisper"),
        ("C4", "PARTY",       "Grupo",     "ChannelParty"),
        ("C5", "GUILD",       "Guilda",    "ChannelGuild"),
        ("C6", "RAID",        "Raide",     "ChannelRaid"),
        ("C7", "BATTLEGROUND","Campo de Batalha", "ChannelBattleground"),
        ("C8", "CHANNEL",     "Outros personalizados", "ChannelWorld"),
        ("C0", "—",           "Sem tag",   "ChannelUntagged"),
    };

    // ---------- 自定义频道按编号归类（v46 驱动上报 CHANNEL:编号） ----------
    /// <summary>综合类自定义频道编号（逗号分隔；默认 1-10 全勾，取消勾选的编号回显原文）。</summary>
    public string ChannelSynthNums { get; set; } = "1,2,3,4,5,6,7,8,9,10";
    public bool ChannelSynth { get; set; } = true;

    /// <summary>综合(自定义编号)频道译文颜色（#RRGGBB；空 = 按编号自动配色）。</summary>
    public string CustomChannelColor { get; set; } = "";

    // ---------- 界面 ----------
    /// <summary>流量列表最多保留多少行，防止长时间挂机后 UI 卡顿或内存增长。</summary>
    public int LogMaxRows { get; set; } = 400;

    /// <summary>实时流量列表只显示带频道标签的聊天消息（隐藏战斗/拾取/伤亡等系统播报）。</summary>
    public bool TrafficOnlyChannel { get; set; } = false;

    /// <summary>最小化/关闭时缩到系统托盘（双击托盘还原，托盘菜单可真正退出）。</summary>
    public bool MinimizeToTray { get; set; } = true;

    // ---------- Track B Direct DLL 显示（v16 全自治驱动） ----------
    /// <summary>
    /// Track B 驱动 Lua 的译文显示模式："replace" = 译文替换原文（失败/超时回显原文）；
    /// "both" = 原文照常显示，译文加前缀另起一行。随 WoWTranslateDirect.json 写入游戏目录，重登生效。
    /// </summary>
    public string DirectDisplayMode { get; set; } = "replace";

    /// <summary>Track B both 模式的译文行前缀。</summary>
    public string DirectDisplayPrefix { get; set; } = "[PT]";

    /// <summary>
    /// Track B 外发翻译模式："off" = 关闭；"replace" = 你发的葡语只发英文译文（失败发原文）；
    /// "both" = 原文和英文都发。随 WoWTranslateDirect.json 写入游戏目录，重登生效。
    /// </summary>
    public string DirectOutgoingMode { get; set; } = "replace";

    /// <summary>
    /// v41 发送消息过滤器：免翻译前缀规则，每行一条，消息以其开头则原样发送不翻译。
    /// 另有内置恒生效规则：首字符 . 或 。（私服命令）在驱动 Lua 里硬编码，不在此列。
    /// 随 WoWTranslateDirect.json 的 outFilter 键同步到 DLL。
    /// </summary>
    public string OutgoingFilterRules { get; set; } = ".\n。";

    /// <summary>
    /// v41 外发频道开关：不翻译的频道列表（逗号分隔的大写频道名，如 "WHISPER,CHANNEL"），
    /// 空 = 全部频道都翻译。随 WoWTranslateDirect.json 的 outOff 键同步到 DLL。
    /// </summary>
    public string DirectOutgoingOffChannels { get; set; } = "";

    /// <summary>用户点了「卸载 Direct DLL」后置位：阻止启动/改目录时的自动部署悄悄重装。点「重新部署」时清除。</summary>
    public bool SkipAutoDeploy { get; set; } = false;

    // ---------- 内部质检规则说明（只读；R1-R6 用户内容规则已随 GS 插件链路移除） ----------
    [JsonIgnore]
    public static readonly (string Key, string Name, string Detail)[] RuleCatalog =
    {
        ("RuleMangled", "R7 texto corrompido",
         "Sequência de 4+ '?' indica texto corrompido pela codificação da DLL; traduzir não faz sentido, então é bloqueado. '???' espalhado em chat de verdade não é barrado."),
        ("SkipTrivialMessages", "R9 mensagens triviais",
         "gg, lol, ty, só abreviações (LFM ICC 25), só link de item ou só números aparecem no original sem gastar cota do serviço."),
        ("RulePortuguesePresent", "R8 já no meu idioma (pt-BR)",
         "Com meu idioma em pt-BR, mensagem de entrada já em português não é traduzida, evitando pt→pt à toa. Com outro idioma, esta detecção fica desligada."),
    };

    private static string ConfigPath =>
        Path.Combine(AppContext.BaseDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null)
                {
                    cfg.NormalizeProviders(json);
                    cfg.NormalizeLanguages();
                    return cfg;
                }
            }
        }
        catch
        {
            // 配置损坏时回落到默认值，不能让程序起不来
        }
        var fresh = new AppConfig();
        fresh.NormalizeProviders(null);
        fresh.NormalizeLanguages();
        return fresh;
    }

    /// <summary>
    /// Sem IA: remove serviços antigos (llama local, OpenAI-compatível,
    /// Google, Bilibili) e garante ao menos o MyMemory gratuito ativo.
    /// DeepL/MyMemory já cadastrados (chave/e-mail) são preservados.
    /// </summary>
    private void NormalizeProviders(string? legacyJson)
    {
        Providers.RemoveAll(p => p.Type is not ("deepl" or "mymemory" or "libretranslate"));
        if (Providers.Count == 0)
            Providers.Add(new ProviderEntry { Name = "MyMemory", Type = "mymemory" });
        if (Providers.All(p => p.Id != ActiveProviderId))
            ActiveProviderId = Providers[0].Id;
        // Tempo limite antigo (UpstreamTimeoutSec) vira ProviderTimeoutSec.
        if (legacyJson != null)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(legacyJson);
                if (doc.RootElement.TryGetProperty("UpstreamTimeoutSec", out var v) &&
                    v.ValueKind == System.Text.Json.JsonValueKind.Number &&
                    v.TryGetInt32(out var sec) && sec is >= 5 and <= 120)
                    ProviderTimeoutSec = sec;
            }
            catch { }
        }
    }

    /// <summary>
    /// Migração do seletor de idiomas: settings antigo (sem os campos)
    /// nasce inglês → pt-BR; código desconhecido volta ao padrão; os dois
    /// iguais são desempatados; prefixo automático [PT] acompanha meu
    /// idioma (prefixo personalizado fica como está).
    /// </summary>
    public void NormalizeLanguages()
    {
        UiLanguage = Core.UiLocalizer.Normalize(UiLanguage);
        // Servidor sempre inglês (EUA); config antiga com outro idioma
        // do servidor é migrada pra en-US. Meu idioma mantém as opções.
        ServerLanguage = LanguageCatalog.DefaultServer;
        MyLanguage = LanguageCatalog.MineOrDefault(MyLanguage).Code;
        if (ServerLanguage == MyLanguage)
            MyLanguage = LanguageCatalog.DefaultMine;
        InTargetLang = MyLanguage;
        if (LanguageCatalog.IsAutoPrefix(DirectDisplayPrefix))
            DirectDisplayPrefix = LanguageCatalog.MineOrDefault(MyLanguage).Prefix;
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch
        {
            // 保存失败不应中断服务运行
        }
    }
}
