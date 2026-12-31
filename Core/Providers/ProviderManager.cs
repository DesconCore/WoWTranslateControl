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
///   （openai 兼容 / DeepL API oficial）。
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

        if (entry.Type == "deepl")
        {
            if (!_deepl.TryGetValue(entry.Id, out var deepl))
                _deepl[entry.Id] = deepl = new DeepLProvider(_cfg, entry);

            var dreply = await deepl.TranslateAsync(ctx, ct).ConfigureAwait(false);
            if (dreply.Ok) return dreply;

            // Fallback local: DeepL sem chave/cota/rede não pode travar o
            // chat. Se o llama-server estiver ligado, ele traduz; se não
            // estiver, devolve a falha do DeepL e o代理 mostra o original.
            OnLog?.Invoke($"DeepL falhou ({dreply.Error}); tentando o llama local");
            var fallback = await _llama.TranslateAsync(ctx, ct).ConfigureAwait(false);
            if (fallback.Ok) return fallback;
            OnLog?.Invoke("llama local também não respondeu (ligue o llama-server para ter fallback)");
            return dreply;
        }

        if (!_openai.TryGetValue(entry.Id, out var provider))
            _openai[entry.Id] = provider = new OpenAiCompatProvider(_cfg, entry);

        var reply = await provider.TranslateAsync(ctx, ct).ConfigureAwait(false);
        if (!reply.Ok)
            OnLog?.Invoke($"Provider {entry.Name} falhou: {reply.Error}");
        return reply;
    }
}
