# Tradução na mesma janela de chat

Base: `af7a19f`

## Problema
Mensagem de guilda/raide traduzida aparecia na janela General
(esquerda), enquanto o original e a conversa da guilda/raide ficavam
na janela separada (direita). Causa: `DisplayLine` sempre usava
`DEFAULT_CHAT_FRAME`, ignorando canal/janela da mensagem.

## Correção (driver Lua 335 + x64)
- O filtro de supressão (`ChatFrame_AddMessageEventFilter`) é chamado
  por frame para cada janela que exibiria o original; esses frames são
  registrados na entrada pendente (`RecordFrame`), nos modos replace
  e both.
- A tradução e o eco do original (falha/timeout) são exibidos nesses
  mesmos frames.
- Sem registro (captura pelo frame de eventos), as janelas são
  calculadas por `GetChatWindowMessages`/`GetChatWindowChannels`
  pelo tipo da mensagem e, em canal customizado, nome/número do canal.
- Sem nenhuma janela correspondente, cai no `DEFAULT_CHAT_FRAME`
  como antes.

## Teste
Publicar, compilar, fechar/abrir o jogo (DLL nova), deixar guilda ou
raide numa janela separada e receber mensagem: a tradução tem que
aparecer na mesma janela do original, não no General.
