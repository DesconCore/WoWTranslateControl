# Bloqueio de cliques rápidos minimizar/maximizar

Base: `b51c41c` (repaint4 + correção CS0117). Pedido do Alan:
"tem que ter algum tipo de bloqueio de click para nao bugar
novamente" — clicando várias vezes minimizar/maximizar, a janela
ainda voltava preta.

## Correção (bloqueio de 700ms por transição)

- Hook de `WM_SYSCOMMAND` na janela (`WindowCommandHook`, registrado
  no `SourceInitialized`): intercepta `SC_MINIMIZE`, `SC_MAXIMIZE`,
  `SC_RESTORE` e `SC_CLOSE` — ou seja, os botões da barra de título,
  o duplo clique no título, o menu da janela e o clique na taskbar
  pra restaurar.
- Aceita **uma** transição e bloqueia as próximas por **700ms**
  (animação do Windows + assentamento de 350ms da correção anterior).
  Clique bloqueado é ignorado por completo (`handled = true`, sem
  `DefWindowProc`), não enfileirado: vale o primeiro clique; depois
  de 700ms, clicar de novo funciona normal.
- Bandeja com a mesma trava: `RestoreFromTray` (duplo clique /
  "Mostrar janela principal") repetido em menos de 700ms é ignorado;
  `HideToTrayNow` estende o bloqueio pra um restore imediato não
  brigar com o esconder.
- "Sair" pela bandeja não passa pelo bloqueio (`Close()` direto, sem
  `WM_SYSCOMMAND`), então fechar o programa nunca fica travado.
- Serialização/assentamento de 350ms da correção anterior continua
  valendo por baixo do bloqueio.
- `startup.log` com marcador `repaint5` — sem ele, ainda é o exe
  antigo.

## Teste do Alan

Baixar o artefato (ou `git pull` na branch `3.0` e compilar),
conferir `repaint5` no `startup.log` e clicar várias vezes bem
rápido minimizar/maximizar/restaurar e pela bandeja: só o primeiro
clique de cada 700ms vale, e a janela não pode voltar preta.
