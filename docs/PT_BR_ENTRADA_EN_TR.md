# Entrada bidirecional ingles <-> turco

Problema: com "meu idioma" = Turco, entrada em ingles virava turco
(certo), mas entrada em turco entrava tr-TR -> tr-TR e nao traduzia
para ingles. Com "meu idioma" = Ingles era o contrario.

Correcao (base 5026ac7):
- Console (`Core/ProxyServer.cs`): com meu idioma em turco OU ingles,
  a entrada e detectada: turco -> en-US, ingles -> tr-TR (log registra
  a troca). Portugues de entrada vai para o meu idioma. Com outro meu
  idioma (ex. pt-BR) nada muda: turco -> meu idioma, servidor -> meu
  idioma, como antes.
- `MessageFilter.LooksEnglish`: 2+ palavras inglesas comuns, sem ser
  turco.
- DLL (335+x64): prefixo exibido segue o destino detectado no modo
  EN<->TR: entrada em turco mostra [EN], entrada em ingles mostra
  [TR]. Fora desse modo, prefixo do meu idioma, como antes.

Teste: meu idioma Turco (ou Ingles), servidor English (US), fechar e
abrir o jogo pra DLL nova carregar (/reload nao basta pra DLL).
Mensagem em turco aparece traduzida em ingles com [EN]; mensagem em
ingles aparece em turco com [TR]. Log do console mostra
"Mensagem de entrada em turco; traduzindo tr-TR -> en-US".
