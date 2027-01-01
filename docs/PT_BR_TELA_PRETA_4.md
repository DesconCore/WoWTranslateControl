# Tela preta ao clicar várias vezes minimizar/restaurar

Base: `c0817dc` (repaint3). Sintoma restante: clicar várias vezes
minimizar/maximizar/restaurar ainda deixava a janela preta.

## Causa

- `StateChanged` (Minimized) chamava `Hide()` síncrono, no meio da
  animação de minimizar; um restore rápido brigava com esse `Hide()`.
- Cada restore criava timers de repaint (0/150ms) e uma trava
  `_repainting` de 400ms que **descartava** o restore seguinte. O
  último clique — o que importa — podia ser justamente o descartado.

## Correção (serialização do estado)

- Todo evento de estado (StateChanged, IsVisibleChanged, Activated,
  Deactivated, RestoreFromTray) incrementa uma geração e reinicia **um
  único** timer de assentamento de 350ms.
- Só após 350ms sem novo clique decide pelo estado final:
  - visível e não minimizada, tendo estado escondida/minimizada:
    redesenha uma vez (invalida visual + UpdateLayout, segunda passada
    em +150ms só se nenhum clique novo chegou);
  - ainda minimizada com esconder pendente: só então esconde pra
    bandeja.
- Minimizar não esconde mais na hora: marca pendente e o assentamento
  esconde se continuar minimizada. Restore rápido cancela o pendente —
  o último estado sempre vence, nada é descartado.
- X (Closing) continua escondendo pra bandeja na hora.
- `startup.log` com marcador `repaint4` — sem ele, ainda é o exe antigo.

## Teste do Alan

Baixar o artefato, extrair por cima mantendo `settings.json`, conferir
`repaint4` no `startup.log` e clicar várias vezes minimizar/restaurar/
maximizar e pela bandeja, rápido: ao parar de clicar, a janela tem que
voltar normal (pode levar ~meio segundo após o último clique).

## Correcao CS0117
DispatcherTimer nao tem propriedade Priority; prioridade vai no construtor: new DispatcherTimer(DispatcherPriority.Background, Dispatcher).
