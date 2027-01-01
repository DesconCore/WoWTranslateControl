# LibreTranslate: Python Manager no bat

Sem Python no PC, o `install-libretranslate.bat` agora baixa o
Python Manager oficial
(https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi)
para `%TEMP%`, instala com `msiexec` (pode pedir administrador),
atualiza o PATH da janela com os locais conhecidos e procura o
Python de novo — rodar `python` faz o manager baixar o runtime
mais novo. Se o download falhar, abre o link do MSI no navegador.
