# Link de item na saida (/raid, /rw) — a outra pessoa ve o link

Alan: "ele nao link o item para pessoa ver" — mensagem de saida traduzida
chegava pros outros sem o link clicavel do item.

## Inspecao do caminho de saida
1. Driver Lua intercepta SendChatMessage, guarda o original em outPending e
   pede traducao PT2EN. O original contem o link completo
   `|cffa335ee|Hitem:...|h[Nome]|h|r`.
2. Proxy protege o link como placeholder, modelo traduz, Restore recoloca
   (correcao b902665: placeholder engolido/deformado recuperado, cache kv5).
3. Driver recebe a traducao e envia `[TR] .. tr` via origSend. Era aqui que
   nao havia nenhuma conferencia final: se algo removesse o link entre o
   proxy e o envio, ninguem recolocava e ninguem registrava o texto final.

## Correcao (defesa final no driver, 335 + x64)
- `EnsureOutgoingLinks(orig, tr)`: extrai todos os links do original
  (com cor `|c...|H...|h...|h|r` e sem cor), confere um a um se estao na
  traducao final e recoloca os que faltarem no INICIO (longe do corte de
  255 caracteres do chat). Placeholder cru vazado e removido antes.
- Log `WTC_OUTLINK id=... relinked=N final=...` no diag da DLL com o texto
  exato enviado.
- Proxy registra no console `Saida final (PT2EN): ...` com o link restaurado.

Com isso o link so nao aparece pros outros se o servidor recusar o link
original em si (o mesmo link que o cliente enviaria sem traducao).

## Teste
Baixar artefato, extrair por cima mantendo llama.cpp/ e configuracoes,
reimplantar a DLL, mandar `/raid pega o [item] rapido` e `/rw` idem:
outra pessoa ve o link clicavel; console mostra "Saida final" com |Hitem.
