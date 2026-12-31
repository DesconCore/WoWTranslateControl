# Feliz natal tambem (Q1)

Frase real do Alan em 2026-12-31 20:24: `feliz natal tambem` caiu em
Q1 "saída reprovada na qualidade" e saiu sem traduzir.

Causa: `feliz natal` já estava na tradução direta, mas
`feliz natal tambem` não. A frase foi para o modelo, que devolveu texto
ainda em português; a checagem de qualidade reprovou nas duas tentativas
e o original foi enviado.

Correção:

- Tradução direta de festas e variantes: feliz natal / ano novo /
  páscoa / aniversário / boas festas, com `tambem`, `tbm`, `pra voce`,
  `galera`, `a todos`. `feliz natal tambem` → `merry christmas too`,
  sem modelo, sem cache e sem passar pela qualidade.
- Composição genérica: qualquer frase conhecida terminando em
  ` tambem`/` tbm` vira `<tradução> too`, sem cadastrar cada combinação.
- Qualidade: palavras inglesas de saudação (merry, christmas, happy,
  new, year, too...) contam como inglês, então uma saída correta do
  modelo não é reprovada por engano.
- A linha Q1 da tabela agora mostra o motivo da reprovação
  (`saída reprovada na qualidade: <motivo>`), antes só o log completo
  dizia o porquê.

Base: head `37dcbae` (arquivos iguais aos de `02a54cb`; a correção do
DeepL não tocou nestes três arquivos). Sem compilar aqui; prova é o
Actions após aprovação.

Teste: baixar o artefato, extrair por cima mantendo `llama.cpp/` e
configurações, falar `feliz natal tambem` no jogo e conferir que sai
`merry christmas too`.
