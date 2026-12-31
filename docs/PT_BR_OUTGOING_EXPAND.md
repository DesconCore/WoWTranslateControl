# Saida: assumir portugues + vocabulario ampliado

Alan relatou palavras que nao traduziam ao falar (ex.: sobe, desce,
complicado). Causa: a saida so traduzia se a palavra estivesse na lista
de deteccao; palavra fora da lista passava direto em portugues.

## Mudancas
- Saida assume portugues por padrao: frase sem palavra portuguesa
  conhecida, mas tambem sem ingles claro, vai pro modelo pt->en.
  Ingles claro de raid/chat (LFM, roll, need tank, link de item
  sozinho, gg, thanks...) continua passando direto, sem [TR].
  Frase mista pt+en ("sobe no boss", "preciso de heal") traduz.
  Comando comecando com ponto continua passando direto (checagem
  movida pra antes da deteccao de idioma).
- Vocabulario de deteccao ampliado: +1428 variantes pt-BR
  (raid/loot/giria/formas verbais, com e sem acento) nos drivers
  335/x64 e espelhado no MessageFilter do console.
- Traducao direta de frases curtas: +285 entradas
  (sobe=go up, desce=go down, complicado=complicated,
  dificil=hard, falta healer, tem vaga, pode puxar, nao puxa...).
- Log WTC_OUTSKIP: teto de 8 -> 50 registros, motivo "english"
  quando passa direto por ser ingles claro.

## Teste
Baixar artefato, extrair por cima mantendo llama.cpp/ e configuracoes,
reimplantar a DLL. Falar: sobe / desce / complicado / sobe no boss /
preciso de heal (traduz); LFM ICC 25 need tank / roll [item] / gg
(passa direto, sem [TR]).
