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
echo Usa Python 3.12 (compativel ate 3.13). Python 3.14/3.15
echo ainda quebra pacotes do LibreTranslate, como o numpy.
echo.

rem ---------- Find a compatible Python: 3.12 first, then <=3.13 ----------
set "TRIED_PYINSTALL="
set "TRIED_PYMSI="
:find_python
set "PYEXE="
for %%V in (3.12 3.13 3.11 3.10 3.9 3.8) do (
    if not defined PYEXE (
        for /f "usebackq delims=" %%I in (`py -%%V -c "import sys;print(sys.executable)" 2^>nul`) do set "PYEXE=%%I"
    )
)
if defined PYEXE goto :have_python

rem No compatible Python yet: ask the Python Manager for 3.12
rem specifically, before touching plain "python" (which would
rem fetch the newest runtime, 3.15, and break numpy).
if defined TRIED_PYINSTALL goto :plain_python
where py >nul 2>&1
if not errorlevel 1 goto :py_install_312
where pymanager >nul 2>&1
if not errorlevel 1 goto :py_install_312
goto :plain_python

:py_install_312
set "TRIED_PYINSTALL=1"
echo Python 3.12 nao encontrado. Pedindo ao Python Manager...
echo py install 3.12
py install 3.12
if errorlevel 1 pymanager install 3.12
goto :find_python

:plain_python
rem Plain python/python3 only if its version is compatible (3.8-3.13).
rem Skipped after installing the Manager, so its "python" alias
rem never downloads the newest runtime by accident.
if defined TRIED_PYMSI goto :try_pymsi
for /f "usebackq delims=" %%I in (`python -c "import sys; print(sys.executable) if (3,8) ^<= sys.version_info[:2] ^<= (3,13) else sys.exit(1)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python
for /f "usebackq delims=" %%I in (`python3 -c "import sys; print(sys.executable) if (3,8) ^<= sys.version_info[:2] ^<= (3,13) else sys.exit(1)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python
goto :try_pymsi

:try_pymsi
if defined TRIED_PYMSI goto :python_still_missing
set "TRIED_PYMSI=1"
echo Python Manager nao respondeu. Baixando o oficial...
echo https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi
echo.
set "PYMSI=%TEMP%\python-manager-26.5.msi"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Invoke-WebRequest -Uri 'https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi' -OutFile '%PYMSI%'"
if errorlevel 1 goto :python_download_failed
if not exist "%PYMSI%" goto :python_download_failed
echo Instalando o Python Manager (pode pedir permissao de administrador)...
start /wait msiexec /i "%PYMSI%"
rem PATH of this window is stale after install: add known locations.
rem Do NOT run plain "python" here: that would fetch the newest
rem runtime (3.15), which breaks numpy. Ask for 3.12 instead.
set "PATH=%ProgramFiles%\Python;%LocalAppData%\Python\bin;%PATH%"
set "TRIED_PYINSTALL="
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
echo [ERRO] Nao consegui um Python compativel (3.12, ate 3.13).
echo Python 3.14/3.15 quebra pacotes do LibreTranslate (numpy).
echo Instale o Python Manager e rode:  py install 3.12
echo Depois rode este arquivo de novo.
echo.
pause
exit /b 1

:have_python
echo Python: %PYEXE%
"%PYEXE%" -c "import sys; raise SystemExit(0 if (3,8) <= sys.version_info[:2] <= (3,13) else 1)"
if errorlevel 1 (
    echo [ERRO] Precisa de Python 3.12 ^(compativel de 3.8 ate 3.13^).
    echo Rode:  py install 3.12   e tente de novo.
    pause
    exit /b 1
)

rem ---------- Find libretranslate.exe wherever pip put it ----------
rem Python Manager runtimes often install packages into the user
rem site, so the .exe lands in %APPDATA%\Python\Python312\Scripts
rem instead of the runtime's own Scripts folder. Search both, the
rem Manager bin folder and PATH; if no .exe exists at all, run the
rem installed module directly (libretranslate.main:main is exactly
rem what the console script calls).
call :find_lt_exe
if defined LTEXE goto :run_server
"%PYEXE%" -c "import libretranslate.main" >nul 2>&1
if not errorlevel 1 goto :run_module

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

call :find_lt_exe
if defined LTEXE goto :run_server
"%PYEXE%" -c "import libretranslate.main" >nul 2>&1
if not errorlevel 1 goto :run_module
echo.
echo [ERRO] Instalou, mas nao achei o libretranslate.exe nem o modulo.
echo Rode manualmente:  "%PYEXE%" -m pip install libretranslate
pause
exit /b 1

:find_lt_exe
set "LTEXE="
for /f "usebackq delims=" %%I in (`"%PYEXE%" -c "import sysconfig;print(sysconfig.get_path('scripts'))" 2^>nul`) do if not defined LTEXE if exist "%%I\libretranslate.exe" set "LTEXE=%%I\libretranslate.exe"
for /f "usebackq delims=" %%I in (`"%PYEXE%" -c "import sys;print(sys.prefix)" 2^>nul`) do if not defined LTEXE if exist "%%I\Scripts\libretranslate.exe" set "LTEXE=%%I\Scripts\libretranslate.exe"
for /f "usebackq delims=" %%I in (`"%PYEXE%" -c "import site,sys;print(site.getuserbase()+'\\Python'+str(sys.version_info[0])+str(sys.version_info[1])+'\\Scripts')" 2^>nul`) do if not defined LTEXE if exist "%%I\libretranslate.exe" set "LTEXE=%%I\libretranslate.exe"
if not defined LTEXE if exist "%APPDATA%\Python\Python312\Scripts\libretranslate.exe" set "LTEXE=%APPDATA%\Python\Python312\Scripts\libretranslate.exe"
if not defined LTEXE if exist "%LocalAppData%\Python\bin\libretranslate.exe" set "LTEXE=%LocalAppData%\Python\bin\libretranslate.exe"
if not defined LTEXE for /f "delims=" %%I in ('where libretranslate 2^>nul') do if not defined LTEXE set "LTEXE=%%I"
goto :eof

:run_module
echo.
echo Abrindo o servidor em http://localhost:5000 ...
echo Na primeira vez ele baixa os modelos de idioma (demora um pouco).
echo Depois, no WoWTranslateControl: Gerenciar servicos ^>
echo LibreTranslate ^> Testar LibreTranslate.
echo.
"%PYEXE%" -c "from libretranslate.main import main; main()" --host 127.0.0.1 --port 5000 --load-only en,pt,es,de,fr,it,ko,ru,zh,zt,tr %*
goto :server_closed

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

:server_closed
echo.
echo Servidor fechado. Se ele fechou sozinho, veja o erro acima
echo (a porta 5000 pode ja estar em uso por outro LibreTranslate).
pause
endlocal
