# Palavras curtas pt-BR no envio (oi, bora, valeu...)

## Problema
Palavras curtas sozinhas ("oi", "bora") nao traduziam no envio.

## Causa
Elas estavam na lista geral PT_WORDS dos drivers, mas nao na lista
PT_STRONG de palavra unica forte. A deteccao de saida e a qualidade
da traducao dependem dessa lista forte para mensagens de uma palavra.

## Correcao
- Drivers 335 e x64: PT_STRONG expandida com saudacoes/girias curtas
  (oi, ola, eai, opa, salve, bora, valeu/vlw, obrigado/obg, sim, nao,
  espera, vem, vamos, ajuda, socorro, cura, puxa, mata, convida, chama,
  tchau, desculpa, calma, beleza/blz, galera, pronto, cuidado, entendi,
  combinado, fechou, tmj, pfv...) e variantes com letra repetida
  (oii, boraa, valeuu, simm, naoo). PT_WORDS ganhou as que faltavam,
  pois palavra forte precisa estar nas duas listas.
- Console (Core/MessageFilter.cs): espelho nas listas PtWords e
  StrongPtWords, para R8/qualidade concordarem com o driver.
- Ambiguas com ingles ficam fora (a, no, do, me, as, ai).

## Teste
Baixar o artefato, extrair por cima mantendo llama.cpp/ e
configuracoes, reimplantar a DLL, /reload. Falar "oi", "bora",
"valeu", "obrigado", "espera", "vem", "ajuda", "cura" no /s, /p e /w:
deve sair em ingles com [TR]. Ingles curto ("hi", "lets go", "thanks")
continua saindo como esta, sem traduzir de volta.
