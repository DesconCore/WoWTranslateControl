using System;

namespace WoWTranslateControl.Models;

/// <summary>Serviço de tradução: só DeepL e MyMemory (sem IA local/OpenAI).</summary>
public sealed class ProviderEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    /// <summary>"deepl" ou "mymemory" (gratuito, sem chave).</summary>
    public string Type { get; set; } = "mymemory";
    /// <summary>Chave de API do DeepL (texto puro neste PC). MyMemory não usa.</summary>
    public string ApiKey { get; set; } = "";
    /// <summary>E-mail de contato opcional do MyMemory: cota 5.000 -> 50.000 caracteres/dia.</summary>
    public string ContactEmail { get; set; } = "";
    public string TypeLabel => Type == "deepl" ? "DeepL (API oficial)" : "MyMemory (gratuito)";
    public string Summary => Type == "mymemory"
        ? (string.IsNullOrWhiteSpace(ContactEmail) ? "sem e-mail: 5.000 caracteres/dia" : "com e-mail: 50.000 caracteres/dia")
        : string.IsNullOrWhiteSpace(ApiKey) ? "sem chave de API"
        : ApiKey.TrimEnd().EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
            ? "plano Free (api-free.deepl.com)" : "plano Pro (api.deepl.com)";
}
