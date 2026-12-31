# Banner uma vez só

Causa: o driver imprimia o banner de propósito duas vezes — 1s após entrar no mundo e de novo aos 12s como reserva, mesmo quando a primeira já tinha aparecido.

Correção: banner no máximo uma vez por sessão/reload (`WTC_BANNER_SHOWN` + contador). A reserva de 12s só imprime se a primeira não saiu.

Teste: baixar artefato, extrair por cima mantendo llama.cpp/configurações, reimplantar a DLL, entrar no jogo e esperar 15s — uma linha só. `/reload` mostra uma vez de novo, sem duplicar.
