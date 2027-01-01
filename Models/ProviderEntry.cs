using System;

namespace WoWTranslateControl.Models;

/// <summary>Serviço de tradução: DeepL, MyMemory e LibreTranslate local.</summary>
public sealed class ProviderEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    /// <summary>"deepl", "mymemory" ou "libretranslate" (local, gratuito).</summary>
    public string Type { get; set; } = "mymemory";
    /// <summary>Chave de API do DeepL (texto puro neste PC). MyMemory não usa.</summary>
    public string ApiKey { get; set; } = "";
    /// <summary>E-mail de contato opcional do MyMemory: cota 5.000 -> 50.000 caracteres/dia.</summary>
    public string ContactEmail { get; set; } = "";
    /// <summary>URL do LibreTranslate local (padrão http://localhost:5000).</summary>
    public string BaseUrl { get; set; } = "http://localhost:5000";
    public string TypeLabel => Type switch { "deepl" => "DeepL (API oficial)", "libretranslate" => "LibreTranslate (local)", _ => "MyMemory (gratuito)" };
    public string Summary => Type == "libretranslate"
        ? (string.IsNullOrWhiteSpace(BaseUrl) ? "http://localhost:5000" : BaseUrl.Trim())
        : Type == "mymemory"
        ? (string.IsNullOrWhiteSpace(ContactEmail) ? "sem e-mail: 5.000 caracteres/dia" : "com e-mail: 50.000 caracteres/dia")
        : string.IsNullOrWhiteSpace(ApiKey) ? "sem chave de API"
        : ApiKey.TrimEnd().EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
            ? "plano Free (api-free.deepl.com)" : "plano Pro (api.deepl.com)";
}
