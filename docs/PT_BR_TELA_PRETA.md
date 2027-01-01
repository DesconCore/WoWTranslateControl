# Tela preta ao minimizar/restaurar

Base: `9f1dd0e` (branch `3.0`).

Sintoma: abrir o console, minimizar (ou ir para a bandeja) e restaurar/
maximizar deixava a janela inteira preta.

Correcao:
- `App.xaml.cs`: `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly`
  no inicio. E um console pequeno; renderizacao por software evita a
  superficie de hardware que nao redesenha em alguns drivers de video.
- `MainWindow.xaml.cs`: ao restaurar (StateChanged nao-minimizado,
  IsVisibleChanged e RestoreFromTray) forca repaint da arvore inteira em
  duas passadas (Render + ContextIdle): InvalidateMeasure/Arrange/Visual
  + UpdateLayout.

Teste do Alan: baixar o artefato novo, extrair por cima mantendo
`settings.json`, abrir, minimizar e restaurar varias vezes, maximizar e
voltar, restaurar pela bandeja. A janela nao pode ficar preta.
