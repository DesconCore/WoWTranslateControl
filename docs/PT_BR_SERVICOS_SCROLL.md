# Gerenciar serviços: botões de baixo cortados

Na foto do Alan (2027-01-01) a parte de baixo da janela "Gerenciar
serviços de tradução" sumia: o botão "Salvar e fechar" ficava fora da
tela. A janela tinha altura mínima de 560 e o conteúdo (lista +
formulário) não rolava, então em tela baixa ou com a escala do Windows
maior o rodapé era empurrado para fora.

Correção (base 20f58dd, só `ProviderWindow.xaml` + `.xaml.cs`):

- Lista de serviços e formulário agora rolam juntos num `ScrollViewer`
  (barra vertical automática, sem barra horizontal).
- Rodapé fixo fora da rolagem, sempre visível, com os dois botões:
  "Salvar alterações" (saiu de dentro do formulário) e
  "Salvar e fechar" em destaque.
- Tamanho mínimo menor e responsivo: 520x440 (antes 560x560).
- Ao abrir, a janela nunca passa da área útil da tela
  (`SystemParameters.WorkArea`); se não couber, ela encolhe e o
  conteúdo rola em vez de esconder os botões.

Nenhum nome de controle ou handler mudou.
