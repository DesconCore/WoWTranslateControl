# Tela preta ao minimizar/maximizar (segunda correcao)

Base: d434815 (renderizacao por software + InvalidateVisual nao bastaram
quando a janela fica em segundo plano minimizando/maximizando).

- Ao restaurar/ativar: ciclo Hidden->Visible do conteudo, invalidacao
  completa, SetWindowPos SWP_FRAMECHANGED, RedrawWindow
  INVALIDATE|ERASE|ALLCHILDREN|UPDATENOW e DwmFlush.
- Passadas em 0/120/350 ms apos a restauracao, com trava anti-reentrada.
- startup.log registra render mode e marcador repaint2 para confirmar
  que o exe novo esta rodando.

Teste: abrir, minimizar e maximizar varias vezes, deixar em segundo
plano atras do jogo e voltar; a janela nao pode ficar preta.
