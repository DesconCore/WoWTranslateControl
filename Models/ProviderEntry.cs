using System;

namespace WoWTranslateControl.Models;

/// <summary>
/// 可添加的远程翻译服务条目（v50 Provider 添加模式）。
/// 本地 llama 不在此列——它由 ActiveProviderId = "local" 特指。
/// </summary>
public sealed class ProviderEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>显示名（服务控制下拉列表里展示）。</summary>
    public string Name { get; set; } = "";

    /// <summary>"openai", "deepl" ou "mymemory" (gratuito, sem chave).</summary>
    public string Type { get; set; } = "openai";

    /// <summary>OpenAI 兼容端点完整 URL（含 /v1/chat/completions）。仅 Type=openai; DeepL detecta o endpoint pela chave.</summary>
    public string Endpoint { get; set; } = "";

    /// <summary>API 密钥（明文本机保存，随 settings.json）。OpenAI e DeepL.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>模型名。仅 Type=openai。</summary>
    public string Model { get; set; } = "";

    /// <summary>E-mail de contato opcional do MyMemory: com ele a cota
    /// gratuita sobe de 5.000 para 50.000 caracteres/dia. Sem chave.</summary>
    public string ContactEmail { get; set; } = "";

    /// <summary>类型显示名（列表/下拉用）。</summary>
    public string TypeLabel => Type == "deepl" ? "DeepL (API oficial)" : Type == "mymemory" ? "MyMemory (gratuito)" : "Compatível com OpenAI";

    /// <summary>Resumo na lista (diálogo de gerenciamento).</summary>
    public string Summary => Type == "mymemory"
        ? (string.IsNullOrWhiteSpace(ContactEmail) ? "sem e-mail: 5.000 caracteres/dia" : "com e-mail: 50.000 caracteres/dia")
        : Type == "deepl"
        ? (string.IsNullOrWhiteSpace(ApiKey) ? "sem chave de API"
           : ApiKey.TrimEnd().EndsWith(":fx", System.StringComparison.OrdinalIgnoreCase)
               ? "plano Free (api-free.deepl.com)" : "plano Pro (api.deepl.com)")
        : Model;

}
