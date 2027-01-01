namespace WoWTranslateControl.Core.Providers;

/// <summary>
/// Resultado de uma chamada de tradução (DeepL/MyMemory), compartilhado
/// entre os provedores, o ProviderManager e o ProxyServer.
/// Antes morava no arquivo do provedor local removido; fica aqui, em
/// arquivo próprio, para não sumir junto com nenhum provedor.
/// </summary>
public sealed record ProviderReply(bool Ok, string RawBody, string Translated, string Error);
