using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WoWTranslateControl.Core.Pipeline;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core.Providers;

/// <summary>
/// Provider 管理器（v50 添加模式）：ActiveProviderId 指向唯一生效服务。
///   "local" → 本地 llama；其余 → Providers 列表对应条目
///   （openai 兼容 / DeepL / MyMemory gratuito）。
/// 服务不存在（如条目被删）时回落本地 llama 并记日志。
/// DeepL 失败（sem chave, cota, rede）时 tenta o llama local como
/// fallback; se ele também falhar, Ok=false e o代理回显原文。
/// </summary>
public sealed class ProviderManager
{
    /// <summary>本地 llama 服务在 ActiveProviderId 里的保留 Id。</summary>
    public const string LocalId = "local";

    private readonly AppConfig _cfg;
    private readonly LlamaCppUpstreamProvider _llama;
    private readonly Dictionary<string, OpenAiCompatProvider> _openai = new();
    private readonly Dictionary<string, DeepLProvider> _deepl = new();
    private readonly Dictionary<string, MyMemoryProvider> _mymemory = new();

    public event Action<string>? OnLog;

    public ProviderManager(AppConfig cfg)
    {
        _cfg = cfg;
        _llama = new LlamaCppUpstreamProvider(cfg);
    }

    public ProviderEntry? ActiveEntry =>
        _cfg.Providers.FirstOrDefault(p => p.Id == _cfg.ActiveProviderId);

    /// <summary>当前服务是否需要本地 llama-server 进程（配置失效也回落本地）。</summary>
    public bool NeedsLlama => _cfg.ActiveProviderId == LocalId || ActiveEntry == null;

    /// <summary>当前服务的显示名（UI / 日志用）。</summary>
    public string ActiveDisplayName
    {
        get
        {
            if (NeedsLlama) return "llama-server local (IA local)";
            var e = ActiveEntry!;
            return $"{e.Name}（{e.TypeLabel}）";
        }
    }

    /// <summary>当前服务的 Provider 类型 Id（诊断/测试输出用）。</summary>
    public string PrimaryId =>
        NeedsLlama ? LlamaCppUpstreamProvider.ProviderId
        : ActiveEntry!.Type == "deepl" ? DeepLProvider.ProviderId
        : ActiveEntry!.Type == "mymemory" ? MyMemoryProvider.ProviderId
        : OpenAiCompatProvider.ProviderId;

    public async Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
    {
        var entry = ActiveEntry;
        if (NeedsLlama)
        {
            if (_cfg.ActiveProviderId != LocalId)
                OnLog?.Invoke($"O serviço configurado {_cfg.ActiveProviderId} não existe (pode ter sido excluído); voltando ao llama local");
            return await _llama.TranslateAsync(ctx, ct).ConfigureAwait(false);
        }

        // Provedor externo (DeepL ou compatível com OpenAI): uma nova
        // tentativa em falha passageira (rede/429/5xx), depois fallback
        // pro llama local. Antes só o DeepL tinha fallback: serviço
        // personalizado falhando virava "falha do serviço" e a mensagem
        // saía sem tradução, sem o motivo aparecer na linha do log.
        Func<Task<ProviderReply>> callExternal;
        string externalName;
        if (entry.Type == "deepl")
        {
            if (!_deepl.TryGetValue(entry.Id, out var deepl))
                _deepl[entry.Id] = deepl = new DeepLProvider(_cfg, entry);
            externalName = "DeepL";
            callExternal = () => deepl.TranslateAsync(ctx, ct);
        }
        else if (entry.Type == "mymemory")
        {
            if (!_mymemory.TryGetValue(entry.Id, out var mm))
                _mymemory[entry.Id] = mm = new MyMemoryProvider(_cfg, entry);
            externalName = "MyMemory";
            callExternal = () => mm.TranslateAsync(ctx, ct);
        }
        else
        {
            if (!_openai.TryGetValue(entry.Id, out var provider))
                _openai[entry.Id] = provider = new OpenAiCompatProvider(_cfg, entry);
            externalName = entry.Name;
            callExternal = () => provider.TranslateAsync(ctx, ct);
        }

        var reply = await callExternal().ConfigureAwait(false);
        if (reply.Ok) return reply;

        if (IsTransient(reply.Error))
        {
            OnLog?.Invoke($"{externalName} falhou ({reply.Error}); tentando de novo uma vez");
            try { await Task.Delay(800, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return reply; }
            reply = await callExternal().ConfigureAwait(false);
            if (reply.Ok) return reply;
        }

        OnLog?.Invoke($"{externalName} falhou ({reply.Error}); tentando o llama local");
        var fallback = await _llama.TranslateAsync(ctx, ct).ConfigureAwait(false);
        if (fallback.Ok)
        {
            // Reserva funcionou: mensagem traduzida, sem linha ERR.
            OnLog?.Invoke($"Reserva local traduziu no lugar do {externalName}");
            return fallback;
        }
        OnLog?.Invoke("llama local também não respondeu (ligue o llama-server para ter fallback)");
        // Motivo completo na linha do log: provedor + causa + fallback.
        return new ProviderReply(false, reply.RawBody, ctx.OriginalText,
            $"{externalName}: {reply.Error} | llama local: {fallback.Error}");
    }

    /// <summary>Falha passageira vale uma nova tentativa; chave inválida,
    /// cota esgotada e serviço mal configurado, não.</summary>
    private static bool IsTransient(string error)
    {
        if (string.IsNullOrEmpty(error)) return false;
        foreach (var marker in new[]
        {
            "400", "401", "403", "456", "sem chave", "sem endereço", "sem nome do modelo",
            "chave inválida", "cota", "limite diário", "e-mail de contato inválido",
        })
            if (error.Contains(marker, StringComparison.OrdinalIgnoreCase))
                return false;
        return true;
    }
}
