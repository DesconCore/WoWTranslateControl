# Painel "Está funcionando?" + botões sem corte

Pedido do Alan (foto dos botões cortados "Reimplantar Dire…" / "Desinstalar Direc…"
e "não tem como eu saber se está funcionando").

## Botões da Direct DLL
- Antes: 3 colunas iguais na coluna esquerda de 408px — o texto não cabia e cortava.
- Agora: "Atualizar status" e "Reimplantar Direct DLL" lado a lado (2 colunas),
  "Desinstalar Direct DLL" inteiro embaixo, todos com texto que quebra linha
  (estilo `WrapBtn`) em vez de cortar.

## Cartão novo no topo da coluna esquerda: "Está funcionando?"
- Veredito grande: 🟢 Tudo funcionando / 🟢 Tudo ligado — fale algo no jogo /
  🟠 Falta: DLL não implantada, proxy parado, modelo parado (lista o que falta).
- Linhas com bolinha verde/vermelha (amarela = modelo iniciando):
  - **DLL no jogo** — implantada na pasta do jogo ✔ ou o estado atual detectado.
  - **Proxy (console)** — online na porta N ✔ ou parado (manda clicar "Iniciar tudo").
  - **Modelo / serviço** — nome do modelo online ✔, iniciando, erro ou parado.
  - **Última tradução** — hora, tipo (Modelo/Cache), canal, ms, trecho da mensagem
    e "há Xs/min" atualizando a cada segundo; ou "nenhuma ainda nesta sessão".
  - **Versão** — versão local do console.
- Botão **"Testar tradução agora"**: manda "Hello, how are you?" pro serviço e
  mostra a resposta + tempo no próprio cartão (mesmo teste do botão antigo
  "Testar serviço de tradução atual", que agora reaproveita o mesmo código).

## Como saber que está funcionando
1. Os três itens verdes (DLL, proxy, modelo) = tudo ligado.
2. Falar algo no jogo e ver "Última tradução" atualizar = o jogo está falando
   com o console de verdade.
3. "Testar tradução agora" responder = modelo vivo mesmo sem ninguém no chat.

Base: `MainWindow.xaml`/`MainWindow.xaml.cs` do direct-status (mais recentes
desses arquivos). Nenhum nome/handler existente removido; novos: cartão de
saúde + `BtnHealthTest_Click`. Sem compilar aqui — prova é o Actions.

Teste após publicar/compilar: baixar artefato, extrair por cima mantendo
`llama.cpp/` e configurações, abrir o console — cartão no topo, botões da
Direct DLL inteiros; clicar "Testar tradução agora"; falar no jogo e ver a
última tradução atualizar.
