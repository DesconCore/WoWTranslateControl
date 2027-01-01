@echo off
setlocal EnableExtensions
title LibreTranslate local - WoWTranslateControl
cd /d "%~dp0"

echo ============================================================
echo  LibreTranslate local (gratis, sem limite, roda no seu PC)
echo  Local LibreTranslate (free, unlimited, runs on your PC)
echo ============================================================
echo.
echo Este arquivo instala o LibreTranslate se faltar e abre o
echo servidor em http://localhost:5000 para o WoWTranslateControl.
echo Deixe esta janela aberta enquanto joga. Ctrl+C para parar.
echo.

rem ---------- Find Python: py launcher first, then python ----------
set "TRIED_PYMSI="
:find_python
set "PYEXE="
for /f "usebackq delims=" %%I in (`py -3 -c "import sys;print(sys.executable)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python
for /f "usebackq delims=" %%I in (`python -c "import sys;print(sys.executable)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python
for /f "usebackq delims=" %%I in (`python3 -c "import sys;print(sys.executable)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python

if defined TRIED_PYMSI goto :python_still_missing
set "TRIED_PYMSI=1"
echo Python nao encontrado. Baixando o Python Manager oficial...
echo https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi
echo.
set "PYMSI=%TEMP%\python-manager-26.5.msi"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Invoke-WebRequest -Uri 'https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi' -OutFile '%PYMSI%'"
if errorlevel 1 goto :python_download_failed
if not exist "%PYMSI%" goto :python_download_failed
echo Instalando o Python Manager (pode pedir permissao de administrador)...
start /wait msiexec /i "%PYMSI%"
rem PATH of this window is stale after install: add known locations,
rem then running python makes the manager fetch the latest runtime.
set "PATH=%ProgramFiles%\Python;%LocalAppData%\Python\bin;%PATH%"
python -c "import sys" >nul 2>&1
goto :find_python

:python_download_failed
echo.
echo [ERRO] Nao consegui baixar o Python Manager.
echo Baixe e instale manualmente:
echo https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi
echo Depois rode este arquivo de novo.
echo.
start "" "https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi"
pause
exit /b 1

:python_still_missing
echo.
echo [ERRO] Python ainda nao encontrado depois do Python Manager.
echo Feche esta janela, abra o arquivo de novo; se continuar,
echo instale em https://www.python.org/downloads/ marcando
echo "Add python.exe to PATH".
echo.
pause
exit /b 1

:have_python
echo Python: %PYEXE%
"%PYEXE%" -c "import sys; raise SystemExit(0 if sys.version_info >= (3,8) else 1)"
if errorlevel 1 (
    echo [ERRO] O LibreTranslate precisa de Python 3.8 ou mais novo.
    echo Atualize em https://www.python.org/downloads/ e tente de novo.
    pause
    exit /b 1
)

rem ---------- Scripts folder of this Python (where pip puts .exe) ----------
set "SCRIPTS="
for /f "usebackq delims=" %%I in (`"%PYEXE%" -c "import sysconfig;print(sysconfig.get_path('scripts'))"`) do set "SCRIPTS=%%I"
set "LTEXE=%SCRIPTS%\libretranslate.exe"

if exist "%LTEXE%" goto :run_server

echo.
echo LibreTranslate nao instalado ainda. Instalando com pip...
echo (pode demorar alguns minutos na primeira vez)
echo.
"%PYEXE%" -m pip --version >nul 2>&1
if errorlevel 1 "%PYEXE%" -m ensurepip --upgrade
"%PYEXE%" -m pip install libretranslate
if errorlevel 1 (
    echo.
    echo [ERRO] A instalacao falhou. Veja a mensagem acima,
    echo confira a internet e rode este arquivo de novo.
    pause
    exit /b 1
)

if not exist "%LTEXE%" (
    echo.
    echo [ERRO] Instalou, mas nao achei %LTEXE%
    echo Feche e abra este arquivo de novo; se continuar,
    echo rode manualmente:  "%PYEXE%" -m pip install libretranslate
    pause
    exit /b 1
)

:run_server
echo.
echo Abrindo o servidor em http://localhost:5000 ...
echo Na primeira vez ele baixa os modelos de idioma (demora um pouco).
echo Depois, no WoWTranslateControl: Gerenciar servicos ^>
echo LibreTranslate ^> Testar LibreTranslate.
echo.
rem Only the languages WoWTranslateControl supports, so the first
rem download stays smaller. Extra arguments are passed through.
"%LTEXE%" --host 127.0.0.1 --port 5000 --load-only en,pt,es,de,fr,it,ko,ru,zh,zt,tr %*

echo.
echo Servidor fechado. Se ele fechou sozinho, veja o erro acima
echo (a porta 5000 pode ja estar em uso por outro LibreTranslate).
pause
endlocal
