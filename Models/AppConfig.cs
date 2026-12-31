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
    // ---------- llama-server ----------
    /// <summary>llama.cpp 目录。默认 = 运行目录\llama.cpp（便携化：新用户解压即用，向导也会自动生成此目录）。</summary>
    public string LlamaDir { get; set; } = Path.Combine(AppContext.BaseDirectory, "llama.cpp");
    public string ModelFile { get; set; } = "Hy-MT2-1.8B-Q4_K_M.gguf";

    private int _threads;
    /// <summary>推理线程数。默认 = 逻辑核心数的一半（夹取 1..16），适配通用机器；老配置显式值优先。</summary>
    public int Threads
    {
        get => _threads > 0 ? _threads : Math.Clamp(Environment.ProcessorCount / 4, 2, 4);
        set => _threads = value;
    }

    public int ContextSize { get; set; } = 1024;

    /// <summary>Camadas do modelo na GPU (-ngl). -1 = automático: 99 (modelo
    /// todo na VRAM) se o build CUDA estiver na pasta llama, 0 (só CPU) se
    /// não estiver. 0 força CPU; valor positivo força aquele nº de camadas.
    /// O padrão antigo era -ngl 0 fixo: mesmo com GPU NVIDIA e build CUDA,
    /// a tradução rodava 100% no processador e derrubava o FPS do jogo.</summary>
    public int GpuLayers { get; set; } = -1;

    // ---------- FPS v2: processo do llama-server ----------
    /// <summary>Prioridade BelowNormal: o jogo sempre ganha a CPU quando
    /// disputa; a tradução atrasa milissegundos em vez de derrubar frame.</summary>
    public bool LlamaBelowNormalPriority { get; set; } = true;
    /// <summary>Amarra o llama-server na metade superior dos núcleos
    /// lógicos, deixando os primeiros livres pra thread principal do WoW.</summary>
    public bool LlamaCpuAffinityUpperHalf { get; set; } = true;
    /// <summary>Batch/ubatch menores que o padrão 512: prompt de chat é
    /// curto; fatias menores suavizam picos de GPU/CPU por mensagem.</summary>
    public int LlamaBatchSize { get; set; } = 256;
    public int LlamaUBatchSize { get; set; } = 128;
    /// <summary>Obsoleto, ignorado: o llama-server b13852 rejeita
    /// --no-mmap ("invalid argument", saída 1), então o argumento não é
    /// mais enviado. A propriedade fica só pra settings.json antigos
    /// continuarem carregando sem erro.</summary>
    public bool LlamaNoMmap { get; set; } = false;
    /// <summary>Quantização do KV cache (q8_0). Desligado por padrão:
    /// cache V quantizado exige flash-attn, arriscado/lento em Pascal
    /// (GTX 1060). Ligar só testando.</summary>
    public bool LlamaKvCacheQuant { get; set; } = false;
    /// <summary>Espera curta antes de traduzir canal de baixa prioridade
    /// (World), pra frases repetidas do flood coalescerem numa só chamada.</summary>
    public int LowPriorityDebounceMs { get; set; } = 120;
    public int UpstreamPort { get; set; } = 8081;
    public bool AutoStartLlama { get; set; } = true;

    /// <summary>
    /// llama-server 工作集内存阈值（MB），持续超限约 60 秒自动重启回收。
    /// 1.8B Q4 模型基线约 1.5-2 GB，长跑增长（碎片/KV 缓存）超 4 GB 即视为泄漏。
    /// </summary>
    public int LlamaMemLimitMB { get; set; } = 4096;

    /// <summary>总开关：内存超限自动重启 + 崩溃后自动拉起 llama-server。</summary>
    public bool LlamaAutoRestart { get; set; } = true;

    // ---------- 代理 ----------
    public int ListenPort { get; set; } = 8080;
    public bool ProxyAutoStart { get; set; } = true;

    /// <summary>
    /// 注入的翻译系统提示词。
    /// 插件的 WoWTranslate335.dll 不发 system 内容（请求模板里 system 为空串），
    /// 所以必须由代理补上，否则模型不知道这是翻译任务。
    /// 实测有效：126 组玩家聊天中 81 组成功翻译。
    /// </summary>
    /// <summary>
    /// Prompt padrão de entrada (qualquer idioma, principalmente inglês → pt-BR).
    /// Instrução em português: o destino é pt-BR e a instrução no idioma de
    /// destino reduz a chance de o modelo responder no idioma de origem.
    /// </summary>
    /// <summary>Prompt padrão atual: proíbe explicitamente prefixos do tipo
    /// "Aqui está a tradução:" — o modelo pequeno vazava esse prefixo e às
    /// vezes repetia só ele. A limpeza de saída no proxy é a segunda defesa.</summary>
    public const string DefaultSystemPrompt =
        "Você é um tradutor de chat do World of Warcraft. Traduza a mensagem " +
        "de chat abaixo para português brasileiro (pt-BR), seja qual for o " +
        "idioma original (inglês, espanhol, russo etc.). " +
        "Responda SOMENTE com a tradução, em uma única linha, sem explicações, " +
        "sem aspas ao redor e SEM nenhum prefixo: nunca comece com " +
        "\"Aqui está a tradução\", \"Tradução:\" ou qualquer frase parecida. " +
        "Mantenha como estão as abreviações de grupo/comércio do WoW " +
        "(LFM, LF, LF1M, WTS, WTB, WTT, pst, dps, tank, healer, gs, ilvl, " +
        "ms/os, sr, hr, gdkp, pug), nomes de personagens, nomes de masmorras " +
        "e raides (ICC, ToC, Ulduar, Naxx, VoA, RS), números, links de item " +
        "|H...|h...|h (inclusive o nome dentro do link), marcações de cor " +
        "|c...|r e placeholders. Gírias de chat: traduza o sentido, não a " +
        "letra (loot ninja = ninja de loot; wing de raide = ala, ex. spider " +
        "wing = ala da aranha; saved = já salvo na trava da instância; " +
        "full clear = limpar tudo; fresh = run nova; carry/boost mantenha). " +
        "Use português brasileiro natural e informal, como um jogador " +
        "brasileiro escreveria no chat.";

    /// <summary>Prompt pt-BR anterior (com gírias, sem a proibição de prefixo) — sentinela de migração.</summary>
    public const string LegacyPtBrV2SystemPrompt =
        "Você é um tradutor de chat do World of Warcraft. Traduza a mensagem " +
        "de chat abaixo para português brasileiro (pt-BR), seja qual for o " +
        "idioma original (inglês, espanhol, russo etc.). " +
        "Responda SOMENTE com a tradução, sem explicações e sem aspas ao redor. " +
        "Mantenha como estão as abreviações de grupo/comércio do WoW " +
        "(LFM, LF, LF1M, WTS, WTB, WTT, pst, dps, tank, healer, gs, ilvl, " +
        "ms/os, sr, hr, gdkp, pug), nomes de personagens, nomes de masmorras " +
        "e raides (ICC, ToC, Ulduar, Naxx, VoA, RS), números, links de item " +
        "|H...|h...|h (inclusive o nome dentro do link), marcações de cor " +
        "|c...|r e placeholders. Gírias de chat: traduza o sentido, não a " +
        "letra (loot ninja = ninja de loot; wing de raide = ala, ex. spider " +
        "wing = ala da aranha; saved = já salvo na trava da instância; " +
        "full clear = limpar tudo; fresh = run nova; carry/boost mantenha). " +
        "Use português brasileiro natural e informal, como um jogador " +
        "brasileiro escreveria no chat.";

    /// <summary>Prompt pt-BR anterior (sem as gírias) — sentinela de
    /// migração: settings.json com esse valor exato recebe o novo padrão;
    /// prompt customizado pelo usuário não é tocado.</summary>
    public const string LegacyPtBrSystemPrompt =
        "Você é um tradutor de chat do World of Warcraft. Traduza a mensagem " +
        "de chat abaixo para português brasileiro (pt-BR), seja qual for o " +
        "idioma original (inglês, espanhol, russo etc.). " +
        "Responda SOMENTE com a tradução, sem explicações e sem aspas ao redor. " +
        "Mantenha como estão as abreviações de grupo/comércio do WoW " +
        "(LFM, LF, WTS, WTB, pst, dps, tank, healer, gs, ilvl), nomes de " +
        "personagens, números, links de item |H...|h...|h, marcações de cor " +
        "|c...|r e placeholders. Use português brasileiro natural e informal, " +
        "como um jogador brasileiro escreveria no chat.";

    /// <summary>Prompt padrão antigo (destino chinês, qualquer idioma → zh) —
    /// mantido só como sentinela de migração: settings.json com esse valor
    /// exato (não customizado) é atualizado para o novo padrão pt-BR.</summary>
    public const string LegacyChineseSystemPrompt =
        "你是魔兽世界游戏聊天翻译器。把下面的聊天消息翻译成简体中文，" +
        "无论原文是哪种语言（英语/西班牙语/俄语/葡语等均可）。" +
        "只输出译文，不要解释，不要加引号。" +
        "组队/交易黑话缩写（LFM、WTS、pst 等）保留原样或用国服习惯说法；" +
        "人名、数字、|H...|h...|h 链接、|c...|r 颜色标记与占位符原样保留。";

    /// <summary>Prompt padrão ainda mais antigo (3.1.x, só inglês → chinês) —
    /// mesma sentinela de migração do LegacyChineseSystemPrompt.</summary>
    public const string LegacySystemPrompt =
        "You are a World of Warcraft translator. Translate the given game chat " +
        "from English (or mixed EN/ZH) into Chinese. Output ONLY the Chinese " +
        "translation, no explanation, no surrounding quotes. Preserve WoW " +
        "hyperlink tags (|H...|h...|h, |c...|r) and placeholders like " +
        "http://ph.wt/1 exactly as-is.";

    public string SystemPrompt { get; set; } = DefaultSystemPrompt;

    /// <summary>
    /// Prompt de saída (pt-BR → inglês). Instrução em português (idioma de
    /// origem do jogador) pedindo a tradução em inglês natural de servidor
    /// internacional, mantendo as abreviações usuais do WoW.
    /// </summary>
    public const string DefaultSystemPromptPt2En =
        "Traduza a mensagem de chat do World of Warcraft abaixo, escrita em " +
        "português brasileiro, para inglês natural, como um jogador de servidor " +
        "internacional escreveria. Mantenha as abreviações usuais do WoW " +
        "(LFM, LF, LF1M, WTS, WTB, WTT, pst, dps, tank, healer, gs, ilvl, " +
        "ms/os, sr, hr, gdkp, pug), nomes de personagens, nomes de masmorras " +
        "e raides (ICC, ToC, Ulduar, Naxx, VoA, RS), números, links de item " +
        "|H...|h...|h (inclusive o nome dentro do link), marcações de cor " +
        "|c...|r e placeholders exatamente como estão. Gírias brasileiras: " +
        "valeu = thanks, galera = guys, masmorra = dungeon, guilda = guild, " +
        "saque = loot, curandeiro = healer quando for a função. " +
        "Tom informal de chat. " +
        "Responda SOMENTE com a tradução em inglês, em uma única linha, sem " +
        "explicações, sem aspas e SEM nenhum prefixo: nunca comece com " +
        "\"Here is the translation\" ou \"Translation:\".";

    /// <summary>
    /// 单次请求的 token 上限。DLL 不发 max_tokens，不设上限时模型可能一直生成到耗尽上下文。
    /// 翻译结果通常很短，实测 128 足够，这里放宽到 256 留余量。
    /// </summary>
    public int MaxTokensCeil { get; set; } = 128;

    /// <summary>转发到 llama-server 的超时（秒）。</summary>
    public int UpstreamTimeoutSec { get; set; } = 60;

    /// <summary>是否启用响应缓存。日志显示请求重复率达 3.9 倍，缓存可直接吃掉大部分负载。</summary>
    public bool CacheEnabled { get; set; } = true;

    /// <summary>响应缓存条目上限，超出后按最久未使用淘汰。</summary>
    public int CacheMaxEntries { get; set; } = 2000;

    /// <summary>
    /// 缓存是否持久化到 cache.json（重启不丢）。
    /// 注意：持久化缓存与插件端 WoWTranslateCache 是两层独立缓存，
    /// 术语表变更由版本号机制自动失效本层；插件层需 /wt clearcache 手动清（ADR-003）。
    /// </summary>
    public bool CachePersist { get; set; } = true;

    /// <summary>Fila do modelo: máximo de mensagens de baixa prioridade
    /// (canais numerados/World e sem tag) esperando tradução. Acima disso,
    /// a mensagem nova é mostrada no original em vez de enfileirar atrás de
    /// um flood do World e chegar atrasada. Sussurro/grupo/guilda/raide e a
    /// tradução de saída nunca são descartados por esta regra.</summary>
    public int MaxQueuedLowPriority { get; set; } = 16;

    /// <summary>R9: pular mensagens triviais (gg, lol, ty, só abreviações
    /// tipo "LFM ICC 25", só link de item, só números) sem gastar o modelo;
    /// elas aparecem no original, que já é compreensível.</summary>
    public bool SkipTrivialMessages { get; set; } = true;

    // ---------- 术语表 ----------

    /// <summary>是否启用本地术语表（⟦Gn⟧ 占位符保护替换）。</summary>
    public bool GlossaryEnabled { get; set; } = true;

    /// <summary>Código do idioma de destino da entrada (entra na chave de cache;
    /// o lado do plugin/DLL usa incomingToLang = "pt").</summary>
    public string InTargetLang { get; set; } = "pt";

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
    /// de addon já em português. Traduzir seria só gastar o modelo.
    /// </summary>
    public bool RulePortuguesePresent { get; set; } = true;

    /// <summary>R8: mínimo de palavras portuguesas distintas para considerar a
    /// mensagem já em português (acentos fortes podem reduzir a exigência,
    /// ver MessageFilter.LooksPortuguese).</summary>
    public int PortuguesePresentMinWords { get; set; } = 2;

    // ---------- 频道过滤（C0-C8） ----------
    /// <summary>频道过滤总开关。频道标签由插件 Lua 补丁注入（\1CH\1 前缀），控制台无条件剥离。</summary>
    public bool ChannelFilterEnabled { get; set; } = true;

    /// <summary>C1 综合（SAY）。false = 该频道消息不进模型，直接回显原文。</summary>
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
    /// <summary>当前生效服务："local" = 本地 llama，或 Providers 中某条目的 Id。</summary>
    public string ActiveProviderId { get; set; } = "local";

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
         "gg, lol, ty, só abreviações (LFM ICC 25), só link de item ou só números aparecem no original sem gastar o modelo."),
        ("RulePortuguesePresent", "R8 já em português",
         "Mensagem de entrada já em pt-BR (acentos + palavras comuns do português) não é traduzida, evitando pt→pt à toa."),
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
                    cfg.MigrateLegacyProviders(json);
                    cfg.RemoveDeadProviders();
                    // Prompt padrão antigo (destino chinês) → padrão pt-BR;
                    // prompt customizado pelo usuário não é tocado.
                    if (cfg.SystemPrompt == LegacySystemPrompt ||
                        cfg.SystemPrompt == LegacyChineseSystemPrompt ||
                        cfg.SystemPrompt == LegacyPtBrSystemPrompt ||
                        cfg.SystemPrompt == LegacyPtBrV2SystemPrompt)
                        cfg.SystemPrompt = DefaultSystemPrompt;
                    // Idioma de destino antigo (zh) → pt.
                    // Preset leve (FPS): quem ainda está nos padrões antigos
                    // exatos (threads = metade dos núcleos, contexto 2048,
                    // tokens 256) cai pro preset novo; valor customizado
                    // pelo usuário não é tocado.
                    if (cfg.Threads == Math.Clamp(Environment.ProcessorCount / 2, 1, 16)
                        && cfg.ContextSize == 2048 && cfg.MaxTokensCeil == 256)
                    {
                        cfg.Threads = Math.Clamp(Environment.ProcessorCount / 4, 2, 4);
                        cfg.ContextSize = 1024;
                        cfg.MaxTokensCeil = 128;
                    }
                    // FPS v2: fila do World mais curta (12 era o padrão da
                    // rodada anterior; customizado diferente é preservado).
                    if (cfg.MaxQueuedLowPriority == 12 || cfg.MaxQueuedLowPriority == 6)
                        cfg.MaxQueuedLowPriority = 16;
                    if ((cfg.InTargetLang ?? "").StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                        cfg.InTargetLang = "pt";
                    return cfg;
                }
            }
        }
        catch
        {
            // 配置损坏时回落到默认值，不能让程序起不来
        }
        var fresh = new AppConfig();
        fresh.RemoveDeadProviders();
        return fresh;
    }

    /// <summary>
    /// Limpeza pt-BR: provedores mortos removidos (Google Tradutor grátis e
    /// preset API grátis Bilibili). Entradas antigas somem da lista; se o
    /// serviço ativo era um deles, volta pro llama local. Serviços
    /// OpenAI-compatíveis do usuário ficam intactos.
    /// </summary>
    private void RemoveDeadProviders()
    {
        var removedIds = Providers
            .Where(p => p.Type == "google" ||
                        string.Equals(p.Endpoint, "https://index-translate.bilibili.com/v1/chat/completions",
                            StringComparison.OrdinalIgnoreCase) ||
                        p.Name == "API grátis Bilibili" ||
                        p.Name == "Index-Translate 免费 API（B站官方）")
            .Select(p => p.Id)
            .ToHashSet();
        if (removedIds.Count == 0) return;
        Providers.RemoveAll(p => removedIds.Contains(p.Id));
        if (removedIds.Contains(ActiveProviderId))
            ActiveProviderId = "local";
    }

    /// <summary>
    /// Migração de campos antigos de serviço único para a lista Providers (Google/Bilibili removidos).
    /// 仅在列表为空时执行一次；旧 JSON 键由 System.Text.Json 自动忽略，迁移后落盘即消失。
    /// </summary>
    private void MigrateLegacyProviders(string legacyJson)
    {
        if (Providers.Count > 0) return;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(legacyJson);
            var root = doc.RootElement;
            string Get(string name) =>
                root.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String
                    ? v.GetString() ?? "" : "";
            var mode = Get("ProviderMode");
            if (mode is "openai" or "auto")
            {
                var ep = new ProviderEntry
                {
                    Name = "OpenAI compatível",
                    Type = "openai",
                    Endpoint = Get("OpenAiEndpoint"),
                    ApiKey = Get("OpenAiApiKey"),
                    Model = Get("OpenAiModel"),
                };
                var dead = ep.Endpoint.Contains("index-translate.bilibili.com", StringComparison.OrdinalIgnoreCase);
                if (!dead)
                    Providers.Add(ep);
                // auto（故障转移链）已随 v50 移除：链头是 llama，落回本地；条目保留供手动切换
                if (mode == "openai" && !dead) ActiveProviderId = ep.Id;
            }
            // mode == "google": provedor removido; fica no llama local.
        }
        catch
        {
            // 旧配置损坏时按无远程服务启动
        }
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
