using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WoWTranslateControl.Core.Glossary;
using WoWTranslateControl.Core.Pipeline;
using WoWTranslateControl.Core.Providers;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core;

/// <summary>一条流量的分类结果，供界面展示与统计。</summary>
public enum TrafficKind
{
    Filtered,      // 命中过滤规则，未走模型
    CacheHit,      // 缓存命中，未走模型
    Service,       // foi ao serviço (DeepL/MyMemory)
    ServiceError, // 上游错误
    BadRequest,    // 请求解析失败
}

public sealed record TrafficEntry(
    DateTime Time,
    TrafficKind Kind,
    string RuleId,
    string RuleName,
    string Content,
    int ElapsedMs,
    string? Channel = null)
{
    /// <summary>频道显示文本：驱动标签原值（SAY/CHANNEL…），无标签显示 -。</summary>
    public string ChannelText => string.IsNullOrEmpty(Channel) ? "-" : Channel;
}

/// <summary>
/// 本地翻译代理（v2：管线驱动）。
///
/// 为什么手写 HTTP 而不用 HttpListener：
///   实测 HttpListener 绑定 127.0.0.1:8080 抛 HttpListenerException("句柄无效")，
///   因为它依赖 http.sys 内核驱动，需要管理员权限或 urlacl 预留。
///   而 TcpListener 在普通权限下可直接绑定（已实测通过），
///   这样程序可以双击运行，无需以管理员身份启动。
///
/// 链路：DLL → 本程序 8080 → DeepL/MyMemory（无本地 IA）
/// 管线：Filter → Glossary → Cache → Provider(DeepL/MyMemory)
/// </summary>
public sealed class ProxyServer : IDisposable
{
    private readonly AppConfig _cfg;
    private readonly GlossaryStore _glossary;
    private readonly CacheStage _cacheStage;
    private readonly ProviderManager _providers;
    private readonly IMessageStage[] _stages;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private volatile bool _running;

    public bool IsRunning => _running;

    public event Action<TrafficEntry>? OnTraffic;
    public event Action<string>? OnLog;

    public long TotalRequests;
    public long FilteredCount;
    public long CacheHitCount;
    public long ServiceCount;
    public long ErrorCount;

    public ProxyServer(AppConfig cfg, GlossaryStore? glossary = null)
    {
        _cfg = cfg;
        _glossary = glossary ?? GlossaryStore.Load(
            Path.Combine(AppContext.BaseDirectory, "glossary.json"));
        _cacheStage = new CacheStage(cfg, _glossary,
            Path.Combine(AppContext.BaseDirectory, "cache.json"));
        _providers = new ProviderManager(cfg);
        _providers.OnLog += m => OnLog?.Invoke(m);
        _stages = new IMessageStage[]
        {
            new FilterStage(cfg),
            new GlossaryStage(cfg, _glossary),
            _cacheStage,
        };
    }

    /// <summary>术语表（供 UI 管理）。增删改自动 bump 版本并失效相关缓存。</summary>
    public GlossaryStore Glossary => _glossary;

    public void Start()
    {
        if (_running) return;

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Loopback, _cfg.ListenPort);
        _listener.Start();
        _running = true;

