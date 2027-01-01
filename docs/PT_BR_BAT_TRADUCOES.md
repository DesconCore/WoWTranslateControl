# Traduções do instalador LibreTranslate

Base: `c13d66e` (branch `3.0`).

O `install-libretranslate.bat` agora fala os 13 idiomas suportados pelo
WoWTranslateControl: enUS, enGB, deDE, esES, esMX, frFR, itIT, koKR,
ptBR, ruRU, zhCN, zhTW e trTR (21 mensagens em cada um).

Como o idioma é escolhido, nesta ordem:

1. Argumento: `install-libretranslate.bat ptBR` (ou `--lang ptBR`).
   `install-libretranslate.bat menu` mostra a lista numerada 1-13.
2. Variável de ambiente `WTC_LANG` (ex.: `set WTC_LANG=trTR`).
3. Idioma de exibição do Windows (CurrentUICulture via PowerShell),
   com queda pelo prefixo do idioma e, por fim, inglês (EUA).

Argumentos extras continuam sendo repassados ao servidor LibreTranslate.
O arquivo usa `chcp 65001` (UTF-8) para coreano, russo e chinês
aparecerem certos no CMD. A lógica de Python 3.12, Python Manager e
busca do `libretranslate.exe` não mudou.

Prova: publicar em `DesconCore/WoWTranslateControl` branch `3.0`,
compilar pelo Actions e rodar o `.bat` do pacote — sem argumento ele
segue o idioma do Windows; com `menu` dá para escolher; com o código
do idioma ele abre direto nele.
