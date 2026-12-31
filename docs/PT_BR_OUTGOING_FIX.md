# Correção: envio pt-BR não traduzia

Causas prováveis tratadas:
1. Detecção de português no envio era estreita: frases curtas de grupo como
   "bora", "puxa o boss", "cura eu", "espera ai" não tinham palavra da lista
   e saíam sem traduzir. Lista expandida + qualquer acento pt conta.
2. WoWTranslateDirect.json antigo na pasta do jogo podia manter
   outgoingMode/outOff (ex.: PARTY desligado) mesmo com a interface ligada:
   a sincronização na abertura só rodava em modo debug. Agora sempre sincroniza.
3. Recarregar a UI (assistente) disparava handlers com estado parcial;
   guarda _loadingUi evita salvar canais pela metade.
4. Diagnóstico: WTC_OUTSKIP why=mode-off|channel-off|channel-type|not-portuguese
   (primeiras 8) no log da DLL.

Alívio imediato sem atualização (settings.json ao lado do console):
  "DirectOutgoingMode": "replace"
  "DirectOutgoingOffChannels": ""   (ou sem PARTY na lista)
Depois reabrir o console, conferir "Tradução de envio" = Enviar só em inglês,
"Grupo" marcado em Canais de envio, e /reload no jogo. Banner deve mostrar
outgoing=replace.

## Sussurro (/w) também não traduzia
WHISPER já estava em OUT_TYPES e o alvo (4º argumento do SendChatMessage)
já era preservado na fila assíncrona. Causas tratadas:
- Frases curtas típicas de sussurro ("oi", "convida eu", "pode ajudar?")
  caíam na detecção estreita: vocabulário de sussurro adicionado
  (ajudar/convida/convite/chama/queria/entendi/chegando/duvida etc.).
- Caminhos de sussurro (responder /r, menu de contexto) podem passar o
  alvo vazio: driver agora normaliza o chatType e, se WHISPER sem alvo,
  recupera do ChatFrameEditBox tellTarget / LAST_TELL_TARGET antes de
  enfileirar, preservando o destinatário na tradução assíncrona.
- Caixinhas de canais de envio no console agora nascem marcadas
  (IsChecked=True), incluindo Sussurro; a guarda _loadingUi impede
  salvar estado parcial na abertura.
Alívio imediato: conferir "Sussurro" marcado em Canais de envio,
DirectOutgoingOffChannels sem WHISPER, /reload, testar
/w <jogador> preciso de ajuda e depois /w <jogador> convida eu.
