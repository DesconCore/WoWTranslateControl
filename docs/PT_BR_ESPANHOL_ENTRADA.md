# Espanhol de entrada detectado e traduzido para o meu idioma

Pedido do Alan (2027-01-01): no World do servidor inglês, às vezes
aparece espanhol — o sistema detecta e traduz para português para ele.

## O que mudou (base `ce1774f`, branch `3.0`)

Mesmo caminho do turco de entrada, agora para espanhol:

- `Core/MessageFilter.cs`: novo `LooksSpanish` — detecta pelo
  `ñ`/`¿`/`¡` (não existem em pt/en), palavra espanhola inconfundível
  sozinha (`hola`, `gracias`, `necesito`, `buscamos`, `alguien`...) ou
  2+ palavras espanholas com pelo menos 1 inconfundível
  (`hola, necesito ayuda...`, `donde esta el grupo`,
  `el grupo necesita un tanque`, `buenas noches a todos`).
  Palavra compartilhada com português (`grupo`, `ayuda`, `vamos`,
  `estamos`, `para`, `casa`...) sozinha nunca dispara, para não
  roubar mensagem em português (`preciso de ajuda para o grupo`,
  `estamos no grupo, vamos`, `este grupo é grande` continuam pt-BR).
  Veto novo no `LooksPortuguese`: espanhol detectado não é mais
  barrado como "já em português".
- `Core/ProxyServer.cs`: entrada em espanhol traduz
  `es-ES -> meu idioma` (pt-BR do Alan; vale para qualquer meu
  idioma, inclusive no modo EN<->TR, onde espanhol vai para o meu
  idioma em vez de forçar EN->TR), com log
  `Mensagem de entrada em espanhol; traduzindo es-ES -> pt-BR`.
  Com meu idioma em espanhol (es-ES/es-MX), não mexe.
- Driver Lua 335 + x64 (`patches/*/src/driver_lua.h`): `LooksSpanish`
  espelhado na DLL — mensagem em espanhol não é mais pulada como
  "já no meu idioma" quando meu idioma é pt-BR, e o prefixo da
  tradução segue meu idioma (`[PT]`), também no modo EN<->TR.

## Teste

Publicar em `DesconCore/WoWTranslateControl` branch `3.0`, compilar
pelo Actions (tag vazia, sem Release), baixar o artefato, extrair por
cima mantendo `settings.json`, fechar/abrir o jogo para a DLL nova
carregar. No World, espanhol de outro jogador tem que aparecer
traduzido com `[PT]`, e o log do console mostra
`Mensagem de entrada em espanhol; traduzindo es-ES -> pt-BR`.
Inglês e português de entrada continuam como antes.
