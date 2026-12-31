# DeepL HTTP 400/403 e reserva local

- A linha das 20:16 dizia "DeepL recusou o pedido": esse texto é o ramo
  HTTP 400 (parâmetro inválido), não 403 (chave). O motivo que o DeepL
  devolve no corpo agora aparece no log.
- HTTP 400: repete o pedido simples, sem tag_handling=xml (o XML pode
  recusar texto de chat). Placeholders vão como texto.
- HTTP 401/403: tenta o outro host uma vez (api-free x api) porque chave
  Developer/Free nova pode morar no host diferente do sufixo :fx; se
  continuar recusando, o log orienta gerar outra chave.
- Chave colada com espaços/aspas é limpa antes de usar. A chave nunca
  vai pro log.
- Se o DeepL falhar e o llama local traduzir, a mensagem sai traduzida
  sem linha ERR; o log registra "Reserva local traduziu". Para a reserva
  existir, o llama-server precisa estar ligado.
