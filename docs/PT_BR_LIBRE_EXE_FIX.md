# LibreTranslate: exe nao encontrado apos instalar

Base f16ebea. O pip do runtime Python 3.12 do Python Manager instala
no site do usuario, entao o libretranslate.exe cai em
%APPDATA%\Python\Python312\Scripts, nao na pasta Scripts do runtime
que o bat conferia. Resultado: "Instalou, mas nao achei
libretranslate.exe" mesmo com a instalacao OK.

Correcao no install-libretranslate.bat: procura o exe na pasta
Scripts do sysconfig, em sys.prefix\Scripts, no Scripts do user
site (site.getuserbase), em %APPDATA%\Python\Python312\Scripts, em
%LocalAppData%\Python\bin e no PATH (where). Se nao houver exe em
lugar nenhum mas o modulo estiver instalado, roda direto
libretranslate.main:main, que e o que o console script chama.
