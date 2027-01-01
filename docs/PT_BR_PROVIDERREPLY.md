# ProviderReply restaurado

A compilação (run 39) quebrou porque o tipo `ProviderReply` era
definido no arquivo do provedor local removido na limpeza sem IA.
Ele volta em arquivo próprio compartilhado,
`Core/Providers/ProviderReply.cs`, com a mesma assinatura:
`ProviderReply(bool Ok, string RawBody, string Translated, string Error)`.

Varredura feita: nenhum outro tipo dos arquivos removidos
(llama/OpenAI/hardware/wizard/limpador de saída) é referenciado pelo
código restante; só o `ProviderReply` faltava. A interface
`ITranslationProvider` continua onde estava.
