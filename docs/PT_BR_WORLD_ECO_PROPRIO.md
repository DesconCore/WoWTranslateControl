# /5 world: propria mensagem nao aparecia

Base: 99680bc (branch 3.0)

## Auditoria
- A saida CHANNEL preservava o 4o argumento sem conferir: SendChatMessage
  CHANNEL exige o NUMERO do canal; se alguma UI entrega nome/texto
  ("world"/"5"), o cliente falha em silencio e nada aparece.
- Mesmo enviando, se o eco do servidor nao volta ou nao cai na janela
  onde o Alan olha, ele nao se ve falando no /5.

## Correcao (driver Lua 335 + x64)
- NormalizeChannelTarget: numero direto, GetChannelName(nome) ou
  channelTarget da caixa de chat; aplicado na captura e no envio
  (traduzido, fallback, timeout, passthrough e modo both).
- Eco proprio com watchdog: todo envio CHANNEL e registrado; se em
  2.5s nao voltar CHAT_MSG_CHANNEL do proprio personagem com o mesmo
  texto, a linha e mostrada localmente nas janelas que exibem esse
  canal (ou DEFAULT_CHAT_FRAME), no formato [5. world] [Nome]: texto.
  Eco normal do servidor cancela o registro: sem duplicar.

## Teste
Publicar, compilar pelo Actions, baixar o artefato, extrair por cima
mantendo settings.json, fechar/abrir o jogo (DLL nova) e falar no /5:
a mensagem tem que aparecer (eco do servidor ou linha local em ~2.5s).
