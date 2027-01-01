# Tela preta em segundo plano (auditoria + terceira correcao)

Base: 1b7b180. Auditoria: sem AllowsTransparency/Opacity/WindowStyle
customizado; fundo vem do tema (BgBrush). MinimizeToTray e padrao true:
minimizar = Hide() pra bandeja. Timers de 250ms/1s seguiam mexendo na
UI escondida (linhas, ScrollIntoView, ScrollToEnd, relogio). O redesenho
anterior rodava em todo Activated (todo Alt-Tab), escondia/mostrava o
conteudo e apagava a janela via RedrawWindow ERASE -- apagar pinta de
preto e o WPF pode nao repintar; o conserto podia causar a tela preta.

Correcao:
- Removidos ciclo Hidden->Visible, RedrawWindow/SetWindowPos/DwmFlush.
  So InvalidateVisual em 0/150ms apos restaurar de verdade.
- Activated so redesenha se esteve escondida/minimizada.
- Timers nao mexem na UI escondida/minimizada; fila descarrega ao voltar.
- RestoreFromTray: sair de Minimized antes de Show().
- SourceInitialized forca SoftwareOnly na janela e fundo solido reserva.
- startup.log marcador repaint3 (sem ele, exe antigo rodando).

Teste: minimizar pra bandeja, restaurar, maximizar, Alt-Tab pro jogo e
voltar varias vezes; conferir repaint3 no startup.log.
