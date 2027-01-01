# Correção do crash ao trocar o idioma do programa

Crash em 2027-01-01: `InvalidOperationException` — coleção modificada em
`RangeContentEnumerator.MoveNext`, dentro de `UiLocalizer.Walk`, ao trocar
Português/English e ao reabrir o programa com o idioma salvo.

Causa: `Walk` alterava `TextBlock.Text` (o que substitui a coleção
`Inlines`) enquanto `LogicalTreeHelper.GetChildren` ainda enumerava os
filhos do mesmo nó.

Correção em `Core/UiLocalizer.cs` (base `2d5b592`):

- A árvore lógica inteira é fotografada (snapshot) antes de qualquer
  alteração de texto: `Collect` copia os filhos de cada nó com `ToList()`.
- Só depois `Localize` muda textos, conteúdos, cabeçalhos e tooltips;
  colunas do `DataGrid` também são fotografadas antes.
- Guarda: `InvalidOperationException` num nó isolado é ignorada em vez de
  derrubar a janela.
