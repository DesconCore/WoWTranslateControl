# LibreTranslate: instalador no pacote + botão de download

Base: `4947d10` (branch `3.0`). Sem publicar ainda.

## O que entrou

- `install-libretranslate.bat` na raiz do repositório: dois cliques e ele
  1. acha o Python (`py -3`, depois `python`, depois `python3`) e confere
     se é 3.8+; sem Python, explica, abre python.org e para;
  2. descobre a pasta `Scripts` desse Python (é lá que o pip põe o
     `libretranslate.exe` — foi o caminho que faltava no PATH do Alan);
  3. se o `libretranslate.exe` não existir, instala com
     `python -m pip install libretranslate` (com `ensurepip` se o pip
     faltar);
  4. abre o servidor em `http://localhost:5000` só com os idiomas que o
     programa suporta (`en,pt,es,de,fr,it,ko,ru,zh,zt,tr`), pra primeira
     baixa de modelos ser menor. Argumentos extras são repassados (`%*`).
  - Mensagens em pt-BR sem acento (codepage do CMD), janela fica aberta,
    Ctrl+C para. Docker não é usado (não roda no Windows do Alan).
- `Directory.Build.props` novo: copia o `.bat` pra saída do build e pra
  pasta publish (`CopyToPublishDirectory=Always`), porque o pacote do
  Actions zipa só a pasta `publish` — sem isso o `.bat` ficaria só no
  repositório e não iria no zip baixado.
- Junto, o staging anterior do botão de download
  (`wowtranslatecontrol-libre-download`): botão **Baixar / instalar o
  LibreTranslate…** / **Download / install LibreTranslate…** no painel
  do LibreTranslate em Gerenciar serviços, abrindo a página oficial de
  instalação. Os dois pedidos vão num pacote só.

## Como o Alan usa

1. Baixar o pacote novo, extrair por cima mantendo `settings.json`.
2. Dois cliques em `install-libretranslate.bat` (na mesma pasta do exe).
   Só precisa de Python instalado; o resto o bat faz.
3. Deixar a janela do servidor aberta; na primeira vez ele baixa os
   modelos de idioma.
4. No programa: Gerenciar serviços > LibreTranslate > Testar.

## Prova

Actions após publicar em `DesconCore/WoWTranslateControl` branch `3.0`:
conferir no zip do artefato que `install-libretranslate.bat` está ao
lado do exe; depois o Alan roda o bat e testa o LibreTranslate no
programa. Sem compilar aqui (sem .NET/Windows neste ambiente); o bat
não foi executado aqui — sintaxe conferida à mão, CRLF aplicado.
