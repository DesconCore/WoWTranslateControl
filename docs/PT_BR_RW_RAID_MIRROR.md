# /rw roll [item]: aparecer no /raid, sem atraso e sem sumir

Alan: `/rw roll [Ulduar Bracers of the Tiger]` tem que aparecer no chat da
raide (/raid), padrao do jogo pro pessoal visualizar o item e dar roll.
As vezes demora, as vezes nao aparece.

## Causas encontradas
1. /rw so mostra o aviso no centro da tela; ali o link nao e clicavel nem
   fica no historico. Sem copia no /raid, ninguem inspeciona o item.
2. "roll [item]" nao e portugues: saia direto so como /rw, sem copia.
3. Atraso: aviso de raide tinha a mesma prioridade da raide comum e, na
   entrada, a linha do chat era suprimida esperando a traducao (timeout
   de 60s). Atras do flood do World parecia que nao ia aparecer.
4. Sumico: o filtro de supressao casava qualquer mensagem pendente do
   mesmo remetente (podia suprimir o /rw por outra mensagem), o limite
   de backlog (24) descartava, e traducao vazia mostrava linha em branco.

## Correcao
Saida (drivers 335 + x64):
- /rw COM link de item ganha copia identica no /raid, onde o link e
  clicavel e fica no historico: vale no caminho direto ("roll [item]"),
  no traduzido ("[TR] ..." nos dois), no fallback e no timeout (original
  vai pro /raid). Sem link nao espelha: aviso comum nao duplica/spamma.
- Saida /rw traduzida usa tag PT2EN_RW: prioridade maxima no console.

Entrada:
- Tag propria RAID_WARNING: prioridade -1 no console (fura toda a fila,
  sem debounce; so espera a traducao ja em andamento no modelo). Segue a
  chave do canal Raide (C6) no filtro.
- Espelho imediato: /rw com link cuja linha foi suprimida aparece na hora
  no chat da raide com o original e link clicavel; a traducao chega
  depois como segunda linha [Aviso de Raide] [PT], com link garantido.
- Nunca some: isento do limite de backlog; supressao so casa remetente +
  texto exatos; timeout de 8s (nao 60s) mostra o original com link;
  erro/vazio mostra o original; espelho ja mostrado nao duplica no erro.
- Dedupe: /rw e a copia /raid da mesma mensagem contam como uma so pra
  quem tambem usa o tradutor (uma linha traduzida, sem duplicar).

## Teste
Baixar artefato, extrair por cima mantendo llama.cpp/ e configuracoes,
reimplantar a DLL. Mandar `/rw roll [item]`: aviso no centro + linha no
/raid com link clicavel na hora, pra voce e pros outros. Receber /rw de
loot: link no chat da raide imediato, traducao logo depois. Repetir o
mesmo /rw: aparece de novo. Log: WTC_RW_MIRROR no diag.