        OnLog?.Invoke($"Proxy iniciado: escutando 127.0.0.1:{_cfg.ListenPort} (DeepL/MyMemory)" +
                      (_glossary.Count > 0 ? $" (glossário com {_glossary.Count} termos)" : ""));
        _ = AcceptLoopAsync(_cts.Token);
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        _cacheStage.SaveNow();
        OnLog?.Invoke("Proxy parado");
    }

    public void ClearCache()
    {
        _cacheStage.Clear();
        OnLog?.Invoke("Cache de respostas limpo");
    }

    public int CacheCount => _cacheStage.Count;

    /// <summary>热层条目数（命中 ≥ HotThreshold，持久保留）。</summary>
    public int CacheHotCount => _cacheStage.HotCount;

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (_running && !ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener!.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { if (!_running) break; continue; }

            // 每个连接独立处理，互不阻塞
            _ = HandleClientAsync(client, ct);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                await using var stream = client.GetStream();
                // 插件侧可能复用连接，循环处理直到对端关闭
                while (_running && !ct.IsCancellationRequested)
                {
                    if (!await HandleOneRequestAsync(stream, ct).ConfigureAwait(false)) break;
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
            {
                // 对端断开，正常情况
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"Erro ao tratar conexão: {ex.Message}");
            }
        }
    }

    /// <summary>处理单个 HTTP 请求。返回 false 表示应关闭连接。</summary>
    private async Task<bool> HandleOneRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var headBuf = new MemoryStream();
        var one = new byte[1];
        // 逐字节读到头结束，避免读多吞掉 body 起始字节
        while (true)
        {
            var n = await stream.ReadAsync(one.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (n == 0) return false; // 对端关闭
            headBuf.WriteByte(one[0]);
            var arr = headBuf.ToArray();
            if (arr.Length >= 4 &&
                arr[^4] == (byte)'\r' && arr[^3] == (byte)'\n' &&
                arr[^2] == (byte)'\r' && arr[^1] == (byte)'\n') break;
            if (arr.Length > 65536) return false; // 头部异常，断开
        }

        var headText = Encoding.UTF8.GetString(headBuf.ToArray());
        var lines = headText.Split("\r\n", StringSplitOptions.None);
        var reqLine = lines[0].Split(' ');
        if (reqLine.Length < 2) return false;
        var method = reqLine[0].ToUpperInvariant();
        var path = reqLine[1];

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < lines.Length; i++)
        {
            var idx = lines[i].IndexOf(':');
            if (idx > 0) headers[lines[i][..idx].Trim()] = lines[i][(idx + 1)..].Trim();
        }

        var keepAlive = !string.Equals(headers.GetValueOrDefault("Connection"), "close",
            StringComparison.OrdinalIgnoreCase);

        // 读取 body
        byte[] body = Array.Empty<byte>();
        if (headers.TryGetValue("Content-Length", out var clStr) &&
            int.TryParse(clStr, out var cl) && cl > 0 && cl < 32 * 1024 * 1024)
        {
            body = new byte[cl];
            var off = 0;
            while (off < cl)
            {
                var n = await stream.ReadAsync(body.AsMemory(off, cl - off), ct).ConfigureAwait(false);
                if (n == 0) break;
                off += n;
            }
        }
        else if (string.Equals(headers.GetValueOrDefault("Transfer-Encoding"), "chunked",
                     StringComparison.OrdinalIgnoreCase))
        {
            body = await ReadChunkedAsync(stream, ct).ConfigureAwait(false);
        }

        await RouteAsync(stream, method, path, body, keepAlive, ct).ConfigureAwait(false);
        return keepAlive;
    }

    private static async Task<byte[]> ReadChunkedAsync(NetworkStream stream, CancellationToken ct)
    {
        var result = new MemoryStream();
        while (true)
        {
            var line = await ReadLineAsync(stream, ct).ConfigureAwait(false);
            if (line == null) break;
            if (!int.TryParse(line.Trim(), System.Globalization.NumberStyles.HexNumber, null, out var size)) break;
            if (size == 0) { await ReadLineAsync(stream, ct).ConfigureAwait(false); break; }
            var buf = new byte[size];
            var off = 0;
            while (off < size)
            {
                var n = await stream.ReadAsync(buf.AsMemory(off, size - off), ct).ConfigureAwait(false);
                if (n == 0) break;
                off += n;
            }
            result.Write(buf, 0, off);
            await ReadLineAsync(stream, ct).ConfigureAwait(false);
        }
        return result.ToArray();
    }

    private static async Task<string?> ReadLineAsync(NetworkStream stream, CancellationToken ct)
    {
        var ms = new MemoryStream();
        var one = new byte[1];
        while (true)
        {
            var n = await stream.ReadAsync(one.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (n == 0) return ms.Length == 0 ? null : Encoding.UTF8.GetString(ms.ToArray());
            if (one[0] == (byte)'\n')
            {
                var s = Encoding.UTF8.GetString(ms.ToArray());
                return s.EndsWith('\r') ? s[..^1] : s;
            }
            ms.WriteByte(one[0]);
            if (ms.Length > 65536) return null;
        }
    }

    private async Task RouteAsync(NetworkStream stream, string method, string path,
        byte[] body, bool keepAlive, CancellationToken ct)
    {
        Interlocked.Increment(ref TotalRequests);
        var sw = Stopwatch.StartNew();

        // 健康检查端点，供界面和外部探活
        if (path.StartsWith("/__health", StringComparison.OrdinalIgnoreCase))
        {
            await SendAsync(stream, 200, "{\"status\":\"ok\"}", keepAlive, ct).ConfigureAwait(false);
            return;
        }

        // 只有 chat/completions 需要解析与管线处理，其余原样透传
        if (method == "POST" && path.Contains("chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            // 浏览器/探活会发出空体或 OPTIONS 预检——本地直接应答，
            // 空体本地直接应答
            if (body.Length == 0)
            {
                await SendAsync(stream, 400, "{\"error\":\"empty body\"}", keepAlive, ct).ConfigureAwait(false);
                return;
            }
            await HandleChatAsync(stream, body, keepAlive, sw, ct).ConfigureAwait(false);
            return;
        }
        if (method == "OPTIONS")
        {
            await SendAsync(stream, 204, "", keepAlive, ct).ConfigureAwait(false);
            return;
        }

        // Sem IA local: nada é repassado a servidor de modelo.
        Emit(TrafficKind.BadRequest, "ERR", "rota não suportada", $"{method} {path}", sw);
        await SendAsync(stream, 404, "{\"error\":\"not found\"}", keepAlive, ct).ConfigureAwait(false);
    }

    // ==================== v2 管线 ====================

    private async Task HandleChatAsync(NetworkStream stream, byte[] body, bool keepAlive,
        Stopwatch sw, CancellationToken ct)
    {
        string userContent;
        try
        {
            using var probe = JsonDocument.Parse(body);
            userContent = ExtractUserContent(probe);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref ErrorCount);
            Emit(TrafficKind.BadRequest, "ERR", "pedido inválido", ex.Message, sw);
            await SendAsync(stream, 400, "{\"error\":\"bad json\"}", keepAlive, ct).ConfigureAwait(false);
            return;
        }

        // 频道标签剥离（无条件）：\1CH\1 前缀由插件 Lua 补丁注入，绝不进模型/缓存
        var channel = MessageFilter.ParseChannelTag(userContent, out var cleanText);
        var ctx = new TranslationContext(cleanText, body, _cfg) { Channel = channel };
        // PT2EN = tag atual do DLL pt-BR; ZH2EN = tag antiga, ainda aceita
        // para DLLs não atualizados (o conteúdo já é tratado como pt→en).
        if (channel == "PT2EN" || channel == "PT2EN_RW" || channel == "ZH2EN")
        {
            // Saída: eu falo no meu idioma → idioma do servidor.
            // (tag PT2EN é histórica da DLL; vale para qualquer par)
            ctx.Outgoing = true;
            ctx.SourceLang = LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Code;
            ctx.TargetLang = LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).Code;
        }
        else
        {
            // Entrada: idioma do servidor → meu idioma.
            ctx.SourceLang = LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).Code;
            ctx.TargetLang = LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Code;
        }

        // Entrada bidirecional EN<->TR: com "meu idioma" em turco, gente
        // falando turco entrava tr-TR -> tr-TR (destino = meu idioma) e
        // nao traduzia para ingles; com "meu idioma" em ingles, ingles
        // de entrada entrava en -> en e nao virava turco. Agora, com meu
        // idioma em turco OU ingles (qualquer um dos dois), a entrada e
        // detectada: turco -> ingles, ingles -> turco. Portugues de
        // entrada continua indo para o meu idioma. Com outro meu idioma
        // (ex. pt-BR) nada muda: turco -> meu idioma, servidor -> meu.
        if (!ctx.Outgoing)
        {
            var plainIn = MessageFilter.StripWoWMarkup(cleanText);
            var mineCode = LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Code;
            var enTrMode = mineCode == "tr-TR" ||
                           mineCode.StartsWith("en-", StringComparison.Ordinal);
            if (enTrMode && MessageFilter.LooksTurkish(plainIn))
            {
                OnLog?.Invoke(
                    $"Mensagem de entrada em turco; traduzindo tr-TR -> en-US " +
                    $"(meu idioma={_cfg.MyLanguage})");
                ctx.SourceLang = "tr-TR";
                ctx.TargetLang = "en-US";
            }
            else if (MessageFilter.LooksSpanish(plainIn) &&
                     !mineCode.StartsWith("es-", StringComparison.Ordinal))
            {
                // Espanhol no meio do servidor ingles (World): detecta
                // e traduz es-ES -> meu idioma (ex. portugues do Alan),
                // em vez de forcar origem EN. Vale tambem no modo
                // EN<->TR: espanhol vai para o meu idioma, nao forca
                // EN->TR. Com meu idioma em espanhol, nao mexe.
                OnLog?.Invoke(
                    $"Mensagem de entrada em espanhol; traduzindo es-ES -> {mineCode} " +
                    $"(servidor configurado={_cfg.ServerLanguage}, meu idioma={_cfg.MyLanguage})");
                ctx.SourceLang = "es-ES";
                ctx.TargetLang = mineCode;
            }
            else if (enTrMode &&
                     MessageFilter.LooksPortuguese(plainIn, 2, out _))
            {
                // Brasileiro falando no meio: vai para o meu idioma
                // (turco ou ingles), nao forca EN->TR com origem errada.
                ctx.SourceLang = "pt-BR";
                ctx.TargetLang = mineCode;
            }
            else if (enTrMode)
            {
                // Servidor e ingles: o que nao e turco nem portugues e
                // tratado como ingles de entrada -> turco (inclusive
                // frase curta/abreviacao que o LooksEnglish nao confirma;
                // trivial continua barrado no filtro R9).
                if (mineCode.StartsWith("en-", StringComparison.Ordinal) &&
                    MessageFilter.LooksEnglish(plainIn))
                    OnLog?.Invoke(
                        $"Mensagem de entrada em ingles; traduzindo en-US -> tr-TR " +
                        $"(meu idioma={_cfg.MyLanguage})");
                ctx.SourceLang = "en-US";
                ctx.TargetLang = "tr-TR";
            }
            else if (ctx.SourceLang != "tr-TR" &&
                     ctx.TargetLang != "tr-TR" &&
                     MessageFilter.LooksTurkish(plainIn))
            {
                OnLog?.Invoke(
                    $"Mensagem de entrada em turco; traduzindo tr-TR -> {ctx.TargetLang} " +
                    $"(servidor configurado={_cfg.ServerLanguage})");
                ctx.SourceLang = "tr-TR";
            }
        }

        // Saída em português nunca pode sair em português: se o par do
        // seletor estiver invertido (servidor=pt-BR, meu=en) ou trocado,
        // a direção configurada vira pt→pt/en→pt e o personagem fala
        // português no servidor inglês. Texto de saída que parece pt-BR,
        // com inglês em qualquer lado do par, traduz pt-BR → inglês.
        var pairHasEnglish =
            LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).Code.StartsWith("en-") ||
            LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Code.StartsWith("en-");
        var pairHasPortuguese =
            LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).Code == "pt-BR" ||
            LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Code == "pt-BR";
        if (ctx.Outgoing && pairHasEnglish && pairHasPortuguese &&
            MessageFilter.LooksPortuguese(
                MessageFilter.StripWoWMarkup(cleanText), 1, out _) &&
            !(ctx.SourceLang == "pt-BR" &&
              (ctx.TargetLang ?? "").StartsWith("en-")))
        {
            var english = LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).Code.StartsWith("en-")
                ? LanguageCatalog.ServerOrDefault(_cfg.ServerLanguage).Code
                : LanguageCatalog.MineOrDefault(_cfg.MyLanguage).Code;
            OnLog?.Invoke(
                $"Saída em português com par invertido no seletor " +
                $"(servidor={_cfg.ServerLanguage}, meu={_cfg.MyLanguage}); " +
                $"traduzindo pt-BR → {english} mesmo assim");
            ctx.SourceLang = "pt-BR";
            ctx.TargetLang = english;
        }

        // 落盘留证：DLL 实际发来的请求文本 + 原始报文前 120 字节 hex（诊断编码损坏用）
        if (App.DebugMode) WriteTrafficLog(channel, cleanText, body);

        // Palavra/frase curta de saída ("oi", "bora", "valeu"): tradução
        // direta, sem modelo/cache/qualidade. O modelo devolve a palavra
        // igual e a qualidade rejeita, saindo o original sem traduzir.
        if (ctx.Outgoing &&
            (ctx.SourceLang == "pt-BR" && (ctx.TargetLang ?? "").StartsWith("en-")) &&
            ShortPhraseTranslator.TryTranslate(cleanText, out var direct))
        {
            Emit(TrafficKind.CacheHit, "D1", "palavra curta (direto)",
                direct, sw, ctx.Channel);
            await SendAsync(stream, 200, BuildChatResponse(direct),
                keepAlive, ct).ConfigureAwait(false);
            return;
        }

        // ---- Filter → Glossary → Cache ----
        foreach (var stage in _stages)
        {
            PipelineResult? result;
            try
            {
                result = await stage.ProcessAsync(ctx, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // 单个阶段异常不应中断翻译链路：记错误并放行
                OnLog?.Invoke($"Erro na etapa {stage.Id}: {ex.Message}");
                result = null;
            }

            if (result == null) continue;
            if (result.Kind == TrafficKind.CacheHit) Interlocked.Increment(ref CacheHitCount);
            else Interlocked.Increment(ref FilteredCount);

            var cleanContent = result.Content;
            Emit(result.Kind, result.RuleId, result.RuleName, cleanContent, sw, ctx.Channel);
            // 被过滤（频道关闭/质检拦截）→ error 体应答：驱动据此纯原文回显。
            // 原文当译文返回会让 replace 模式显示 [译] 原文，看起来"还在被翻译"。
            var resp = result.Kind == TrafficKind.Filtered
                ? "{\"error\":\"channel-filtered\"}"
                : BuildChatResponse(cleanContent);
            await SendAsync(stream, 200, resp, keepAlive, ct).ConfigureAwait(false);
            return;
        }

        // Anuncio de grupo en->pt ("LF1M naxx 10 heal"): direto, sem
        // servico (abreviacao pura voltava igual) e sem cache. Canal
        // desligado ja foi barrado no FilterStage acima.
        if (!ctx.Outgoing &&
            (ctx.SourceLang ?? "").StartsWith("en-") &&
            ctx.TargetLang == "pt-BR" &&
            ShortPhraseTranslator.TryTranslateGroupAnnouncement(
                ctx.OriginalText, out var announcement))
        {
            Emit(TrafficKind.CacheHit, "D2", "anúncio de grupo (direto)",
                announcement, sw, ctx.Channel);
            await SendAsync(stream, 200, BuildChatResponse(announcement),
                keepAlive, ct).ConfigureAwait(false);
            return;
        }

        // ---- Provider（DeepL/MyMemory，互为 reserva）----
        // Fila prioritária + coalescência: sussurro/grupo/guilda/raide e a
        // saída furam o flood do World; excesso de World mostra o original
        // (resposta de erro, igual a canal desligado) em vez de atrasar.
        // Saída tem orçamento total: não segura a mensagem do jogador
        // atrás de serviço lento/reserva; estourou, envia o original.
        using var outBudget = ctx.Outgoing
            ? CancellationTokenSource.CreateLinkedTokenSource(ct) : null;
        outBudget?.CancelAfter(TimeSpan.FromSeconds(10));
        var effCt = outBudget?.Token ?? ct;
        (ProviderReply reply, bool shed) first;
        try { first = await TranslateQueuedAsync(ctx, effCt).ConfigureAwait(false); }
        catch (OperationCanceledException) when (ctx.Outgoing && !ct.IsCancellationRequested)
        {
            OnLog?.Invoke($"Saída demorou demais; enviando o original: {ctx.OriginalText}");
            first = (new ProviderReply(false, "", ctx.OriginalText, "tempo esgotado na saída"), false);
        }
        var (reply, shed) = first;
        if (shed)
        {
            Interlocked.Increment(ref FilteredCount);
            OnLog?.Invoke($"Mensagem sem tradução (fila cheia, canal {channel ?? "-"}): {ctx.OriginalText}");
            Emit(TrafficKind.Filtered, "Q2", "fila cheia (World)",
                ctx.OriginalText, sw, channel);
            await SendAsync(stream, 200, "{\"error\":\"queue-shed\"}",
                keepAlive, ct).ConfigureAwait(false);
            return;
        }
        if (App.DebugMode)
            WriteTrafficLog(channel, "[REPLY:" + (reply.Ok ? "OK" : "FAIL") + "] " + reply.Translated, null);

        string finalText;
        TrafficKind kind;
        string ruleId;
        string ruleName;
        if (reply.Ok)
        {
            // 术语占位符还原（缓存里存还原后的最终译文）
            var (restored, allRestored) = GlossaryApplier.Restore(reply.Translated, ctx.GlossaryMap);
            if (!allRestored)
                OnLog?.Invoke($"Serviço mexeu nos placeholders; link/marca recuperado na tradução: {ctx.OriginalText}");
            finalText = restored.Trim();
            // Qualidade da saída pt→en: se o modelo devolveu texto ainda em
            // português (ou CJK/vazio), não envia como "tradução" nem grava
            // no cache — envia o original, como numa falha do provedor.
            // Inglês normal com apóstrofos (don't/can't) é aceito.
            var qReason = "";
            // Qualidade pt→en só no par padrão; outro par aceita a
            // tradução do serviço (só vazio reprova).
            var checkEnglish = ctx.Outgoing &&
                (ctx.SourceLang == "pt-BR" && (ctx.TargetLang ?? "").StartsWith("en-"));
            if (finalText.Length == 0 ||
                (checkEnglish &&
                !MessageFilter.IsAcceptableOutgoingEnglish(finalText, out qReason)))
            {
                // Antes o motivo (qReason) e o texto reprovado não iam pro
                // log: a linha Q1 não dizia POR QUE reprovou. Agora diz, e
                // tenta traduzir mais uma vez antes de enviar o original.
                var firstRejected = finalText;
                var firstReason = qReason;
                OnLog?.Invoke($"Tradução reprovada na qualidade ({(finalText.Length == 0 ? "vazia/só prefixo" : qReason)}): '{finalText}' de '{ctx.OriginalText}'; tentando no serviço reserva");
                // Reserva (DeepL↔MyMemory), não o mesmo serviço: repetir
                // nele devolve o mesmo texto reprovado e saía o original
                // em português (Q1 "vou testar aqui pra ver se deu certo
                // o seu idioma", 1586ms).
                (ProviderReply retry, bool retryShed) retryPair;
                try { retryPair = await TranslateQueuedAsync(ctx, effCt, alternate: true).ConfigureAwait(false); }
                catch (OperationCanceledException) when (ctx.Outgoing && !ct.IsCancellationRequested)
                { retryPair = (new ProviderReply(false, "", ctx.OriginalText, "tempo esgotado na saída"), false); }
                var (retry, retryShed) = retryPair;
                if (!retryShed && retry.Ok)
                {
                    var (restored2, _) = GlossaryApplier.Restore(retry.Translated, ctx.GlossaryMap);
                    var retryText = restored2.Trim();
                    if (retryText.Length > 0 &&
                        (!checkEnglish ||
                         MessageFilter.IsAcceptableOutgoingEnglish(retryText, out qReason)))
                    {
                        finalText = retryText;
                        kind = TrafficKind.Service;
                        ruleId = "M1";
                        ruleName = "tradução do serviço (2ª tentativa)";
                        _cacheStage.Put(ctx, finalText);
                        Interlocked.Increment(ref ServiceCount);
                        goto QualityDone;
                    }
                    OnLog?.Invoke($"2ª tentativa também reprovada ({qReason}): '{retryText}'");
                    // Melhor esforço: tradução reprovada mas diferente do
                    // original (e sem CJK) é melhor que falar português
                    // no servidor inglês. Envia sem gravar no cache.
                    var best = retryText.Length > 0 &&
                               !qReason.Contains("CJK") &&
                               !string.Equals(retryText.Trim(), ctx.OriginalText.Trim(),
                                   StringComparison.OrdinalIgnoreCase)
                        ? retryText
                        : firstRejected.Length > 0 &&
                          !firstReason.Contains("CJK") &&
                          !string.Equals(firstRejected.Trim(), ctx.OriginalText.Trim(),
                              StringComparison.OrdinalIgnoreCase)
                            ? firstRejected
                            : "";
                    if (checkEnglish && best.Length > 0)
                    {
                        OnLog?.Invoke($"Enviando a melhor tradução mesmo reprovada na qualidade: '{best}'");
                        finalText = best;
                        kind = TrafficKind.Service;
                        ruleId = "M1";
                        ruleName = "tradução aceita (qualidade reprovou, melhor que o original)";
                        Interlocked.Increment(ref ServiceCount);
                        goto QualityDone;
                    }
                }
                // Reserva falhou/foi descartada: mesmo melhor esforço com
                // a primeira tradução, se ela já difere do original.
                if (checkEnglish && firstRejected.Length > 0 &&
                    !firstReason.Contains("CJK") &&
                    !string.Equals(firstRejected.Trim(), ctx.OriginalText.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    OnLog?.Invoke($"Enviando a melhor tradução mesmo reprovada na qualidade: '{firstRejected}'");
                    finalText = firstRejected;
                    kind = TrafficKind.Service;
                    ruleId = "M1";
                    ruleName = "tradução aceita (qualidade reprovou, melhor que o original)";
                    Interlocked.Increment(ref ServiceCount);
                    goto QualityDone;
                }
                OnLog?.Invoke($"Enviando o original sem traduzir: {ctx.OriginalText}");
                finalText = ctx.OriginalText;
                kind = TrafficKind.ServiceError;
                ruleId = "Q1";
                // Motivo na própria linha da tabela (antes só ia pro log
                // completo e a foto do Alan mostrava só o texto genérico).
                ruleName = "saída reprovada na qualidade" +
                    (string.IsNullOrWhiteSpace(qReason) ? "" : ": " + qReason);
                Interlocked.Increment(ref ErrorCount);
            }
            else
            {
                kind = TrafficKind.Service;
                ruleId = "M1";
                ruleName = "tradução do serviço";
                _cacheStage.Put(ctx, finalText);
                Interlocked.Increment(ref ServiceCount);
            }
            QualityDone: ;
        }
        else
        {
            // 上游不可用时回显原文，保证游戏内不报错、聊天不被吞（v1 已验证取舍）
            finalText = ctx.OriginalText;
            kind = TrafficKind.ServiceError;
            ruleId = "ERR";
            ruleName = "falha do serviço: " + ShortReason(reply.Error);
            OnLog?.Invoke($"Falha do serviço ({channel ?? "-"}): {reply.Error}");
            Interlocked.Increment(ref ErrorCount);
        }

        // Saida: registra o texto FINAL que vai pro chat dos outros, com o
        // link do item ja restaurado, pra conferir no console se o link
        // saiu valido (|Hitem:...|h[Nome]|h) ou se sumiu no caminho.
        if (ctx.Outgoing)
            OnLog?.Invoke($"Saida final ({channel}): {finalText}");

        Emit(kind, ruleId, ruleName, kind == TrafficKind.ServiceError
            ? $"{ctx.OriginalText} | {reply.Error}" : ctx.OriginalText, sw, channel);

        var payload = Encoding.UTF8.GetBytes(BuildChatResponse(finalText));
        await SendRawAsync(stream, 200, payload, "application/json", keepAlive, ct)
            .ConfigureAwait(false);
    }


    /// <summary>Motivo curto pra caber na coluna do log (o completo vai
    /// na linha de log e no texto da linha de tráfego).</summary>
    private static string ShortReason(string? error)
    {
        if (string.IsNullOrWhiteSpace(error)) return "sem motivo informado";
        var e = error.Trim();
        return e.Length <= 70 ? e : e[..70] + "…";
    }

    // ==================== fila do modelo: prioridade + coalescência ====================
    // Sem fila aqui, um flood do World
    // gasta cota na ordem de chegada e um sussurro espera atrás de
    // dezenas de mensagens do World. Aqui só uma tradução roda por vez;
    // sussurro/grupo/guilda/raide e a saída do jogador furam a fila, e o
    // excesso de baixa prioridade (World/canais numerados) é descartado para
    // o original em vez de chegar atrasado. Pedidos idênticos simultâneos
    // (mesma frase repetida no flood) compartilham uma única tradução.

    private readonly object _gateLock = new();
    private int _gateBusy;
    private const int GateConcurrency = 4;
    private long _gateSeq;
    private readonly List<(int Priority, long Seq, TaskCompletionSource<bool> Tcs)> _gateQueue = new();
    private readonly Dictionary<string, Task<(ProviderReply Reply, bool Shed)>> _inflight = new();

    /// <summary>0 = alta (saída, sussurro, grupo, guilda, raide),
    /// 1 = média (local, gritar, campo de batalha), 2 = baixa (World,
    /// canais numerados, sem tag).</summary>
    private static int PriorityOf(TranslationContext ctx)
    {
        // Aviso de raide (entrada e saida): prioridade maxima, fura
        // toda a fila (so espera a traducao ja em andamento no modelo),
        // sem debounce. Loot/roll nao pode atrasar atras do World.
        if (ctx.Channel == "RAID_WARNING" || ctx.Channel == "PT2EN_RW") return -1;
        if (ctx.Outgoing) return 0;
        return ctx.Channel switch
        {
            "WHISPER" or "PARTY" or "GUILD" or "RAID" => 0,
            "SAY" or "YELL" or "BATTLEGROUND" => 1,
            _ => 2,
        };
    }

    /// <returns>true = pode traduzir agora; false = descartado pela fila
    /// cheia (só baixa prioridade), mostrar o original.</returns>
    private async Task<bool> AcquireGateAsync(int priority, CancellationToken ct)
    {
        TaskCompletionSource<bool> tcs;
        lock (_gateLock)
        {
            if (_gateBusy < GateConcurrency && _gateQueue.Count == 0)
            {
                _gateBusy++;
                return true;
            }
            if (priority >= 2 && _gateQueue.Count >= Math.Max(1, _cfg.MaxQueuedLowPriority))
                return false;
            tcs = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _gateQueue.Add((priority, _gateSeq++, tcs));
        }
        using var reg = ct.Register(() =>
        {
            lock (_gateLock)
                _gateQueue.RemoveAll(w => w.Tcs == tcs);
            tcs.TrySetCanceled(ct);
        });
        return await tcs.Task.ConfigureAwait(false);
    }

    private void ReleaseGate()
    {
        TaskCompletionSource<bool>? next = null;
        lock (_gateLock)
        {
            if (_gateQueue.Count == 0)
            {
                if (_gateBusy > 0) _gateBusy--;
                return;
            }
            var best = 0;
            for (var i = 1; i < _gateQueue.Count; i++)
                if (_gateQueue[i].Priority < _gateQueue[best].Priority ||
                    (_gateQueue[i].Priority == _gateQueue[best].Priority &&
                     _gateQueue[i].Seq < _gateQueue[best].Seq))
                    best = i;
            next = _gateQueue[best].Tcs;
            _gateQueue.RemoveAt(best);
            // vaga passa direto para o próximo (contagem igual).
        }
        next.TrySetResult(true);
    }

    /// <summary>
    /// Traduz com fila prioritária e coalescência: pedidos idênticos em
    /// andamento (mesma direção + mesmo texto já com placeholders do
    /// glossário) esperam a mesma tradução em vez de gastar o modelo de novo.
    /// Shed=true quando a fila de baixa prioridade estava cheia.
    /// </summary>
    private Task<(ProviderReply Reply, bool Shed)> TranslateQueuedAsync(
        TranslationContext ctx, CancellationToken ct, bool alternate = false)
    {
        var key = (ctx.Outgoing ? "pt>en|" : "in>pt|") +
                  (alternate ? "alt|" : "") + ctx.Text.Trim();
        lock (_gateLock)
        {
            if (_inflight.TryGetValue(key, out var existing))
                return existing;
            var task = TranslateQueuedCoreAsync(key, ctx, ct, alternate);
            _inflight[key] = task;
            return task;
        }
    }

    private async Task<(ProviderReply Reply, bool Shed)> TranslateQueuedCoreAsync(
        string key, TranslationContext ctx, CancellationToken ct, bool alternate = false)
    {
        try
        {
            // Debounce só do World: segura 120ms pra repetição do flood
            // entrar na coalescência em vez de gastar o modelo de novo.
            if (PriorityOf(ctx) >= 2 && _cfg.LowPriorityDebounceMs > 0)
                await Task.Delay(Math.Clamp(_cfg.LowPriorityDebounceMs, 0, 1000), ct)
                    .ConfigureAwait(false);
            if (!await AcquireGateAsync(PriorityOf(ctx), ct).ConfigureAwait(false))
                return (new ProviderReply(false, "", ctx.OriginalText,
                    "fila de tradução cheia"), true);
            try
            {
                var reply = alternate
                    ? await _providers.TranslateAlternateAsync(ctx, ct)
                        .ConfigureAwait(false)
                    : await _providers.TranslateAsync(ctx, ct)
                        .ConfigureAwait(false);
                if (!reply.Ok && !ctx.Outgoing)
                {
                    OnLog?.Invoke($"Falha do serviço, tentando de novo: {ctx.OriginalText} ({reply.Error})");
                    await Task.Delay(500, ct).ConfigureAwait(false);
                    reply = await _providers.TranslateAsync(ctx, ct)
                        .ConfigureAwait(false);
                }
                return (reply, false);
            }
            finally
            {
                ReleaseGate();
            }
        }
        finally
        {
            lock (_gateLock) _inflight.Remove(key);
        }
    }

    /// <summary>从请求 JSON 中取出最后一条 user 消息作为待译文本。</summary>
    private static readonly object _trafficLogLock = new();

    /// <summary>
    /// 将 DLL 发来的请求原文与原始报文 hex 追加到 proxy_traffic.log。
    /// 诊断插件编码损坏的唯一铁证：能看出 DLL 到底发的是 UTF-8 中文、\uXXXX 还是 '?????'。
    /// </summary>
    private static void WriteTrafficLog(string? channel, string text, byte[]? rawBody)
    {
        try
        {
            var hex = rawBody == null
                ? "-"
                : string.Concat(rawBody.Take(120).Select(b => b.ToString("x2")));
            var line = $"{DateTime.Now:HH:mm:ss.fff}\t{(channel ?? "-")}\t{text.Replace('\n', ' ')}\tHEX:{hex}\n";
            lock (_trafficLogLock)
                File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "proxy_traffic.log"), line, new System.Text.UTF8Encoding(false));
        }
        catch { /* 日志失败不影响翻译 */ }
    }

    private static string ExtractUserContent(JsonDocument doc)
    {
        var userContent = string.Empty;
        if (doc.RootElement.TryGetProperty("messages", out var msgs) &&
            msgs.ValueKind == JsonValueKind.Array)
        {
            for (var i = msgs.GetArrayLength() - 1; i >= 0; i--)
            {
                var m = msgs[i];
                if (m.TryGetProperty("role", out var r) && r.GetString() == "user" &&
                    m.TryGetProperty("content", out var c))
                {
                    userContent = c.GetString() ?? string.Empty;
                    break;
                }
            }
        }
        return userContent;
    }

    /// <summary>
    /// 进程级共享 HttpClient（SocketsHttpHandler 连接池）。
    /// 修复 v1 每请求 new HttpClient 的 TIME_WAIT 耗尽问题。
    /// </summary>
    internal static class SharedHttp
    {
        internal static readonly HttpClient Client = new(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            MaxConnectionsPerServer = 16,
        })
        {
            Timeout = Timeout.InfiniteTimeSpan, // 每请求用 CTS 控制
        };

        public static async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage req, int timeoutSec, CancellationToken ct)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, ct);
            return await Client.SendAsync(req, linked.Token).ConfigureAwait(false);
        }
    }

    /// <summary>Resposta no formato que a DLL espera (chat/completions local).</summary>
    private static string BuildChatResponse(string translated)
    {
        using var ms = new MemoryStream();
        // UnsafeRelaxedJsonEscaping：非 ASCII（中文）保持原生 UTF-8，不写 \uXXXX——
        // Track B DLL 的 JSON 解析按 UTF-8 裸字节透传，\u 会显示成 ?
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }))
        {
            w.WriteStartObject();
            w.WriteString("id", "chatcmpl-wtc");
            w.WriteString("object", "chat.completion");
            w.WriteNumber("created", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            w.WriteString("model", "WoWTranslateControl");
            w.WritePropertyName("choices");
            w.WriteStartArray();
            w.WriteStartObject();
            w.WriteNumber("index", 0);
            w.WritePropertyName("message");
            w.WriteStartObject();
            w.WriteString("role", "assistant");
            w.WriteString("content", translated);
            w.WriteEndObject();
            w.WriteString("finish_reason", "stop");
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static async Task SendAsync(NetworkStream stream, int status, string body,
        bool keepAlive, CancellationToken ct)
        => await SendRawAsync(stream, status, Encoding.UTF8.GetBytes(body),
            "application/json", keepAlive, ct).ConfigureAwait(false);

    private static async Task SendRawAsync(NetworkStream stream, int status, byte[] body,
        string contentType, bool keepAlive, CancellationToken ct)
    {
        var reason = status switch
        {
            200 => "OK",
            400 => "Bad Request",
            429 => "Too Many Requests",
            502 => "Bad Gateway",
            _ => "OK"
        };
        var head = new StringBuilder();
        head.Append("HTTP/1.1 ").Append(status).Append(' ').Append(reason).Append("\r\n");
        head.Append("Content-Type: ").Append(contentType).Append("; charset=utf-8\r\n");
        head.Append("Content-Length: ").Append(body.Length).Append("\r\n");
        head.Append("Connection: ").Append(keepAlive ? "keep-alive" : "close").Append("\r\n");
        head.Append("Access-Control-Allow-Origin: *\r\n");
        head.Append("\r\n");

        var headBytes = Encoding.UTF8.GetBytes(head.ToString());
        await stream.WriteAsync(headBytes, ct).ConfigureAwait(false);
        if (body.Length > 0) await stream.WriteAsync(body, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private void Emit(TrafficKind kind, string ruleId, string ruleName, string content,
        Stopwatch sw, string? channel = null)
    {
        sw.Stop();
        var entry = new TrafficEntry(DateTime.Now, kind, ruleId, ruleName,
            Truncate(content, 160), (int)sw.ElapsedMilliseconds, channel);
        OnTraffic?.Invoke(entry);
    }

    private static string Truncate(string s, int max)
        => string.IsNullOrEmpty(s) || s.Length <= max ? s : s[..max] + "…";

    public void Dispose()
    {
        Stop();
        _cacheStage.Dispose();
        _cts?.Dispose();
    }
}
