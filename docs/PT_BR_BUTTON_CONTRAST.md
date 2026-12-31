# Contraste dos botões da Direct DLL

Foto do Alan: "Atualizar status" e "Reimplantar Direct DLL" brancos com texto
branco (ilegíveis); "Desinstalar Direct DLL" vermelho legível.

## Causa

Os dois botões usam o estilo explícito `WrapBtn` (texto que quebra linha).
Estilo explícito sem `BasedOn` substitui o estilo implícito escuro de botão do
tema: o botão volta ao padrão claro do Windows, mas o texto continua claro
herdado da janela — branco no branco. O botão de desinstalar escapou porque o
estilo dele já era `BasedOn="{StaticResource DangerBtn}"`.

## Correção (`MainWindow.xaml`, base status-panel)

- `WrapBtn` agora é `BasedOn="{StaticResource {x:Type Button}}"` (herda o tema
  escuro) com cores explícitas de garantia: fundo `PanelAltBrush`, texto
  `TextBrush`, borda `BorderBrush`.
- O `TextBlock` do template amarra `Foreground` ao botão ancestral, nos dois
  templates (`WrapBtn` e desinstalar).

## Varredura

Todos os botões do `MainWindow.xaml` conferidos: sem estilo (tema implícito
escuro), `PrimaryBtn`/`DangerBtn` (cores próprias, legíveis nas fotos) e os
três da Direct DLL corrigidos acima. Nenhum outro estilo explícito de botão
sem `BasedOn` restou.

## Teste

Baixar artefato, extrair por cima mantendo `llama.cpp/` e configurações, abrir
o console: os três botões da Direct DLL legíveis, texto inteiro.
