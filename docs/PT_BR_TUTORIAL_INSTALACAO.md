# Tutorial de instalação (pt-BR + seção em inglês no README)

Pedido do Alan (2027-01-01): "faca tutorial como instalar o translate".

## O que mudou (base `2ee8f7a`, branch `3.0`)

- `docs/TUTORIAL.md` reescrito como tutorial completo passo a passo em
  pt-BR: baixar a Release, extrair (fora da pasta do jogo), fechar o
  WoW, abrir o `.exe` (SmartScreen), escolher idiomas, serviço
  (MyMemory padrão + e-mail de contato, DeepL com chave própria,
  LibreTranslate opcional), pasta do jogo/DLL com backup, testar no
  jogo (`[PT]`/`[EN]`, `/reload`), LibreTranslate pelo
  `install-libretranslate.bat` (janela aberta = ligado), atualizar
  mantendo `settings.json`, problemas comuns e remoção. Inclui o aviso
  de injeção/banimento em servidor de terceiros. O tutorial antigo não
  citava idiomas, LibreTranslate nem o `.bat`.
- `README.md`: seção **Installation tutorial (step by step)** na parte
  English (US) e **Tutorial de instalação (passo a passo)** na parte
  Português (Brasil), ambas com link para a Release mais recente e
  para `docs/TUTORIAL.md`. As outras 11 seções de idioma não mudaram.

## Como testar

Publicar em `DesconCore/WoWTranslateControl` branch `3.0` e abrir o
README no GitHub: a seção em inglês aparece aberta por padrão, a em
pt-BR ao clicar na bandeira do Brasil; o link do tutorial abre
`docs/TUTORIAL.md` renderizado. Não precisa compilar (só documentação),
mas compilar pelo Actions com tag vazia não quebra nada.
