using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WoWTranslateControl.Core.Pipeline;
using WoWTranslateControl.Models;

namespace WoWTranslateControl.Core.Providers;

/// <summary>
/// DeepL, MyMemory e LibreTranslate local. O serviço ativo traduz primeiro (uma nova
/// tentativa em falha passageira); se falhar, o outro tipo assume como
/// reserva. Sem nenhum serviço válido, erro em pt-BR (a configuração é
/// normalizada na abertura para sempre existir ao menos o MyMemory).
/// </summary>
public sealed class ProviderManager
{
    private readonly AppConfig _cfg;
    private readonly Dictionary<string, DeepLProvider> _deepl = new();
    private readonly Dictionary<string, MyMemoryProvider> _mymemory = new();
    private readonly Dictionary<string, LibreTranslateProvider> _libre = new();
    public event Action<string>? OnLog;
    public ProviderManager(AppConfig cfg) => _cfg = cfg;

    public ProviderEntry? ActiveEntry =>
        _cfg.Providers.FirstOrDefault(p => p.Id == _cfg.ActiveProviderId)
        ?? _cfg.Providers.FirstOrDefault();

    public string ActiveDisplayName => ActiveEntry is { } e
        ? $"{e.Name} ({e.TypeLabel})" : "nenhum serviço configurado";

    public string PrimaryId => ActiveEntry?.Type switch
    {
        "deepl" => DeepLProvider.ProviderId,
        "libretranslate" => LibreTranslateProvider.ProviderId,
        _ => MyMemoryProvider.ProviderId,
    };

    private Func<Task<ProviderReply>> Call(ProviderEntry e, TranslationContext ctx, CancellationToken ct)
    {
        if (e.Type == "deepl")
        {
            if (!_deepl.TryGetValue(e.Id, out var d)) _deepl[e.Id] = d = new DeepLProvider(_cfg, e);
            return () => d.TranslateAsync(ctx, ct);
        }
        if (e.Type == "libretranslate")
        {
            if (!_libre.TryGetValue(e.Id, out var l)) _libre[e.Id] = l = new LibreTranslateProvider(_cfg, e);
            return () => l.TranslateAsync(ctx, ct);
        }
        if (!_mymemory.TryGetValue(e.Id, out var m)) _mymemory[e.Id] = m = new MyMemoryProvider(_cfg, e);
        return () => m.TranslateAsync(ctx, ct);
    }

    public Task<ProviderReply> TranslateAsync(TranslationContext ctx, CancellationToken ct)
        => TranslateCoreAsync(ctx, ct, alternateFirst: false);

    /// <summary>Reserva primeiro (outro tipo de serviço): usado quando o
    /// serviço ativo respondeu, mas a qualidade reprovou o texto (ex.:
    /// devolveu português numa saída pt→en). Repetir no mesmo serviço
    /// devolve o mesmo texto reprovado; o outro (DeepL↔MyMemory) costuma
    /// traduzir. Sem reserva, cai no ativo de novo.</summary>
    public Task<ProviderReply> TranslateAlternateAsync(TranslationContext ctx, CancellationToken ct)
        => TranslateCoreAsync(ctx, ct, alternateFirst: true);

    private async Task<ProviderReply> TranslateCoreAsync(
        TranslationContext ctx, CancellationToken ct, bool alternateFirst)
    {
        var active = ActiveEntry;
        if (active == null)
            return new ProviderReply(false, "", ctx.OriginalText,
                "nenhum serviço de tradução configurado: abra Gerenciar serviços e adicione MyMemory (gratuito), DeepL ou LibreTranslate");
        // Ativo primeiro; reserva = outro tipo primeiro, depois os demais.
        // alternateFirst (qualidade reprovou): outro tipo primeiro e o
        // ativo por último, pra não repetir a mesma resposta reprovada.
        var candidates = new List<ProviderEntry>();
        if (alternateFirst)
        {
            candidates.AddRange(_cfg.Providers.Where(p => p.Id != active.Id && p.Type != active.Type));
            candidates.AddRange(_cfg.Providers.Where(p => p.Id != active.Id && p.Type == active.Type));
            candidates.Add(active);
        }
        else
        {
            candidates.Add(active);
            candidates.AddRange(_cfg.Providers.Where(p => p.Id != active.Id && p.Type != active.Type));
            candidates.AddRange(_cfg.Providers.Where(p => p.Id != active.Id && p.Type == active.Type));
        }

        ProviderReply? last = null;
        var errors = new List<string>();
        for (var i = 0; i < candidates.Count; i++)
        {
            var e = candidates[i];
            var name = e.Type switch { "deepl" => "DeepL", "libretranslate" => "LibreTranslate", _ => "MyMemory" };
            var call = Call(e, ctx, ct);
            var reply = await call().ConfigureAwait(false);
            if (!reply.Ok && i == 0 && !ctx.Outgoing && IsTransient(reply.Error))
            {
                OnLog?.Invoke($"{name} falhou ({reply.Error}); tentando de novo uma vez");
                try { await Task.Delay(800, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return reply; }
                reply = await call().ConfigureAwait(false);
            }
            if (reply.Ok)
            {
                if (i > 0) OnLog?.Invoke($"Reserva {name} traduziu no lugar do serviço ativo");
                return reply;
            }
            last = reply;
            errors.Add($"{name}: {reply.Error}");
            if (i + 1 < candidates.Count)
                OnLog?.Invoke($"{name} falhou ({reply.Error}); tentando a reserva");
        }
        return new ProviderReply(false, last?.RawBody ?? "", ctx.OriginalText,
            string.Join(" | ", errors));
    }

    private static bool IsTransient(string error)
    {
        if (string.IsNullOrEmpty(error)) return false;
        foreach (var marker in new[]
        {
            "400", "401", "403", "456", "sem chave", "chave inválida",
            "cota", "limite diário", "e-mail de contato inválido",
        })
            if (error.Contains(marker, StringComparison.OrdinalIgnoreCase))
                return false;
        return true;
    }
}
