# Prefixo atualiza sem /reload (base 069d972)

Sintoma: meu idioma em turco, trocar pra portugues no console: a traducao
ja saia em portugues, mas o prefixo continuava [TR].

Causa: o console grava o WoWTranslateDirect.json na hora (prefixo [PT],
myLanguage pt-BR) e o proxy traduz pro idioma novo, mas o driver Lua ja
injetado guardava prefixo/idioma em locals da injecao. So o /reload
(reinjecao) relia.

Correcao:
- Driver Lua (335+x64): prefixo, meu idioma, displayMode e outgoing sao
  lidos da tabela global WTC a cada mensagem (DispPrefix/MyLanguage/
  IsPtMine/DisplayMode/OutgoingMode), nao dos locals da injecao.
- DLL (335+x64): MaybeRefreshLiveConfig confere o carimbo (mtime+tamanho)
  do WoWTranslateDirect.json a cada 2s no gettop (thread principal); se
  mudou, reler (RefreshDriverConfig) e atualizar WTC.prefix/myLanguage/
  serverLanguage/displayMode/outgoing no Lua vivo, com log
  "live config refresh: prefix=[PT] myLanguage=pt-BR".

Prova: publicar, fechar/abrir o jogo (DLL nova), meu idioma turco ->
portugues no console SEM /reload: em ate ~2s as mensagens traduzidas
passam a sair [PT]. Vale o caminho inverso tambem.
