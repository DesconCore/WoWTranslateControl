# Dois erros do log (20:07 ERR e 20:09 Q1)

## ERR "falha do serviço" (mensagem de entrada, 5,19s)
Só o DeepL tinha fallback pro llama local; serviço personalizado
(compatível com OpenAI) falhando virava erro direto, e o motivo não
aparecia na linha do log. Agora: qualquer provedor externo que falhar
tenta de novo uma vez (falha passageira) e depois cai pro llama local;
serviço sem endereço/modelo falha na hora com explicação; a linha ERR
mostra o motivo curto e o log completo traz provedor + causa + fallback.
Se o llama-server estiver desligado, o fallback não responde: ligue ele
ou deixe o DeepL/local como serviço ativo.

## Q1 "saída reprovada na qualidade" ("que uso para traduzir...")
O motivo da reprovação e o texto reprovado não iam pro log. Agora vão,
e o programa tenta traduzir mais uma vez antes de enviar o original.
A checagem aceita inglês dominante com palavra ambígua (via/show/top/
legal/sim/para). A frase do Alan entrou na tradução direta.
