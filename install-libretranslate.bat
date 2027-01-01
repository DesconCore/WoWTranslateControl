@echo off
chcp 65001 >nul
setlocal EnableExtensions EnableDelayedExpansion
title LibreTranslate local - WoWTranslateControl
cd /d "%~dp0"

rem ---------- Language: argument, WTC_LANG, Windows locale, menu ----------
rem Usage: install-libretranslate.bat [enUS|enGB|deDE|esES|esMX|frFR|itIT|koKR|ptBR|ruRU|zhCN|zhTW|trTR|menu] [extra server args]
rem Without a language it follows the Windows display language.
set "WTC_UI_LANG="
set "LTARGS="
:parse_args
if "%~1"=="" goto :args_done
if /i "%~1"=="--lang" (
    set "WTC_UI_LANG=%~2"
    shift
    shift
    goto :parse_args
)
call :is_lang "%~1"
if defined IS_LANG (
    set "WTC_UI_LANG=%~1"
    shift
    goto :parse_args
)
set "LTARGS=!LTARGS! %1"
shift
goto :parse_args
:args_done
if not defined WTC_UI_LANG if defined WTC_LANG set "WTC_UI_LANG=%WTC_LANG%"
rem Identify program beside this file: settings.json UiLanguage, then MyLanguage.
if not defined WTC_UI_LANG if exist "%~dp0settings.json" for /f "usebackq delims=" %%I in (`powershell -NoProfile -Command "try{$s=Get-Content -Raw '%~dp0settings.json'|ConvertFrom-Json; if($s.UiLanguage){$s.UiLanguage}elseif($s.MyLanguage){$s.MyLanguage}}catch{}" 2^>nul`) do set "WTC_UI_LANG=%%I"
if /i "%WTC_UI_LANG%"=="menu" goto :lang_menu
if defined WTC_UI_LANG goto :lang_chosen
for /f "usebackq delims=" %%I in (`powershell -NoProfile -Command "[Globalization.CultureInfo]::CurrentUICulture.Name" 2^>nul`) do set "WTC_UI_LANG=%%I"
:lang_chosen
call :normalize_lang
goto :lang_ready
:lang_menu
echo  1 enUS English (US)      2 enGB English (UK)   3 deDE Deutsch
echo  4 esES Espanol (Espana)  5 esMX Espanol (Mexico) 6 frFR Francais
echo  7 itIT Italiano          8 koKR Korean          9 ptBR Portugues (Brasil)
echo 10 ruRU Russian          11 zhCN Chinese Simplified
echo 12 zhTW Chinese Traditional 13 trTR Turkce
set /p "WTC_PICK=Language [1-13]: "
for %%P in ("1=enUS" "2=enGB" "3=deDE" "4=esES" "5=esMX" "6=frFR" "7=itIT" "8=koKR" "9=ptBR" "10=ruRU" "11=zhCN" "12=zhTW" "13=trTR") do for /f "tokens=1,2 delims==" %%A in (%%P) do if "%WTC_PICK%"=="%%A" set "WTC_UI_LANG=%%B"
call :normalize_lang
:lang_ready
call :lang_%WTC_UI_LANG%

echo ============================================================
echo  !MSG_TAGLINE!
echo ============================================================
echo.
echo !MSG_INTRO!
echo !MSG_KEEPOPEN!
echo.
echo !MSG_PYNOTE!
echo.
rem ---------- Find a compatible Python: 3.12 first, then <=3.13 ----------
set "TRIED_PYINSTALL="
set "TRIED_PYMSI="
set "PY_ATTEMPT=0"
set "PF86=%ProgramFiles(x86)%"
:find_python
set /a PY_ATTEMPT+=1
call :refresh_path
set "PYEXE="
rem Direct runtimes first: no PATH needed at all.
for %%P in ("%LocalAppData%\Python\pythoncore-3.12-64\python.exe" "%LocalAppData%\Python\pythoncore-3.13-64\python.exe" "%LocalAppData%\Programs\Python\Python312\python.exe" "%LocalAppData%\Programs\Python\Python313\python.exe" "%ProgramFiles%\Python312\python.exe" "%ProgramFiles%\Python313\python.exe" "%PF86%\Python312\python.exe") do if not defined PYEXE if exist %%P set "PYEXE=%%~P"
if not defined PYEXE for /d %%D in ("%LocalAppData%\Python\pythoncore-3.12*" "%LocalAppData%\Python\pythoncore-3.13*") do if not defined PYEXE if exist "%%~D\python.exe" set "PYEXE=%%~D\python.exe"
if defined PYEXE goto :have_python
rem Manager / launcher, by full path wherever it lives.
call :find_manager
if defined PYMANAGER (
    for %%V in (3.12 3.13 3.11 3.10 3.9 3.8) do (
        if not defined PYEXE (
            for /f "usebackq delims=" %%I in (`"%PYMANAGER%" -%%V -c "import sys;print(sys.executable)" 2^>nul`) do set "PYEXE=%%I"
        )
    )
)
if defined PYEXE goto :have_python
for %%V in (3.12 3.13 3.11 3.10 3.9 3.8) do (
    if not defined PYEXE (
        for /f "usebackq delims=" %%I in (`py -%%V -c "import sys;print(sys.executable)" 2^>nul`) do set "PYEXE=%%I"
    )
)
if defined PYEXE goto :have_python
rem No compatible Python yet: ask the Manager for 3.12 specifically,
rem before plain "python" (which fetches newest, 3.15, breaks numpy).
if defined PYMANAGER if not defined TRIED_PYINSTALL goto :py_install_312
if not defined TRIED_PYMSI goto :plain_python
if %PY_ATTEMPT% LSS 6 (
    timeout /t 3 /nobreak >nul
    goto :find_python
)
goto :python_still_missing

:refresh_path
rem Re-read PATH from registry: MSI updated it, this window did not.
for /f "usebackq delims=" %%I in (`powershell -NoProfile -Command "[Environment]::GetEnvironmentVariable('Path','Machine')+';'+[Environment]::GetEnvironmentVariable('Path','User')" 2^>nul`) do set "PATH=%%I;%ProgramFiles%\PyManager;%ProgramFiles%\Python;%LocalAppData%\Microsoft\WindowsApps;%LocalAppData%\Python\bin;%PATH%"
goto :eof

:find_manager
set "PYMANAGER="
for %%P in ("%ProgramFiles%\PyManager\pymanager.exe" "%ProgramFiles%\PyManager\py.exe" "%PF86%\PyManager\pymanager.exe" "%PF86%\PyManager\py.exe" "%LocalAppData%\Microsoft\WindowsApps\pymanager.exe" "%LocalAppData%\Microsoft\WindowsApps\py.exe" "%LocalAppData%\Python\bin\pymanager.exe" "%LocalAppData%\Python\bin\py.exe" "%ProgramFiles%\Python\pymanager.exe" "%ProgramFiles%\Python\py.exe" "%ProgramFiles%\Python\bin\py.exe" "%LocalAppData%\Programs\Python\Launcher\py.exe" "%SystemRoot%\py.exe") do if not defined PYMANAGER if exist %%P set "PYMANAGER=%%~P"
if not defined PYMANAGER for /d %%D in ("%LocalAppData%\Microsoft\WindowsApps\PythonSoftwareFoundation.PythonManager_*") do if not defined PYMANAGER if exist "%%~D\pymanager.exe" set "PYMANAGER=%%~D\pymanager.exe"
if not defined PYMANAGER for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\pymanager.exe" /ve 2^>nul ^| findstr /i "REG_"') do if not defined PYMANAGER if exist "%%B" set "PYMANAGER=%%B"
if not defined PYMANAGER for /f "tokens=2,*" %%A in ('reg query "HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\pymanager.exe" /ve 2^>nul ^| findstr /i "REG_"') do if not defined PYMANAGER if exist "%%B" set "PYMANAGER=%%B"
if not defined PYMANAGER for /f "delims=" %%I in ('where pymanager 2^>nul') do if not defined PYMANAGER set "PYMANAGER=%%I"
if not defined PYMANAGER for /f "delims=" %%I in ('where py 2^>nul') do if not defined PYMANAGER set "PYMANAGER=%%I"
goto :eof

:py_install_312
set "TRIED_PYINSTALL=1"
echo !MSG_ASK312!
echo "%PYMANAGER%" install 3.12
"%PYMANAGER%" install --yes 3.12
if errorlevel 1 "%PYMANAGER%" install 3.12
goto :find_python

:plain_python
if defined TRIED_PYMSI goto :try_pymsi
for /f "usebackq delims=" %%I in (`python -c "import sys; print(sys.executable) if (3,8) ^<= sys.version_info[:2] ^<= (3,13) else sys.exit(1)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python
for /f "usebackq delims=" %%I in (`python3 -c "import sys; print(sys.executable) if (3,8) ^<= sys.version_info[:2] ^<= (3,13) else sys.exit(1)" 2^>nul`) do set "PYEXE=%%I"
if defined PYEXE goto :have_python
goto :try_pymsi

:try_pymsi
if defined TRIED_PYMSI goto :find_python
set "TRIED_PYMSI=1"
echo !MSG_DLMANAGER!
echo https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi
echo.
set "PYMSI=%TEMP%\python-manager-26.5.msi"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Invoke-WebRequest -Uri 'https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi' -OutFile '%PYMSI%'"
if errorlevel 1 goto :python_download_failed
if not exist "%PYMSI%" goto :python_download_failed
echo !MSG_INSTALLMANAGER!
start /wait msiexec /i "%PYMSI%" /passive /norestart
if errorlevel 1 powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process msiexec -ArgumentList '/i','%PYMSI%','/passive','/norestart' -Verb RunAs -Wait"
set "TRIED_PYINSTALL="
set "PY_ATTEMPT=0"
set "PF86=%ProgramFiles(x86)%"
goto :find_python

:python_download_failed
echo.
echo !MSG_ERRDL!
echo https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi
echo !MSG_ERRDL2!
echo.
start "" "https://www.python.org/ftp/python/pymanager/python-manager-26.5.msi"
pause
exit /b 1

:python_still_missing
echo.
echo !MSG_ERRPY!
echo !MSG_ERRPY2!
echo.
pause
exit /b 1

:have_python
echo Python: %PYEXE%
"%PYEXE%" -c "import sys; raise SystemExit(0 if (3,8) <= sys.version_info[:2] <= (3,13) else 1)"
if errorlevel 1 (
    echo !MSG_ERRVER!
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
echo !MSG_INSTALLING!
echo !MSG_WAIT!
echo.
"%PYEXE%" -m pip --version >nul 2>&1
if errorlevel 1 "%PYEXE%" -m ensurepip --upgrade
"%PYEXE%" -m pip install libretranslate
if errorlevel 1 (
    echo.
    echo !MSG_ERRINSTALL!
    pause
    exit /b 1
)

call :find_lt_exe
if defined LTEXE goto :run_server
"%PYEXE%" -c "import libretranslate.main" >nul 2>&1
if not errorlevel 1 goto :run_module
echo.
echo !MSG_ERREXE! "%PYEXE%" -m pip install libretranslate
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
echo !MSG_OPENING!
echo !MSG_MODELS!
echo !MSG_AFTER!
echo.
"%PYEXE%" -c "from libretranslate.main import main; main()" --host 127.0.0.1 --port 5000 --load-only en,pt,es,de,fr,it,ko,ru,zh,zt,tr !LTARGS!
goto :server_closed

:run_server
echo.
echo !MSG_OPENING!
echo !MSG_MODELS!
echo !MSG_AFTER!
echo.
rem Only the languages WoWTranslateControl supports, so the first
rem download stays smaller. Extra arguments are passed through.
"%LTEXE%" --host 127.0.0.1 --port 5000 --load-only en,pt,es,de,fr,it,ko,ru,zh,zt,tr !LTARGS!

:server_closed
echo.
echo !MSG_CLOSED!
echo !MSG_CLOSED2!
pause
endlocal
exit /b 0

rem ---------- Language helpers ----------
:is_lang
set "IS_LANG="
for %%L in (enUS enGB deDE esES esMX frFR itIT koKR ptBR ruRU zhCN zhTW trTR menu) do if /i "%~1"=="%%L" set "IS_LANG=1"
goto :eof

:normalize_lang
set "WTC_UI_LANG=%WTC_UI_LANG:-=%"
set "WTC_UI_LANG=%WTC_UI_LANG:_=%"
for %%L in (enUS enGB deDE esES esMX frFR itIT koKR ptBR ruRU zhCN zhTW trTR) do if /i "%WTC_UI_LANG%"=="%%L" set "WTC_UI_LANG=%%L"
call :is_lang "%WTC_UI_LANG%"
if defined IS_LANG if /i not "%WTC_UI_LANG%"=="menu" goto :eof
rem Fall back by language prefix, then English (US).
set "WTC_PREFIX=%WTC_UI_LANG:~0,2%"
if /i "%WTC_PREFIX%"=="en" set "WTC_UI_LANG=enUS"
if /i "%WTC_PREFIX%"=="de" set "WTC_UI_LANG=deDE"
if /i "%WTC_PREFIX%"=="es" set "WTC_UI_LANG=esES"
if /i "%WTC_PREFIX%"=="fr" set "WTC_UI_LANG=frFR"
if /i "%WTC_PREFIX%"=="it" set "WTC_UI_LANG=itIT"
if /i "%WTC_PREFIX%"=="ko" set "WTC_UI_LANG=koKR"
if /i "%WTC_PREFIX%"=="pt" set "WTC_UI_LANG=ptBR"
if /i "%WTC_PREFIX%"=="ru" set "WTC_UI_LANG=ruRU"
if /i "%WTC_PREFIX%"=="zh" set "WTC_UI_LANG=zhCN"
if /i "%WTC_PREFIX%"=="tr" set "WTC_UI_LANG=trTR"
call :is_lang "%WTC_UI_LANG%"
if not defined IS_LANG set "WTC_UI_LANG=enUS"
if /i "%WTC_UI_LANG%"=="menu" set "WTC_UI_LANG=enUS"
goto :eof

:lang_enUS
set "MSG_TAGLINE=Local LibreTranslate (free, unlimited, runs on your PC)"
set "MSG_INTRO=This file installs LibreTranslate if needed and opens the server at http://localhost:5000 for WoWTranslateControl."
set "MSG_KEEPOPEN=Leave this window open while you play. Ctrl+C to stop."
set "MSG_PYNOTE=Uses Python 3.12 (compatible up to 3.13). Python 3.14/3.15 still breaks LibreTranslate packages such as numpy."
set "MSG_ASK312=Python 3.12 not found. Asking the Python Manager..."
set "MSG_DLMANAGER=Python Manager did not answer. Downloading the official one..."
set "MSG_INSTALLMANAGER=Installing the Python Manager (may ask for administrator permission)..."
set "MSG_ERRDL=[ERROR] Could not download the Python Manager. Download and install it manually:"
set "MSG_ERRDL2=Then run this file again."
set "MSG_ERRPY=[ERROR] Could not get a compatible Python (3.12, up to 3.13). Python 3.14/3.15 breaks LibreTranslate packages (numpy)."
set "MSG_ERRPY2=Install the Python Manager and run: py install 3.12 - then run this file again."
set "MSG_ERRVER=[ERROR] Python 3.12 is required (compatible from 3.8 to 3.13). Run: py install 3.12 and try again."
set "MSG_INSTALLING=LibreTranslate is not installed yet. Installing with pip..."
set "MSG_WAIT=(may take a few minutes the first time)"
set "MSG_ERRINSTALL=[ERROR] Installation failed. See the message above, check your internet and run this file again."
set "MSG_ERREXE=[ERROR] Installed, but I could not find libretranslate.exe or the module. Run manually:"
set "MSG_OPENING=Opening the server at http://localhost:5000 ..."
set "MSG_MODELS=The first time it downloads the language models (takes a while)."
set "MSG_AFTER=Then, in WoWTranslateControl: Manage services > LibreTranslate > Test LibreTranslate."
set "MSG_CLOSED=Server closed. If it closed by itself, see the error above"
set "MSG_CLOSED2=(port 5000 may already be used by another LibreTranslate)."
goto :eof

:lang_enGB
set "MSG_TAGLINE=Local LibreTranslate (free, unlimited, runs on your PC)"
set "MSG_INTRO=This file installs LibreTranslate if needed and opens the server at http://localhost:5000 for WoWTranslateControl."
set "MSG_KEEPOPEN=Leave this window open whilst you play. Ctrl+C to stop."
set "MSG_PYNOTE=Uses Python 3.12 (compatible up to 3.13). Python 3.14/3.15 still breaks LibreTranslate packages such as numpy."
set "MSG_ASK312=Python 3.12 not found. Asking the Python Manager..."
set "MSG_DLMANAGER=Python Manager did not answer. Downloading the official one..."
set "MSG_INSTALLMANAGER=Installing the Python Manager (may ask for administrator permission)..."
set "MSG_ERRDL=[ERROR] Could not download the Python Manager. Download and install it manually:"
set "MSG_ERRDL2=Then run this file again."
set "MSG_ERRPY=[ERROR] Could not get a compatible Python (3.12, up to 3.13). Python 3.14/3.15 breaks LibreTranslate packages (numpy)."
set "MSG_ERRPY2=Install the Python Manager and run: py install 3.12 - then run this file again."
set "MSG_ERRVER=[ERROR] Python 3.12 is required (compatible from 3.8 to 3.13). Run: py install 3.12 and try again."
set "MSG_INSTALLING=LibreTranslate is not installed yet. Installing with pip..."
set "MSG_WAIT=(may take a few minutes the first time)"
set "MSG_ERRINSTALL=[ERROR] Installation failed. See the message above, check your internet and run this file again."
set "MSG_ERREXE=[ERROR] Installed, but I could not find libretranslate.exe or the module. Run manually:"
set "MSG_OPENING=Opening the server at http://localhost:5000 ..."
set "MSG_MODELS=The first time it downloads the language models (takes a while)."
set "MSG_AFTER=Then, in WoWTranslateControl: Manage services > LibreTranslate > Test LibreTranslate."
set "MSG_CLOSED=Server closed. If it closed by itself, see the error above"
set "MSG_CLOSED2=(port 5000 may already be used by another LibreTranslate)."
goto :eof

:lang_deDE
set "MSG_TAGLINE=Lokales LibreTranslate (kostenlos, unbegrenzt, laeuft auf Ihrem PC)"
set "MSG_INTRO=Diese Datei installiert LibreTranslate falls noetig und oeffnet den Server unter http://localhost:5000 fuer WoWTranslateControl."
set "MSG_KEEPOPEN=Lassen Sie dieses Fenster waehrend des Spielens offen. Strg+C zum Stoppen."
set "MSG_PYNOTE=Verwendet Python 3.12 (kompatibel bis 3.13). Python 3.14/3.15 zerstoert noch LibreTranslate-Pakete wie numpy."
set "MSG_ASK312=Python 3.12 nicht gefunden. Python Manager wird gefragt..."
set "MSG_DLMANAGER=Python Manager antwortet nicht. Offizieller wird heruntergeladen..."
set "MSG_INSTALLMANAGER=Python Manager wird installiert (fragt evtl. nach Administratorrechten)..."
set "MSG_ERRDL=[FEHLER] Python Manager konnte nicht heruntergeladen werden. Bitte manuell herunterladen und installieren:"
set "MSG_ERRDL2=Dann diese Datei erneut ausfuehren."
set "MSG_ERRPY=[FEHLER] Kein kompatibles Python erhalten (3.12, bis 3.13). Python 3.14/3.15 zerstoert LibreTranslate-Pakete (numpy)."
set "MSG_ERRPY2=Python Manager installieren und ausfuehren: py install 3.12 - dann diese Datei erneut ausfuehren."
set "MSG_ERRVER=[FEHLER] Python 3.12 erforderlich (kompatibel von 3.8 bis 3.13). Ausfuehren: py install 3.12 und erneut versuchen."
set "MSG_INSTALLING=LibreTranslate ist noch nicht installiert. Installation mit pip..."
set "MSG_WAIT=(kann beim ersten Mal einige Minuten dauern)"
set "MSG_ERRINSTALL=[FEHLER] Installation fehlgeschlagen. Siehe Meldung oben, Internet pruefen und Datei erneut ausfuehren."
set "MSG_ERREXE=[FEHLER] Installiert, aber libretranslate.exe oder Modul nicht gefunden. Manuell ausfuehren:"
set "MSG_OPENING=Server wird geoeffnet unter http://localhost:5000 ..."
set "MSG_MODELS=Beim ersten Mal werden die Sprachmodelle heruntergeladen (dauert etwas)."
set "MSG_AFTER=Dann in WoWTranslateControl: Dienste verwalten > LibreTranslate > LibreTranslate testen."
set "MSG_CLOSED=Server geschlossen. Falls er sich selbst geschlossen hat, Fehler oben ansehen"
set "MSG_CLOSED2=(Port 5000 wird evtl. schon von einem anderen LibreTranslate benutzt)."
goto :eof

:lang_esES
set "MSG_TAGLINE=LibreTranslate local (gratis, ilimitado, funciona en tu ordenador)"
set "MSG_INTRO=Este archivo instala LibreTranslate si hace falta y abre el servidor en http://localhost:5000 para WoWTranslateControl."
set "MSG_KEEPOPEN=Deja esta ventana abierta mientras juegas. Ctrl+C para parar."
set "MSG_PYNOTE=Usa Python 3.12 (compatible hasta 3.13). Python 3.14/3.15 todavia rompe paquetes de LibreTranslate como numpy."
set "MSG_ASK312=Python 3.12 no encontrado. Pidiendo al Python Manager..."
set "MSG_DLMANAGER=El Python Manager no respondio. Descargando el oficial..."
set "MSG_INSTALLMANAGER=Instalando el Python Manager (puede pedir permiso de administrador)..."
set "MSG_ERRDL=[ERROR] No pude descargar el Python Manager. Descargalo e instalalo manualmente:"
set "MSG_ERRDL2=Despues ejecuta este archivo otra vez."
set "MSG_ERRPY=[ERROR] No pude obtener un Python compatible (3.12, hasta 3.13). Python 3.14/3.15 rompe paquetes de LibreTranslate (numpy)."
set "MSG_ERRPY2=Instala el Python Manager y ejecuta: py install 3.12 - despues ejecuta este archivo otra vez."
set "MSG_ERRVER=[ERROR] Se necesita Python 3.12 (compatible de 3.8 a 3.13). Ejecuta: py install 3.12 e intentalo otra vez."
set "MSG_INSTALLING=LibreTranslate aun no esta instalado. Instalando con pip..."
set "MSG_WAIT=(puede tardar unos minutos la primera vez)"
set "MSG_ERRINSTALL=[ERROR] La instalacion fallo. Mira el mensaje de arriba, comprueba tu internet y ejecuta este archivo otra vez."
set "MSG_ERREXE=[ERROR] Instalado, pero no encontre libretranslate.exe ni el modulo. Ejecuta manualmente:"
set "MSG_OPENING=Abriendo el servidor en http://localhost:5000 ..."
set "MSG_MODELS=La primera vez descarga los modelos de idioma (tarda un poco)."
set "MSG_AFTER=Despues, en WoWTranslateControl: Gestionar servicios > LibreTranslate > Probar LibreTranslate."
set "MSG_CLOSED=Servidor cerrado. Si se cerro solo, mira el error de arriba"
set "MSG_CLOSED2=(el puerto 5000 puede estar ya en uso por otro LibreTranslate)."
goto :eof

:lang_esMX
set "MSG_TAGLINE=LibreTranslate local (gratis, ilimitado, funciona en tu computadora)"
set "MSG_INTRO=Este archivo instala LibreTranslate si hace falta y abre el servidor en http://localhost:5000 para WoWTranslateControl."
set "MSG_KEEPOPEN=Deja esta ventana abierta mientras juegas. Ctrl+C para parar."
set "MSG_PYNOTE=Usa Python 3.12 (compatible hasta 3.13). Python 3.14/3.15 todavia rompe paquetes de LibreTranslate como numpy."
set "MSG_ASK312=Python 3.12 no encontrado. Pidiendo al Python Manager..."
set "MSG_DLMANAGER=El Python Manager no respondio. Descargando el oficial..."
set "MSG_INSTALLMANAGER=Instalando el Python Manager (puede pedir permiso de administrador)..."
set "MSG_ERRDL=[ERROR] No pude descargar el Python Manager. Descargalo e instalalo manualmente:"
set "MSG_ERRDL2=Despues ejecuta este archivo otra vez."
set "MSG_ERRPY=[ERROR] No pude obtener un Python compatible (3.12, hasta 3.13). Python 3.14/3.15 rompe paquetes de LibreTranslate (numpy)."
set "MSG_ERRPY2=Instala el Python Manager y ejecuta: py install 3.12 - despues ejecuta este archivo otra vez."
set "MSG_ERRVER=[ERROR] Se necesita Python 3.12 (compatible de 3.8 a 3.13). Ejecuta: py install 3.12 e intentalo otra vez."
set "MSG_INSTALLING=LibreTranslate aun no esta instalado. Instalando con pip..."
set "MSG_WAIT=(puede tardar unos minutos la primera vez)"
set "MSG_ERRINSTALL=[ERROR] La instalacion fallo. Mira el mensaje de arriba, revisa tu internet y ejecuta este archivo otra vez."
set "MSG_ERREXE=[ERROR] Instalado, pero no encontre libretranslate.exe ni el modulo. Ejecuta manualmente:"
set "MSG_OPENING=Abriendo el servidor en http://localhost:5000 ..."
set "MSG_MODELS=La primera vez descarga los modelos de idioma (tarda un poco)."
set "MSG_AFTER=Despues, en WoWTranslateControl: Administrar servicios > LibreTranslate > Probar LibreTranslate."
set "MSG_CLOSED=Servidor cerrado. Si se cerro solo, mira el error de arriba"
set "MSG_CLOSED2=(el puerto 5000 puede estar ya en uso por otro LibreTranslate)."
goto :eof

:lang_frFR
set "MSG_TAGLINE=LibreTranslate local (gratuit, illimite, fonctionne sur votre PC)"
set "MSG_INTRO=Ce fichier installe LibreTranslate si besoin et ouvre le serveur sur http://localhost:5000 pour WoWTranslateControl."
set "MSG_KEEPOPEN=Laissez cette fenetre ouverte pendant que vous jouez. Ctrl+C pour arreter."
set "MSG_PYNOTE=Utilise Python 3.12 (compatible jusqu'a 3.13). Python 3.14/3.15 casse encore des paquets LibreTranslate comme numpy."
set "MSG_ASK312=Python 3.12 introuvable. Demande au Python Manager..."
set "MSG_DLMANAGER=Le Python Manager ne repond pas. Telechargement de l'officiel..."
set "MSG_INSTALLMANAGER=Installation du Python Manager (peut demander les droits administrateur)..."
set "MSG_ERRDL=[ERREUR] Impossible de telecharger le Python Manager. Telechargez-le et installez-le manuellement :"
set "MSG_ERRDL2=Puis relancez ce fichier."
set "MSG_ERRPY=[ERREUR] Impossible d'obtenir un Python compatible (3.12, jusqu'a 3.13). Python 3.14/3.15 casse des paquets LibreTranslate (numpy)."
set "MSG_ERRPY2=Installez le Python Manager et lancez : py install 3.12 - puis relancez ce fichier."
set "MSG_ERRVER=[ERREUR] Python 3.12 requis (compatible de 3.8 a 3.13). Lancez : py install 3.12 et reessayez."
set "MSG_INSTALLING=LibreTranslate n'est pas encore installe. Installation avec pip..."
set "MSG_WAIT=(peut prendre quelques minutes la premiere fois)"
set "MSG_ERRINSTALL=[ERREUR] Installation echouee. Voir le message ci-dessus, verifiez internet et relancez ce fichier."
set "MSG_ERREXE=[ERREUR] Installe, mais libretranslate.exe ou le module introuvable. Lancez manuellement :"
set "MSG_OPENING=Ouverture du serveur sur http://localhost:5000 ..."
set "MSG_MODELS=La premiere fois, il telecharge les modeles de langue (prend un moment)."
set "MSG_AFTER=Ensuite, dans WoWTranslateControl : Gerer les services > LibreTranslate > Tester LibreTranslate."
set "MSG_CLOSED=Serveur ferme. S'il s'est ferme tout seul, voir l'erreur ci-dessus"
set "MSG_CLOSED2=(le port 5000 est peut-etre deja utilise par un autre LibreTranslate)."
goto :eof

:lang_itIT
set "MSG_TAGLINE=LibreTranslate locale (gratuito, illimitato, gira sul tuo PC)"
set "MSG_INTRO=Questo file installa LibreTranslate se serve e apre il server su http://localhost:5000 per WoWTranslateControl."
set "MSG_KEEPOPEN=Lascia questa finestra aperta mentre giochi. Ctrl+C per fermare."
set "MSG_PYNOTE=Usa Python 3.12 (compatibile fino a 3.13). Python 3.14/3.15 rompe ancora pacchetti LibreTranslate come numpy."
set "MSG_ASK312=Python 3.12 non trovato. Chiedo al Python Manager..."
set "MSG_DLMANAGER=Il Python Manager non risponde. Scarico quello ufficiale..."
set "MSG_INSTALLMANAGER=Installazione del Python Manager (puo chiedere permessi di amministratore)..."
set "MSG_ERRDL=[ERRORE] Impossibile scaricare il Python Manager. Scaricalo e installalo manualmente:"
set "MSG_ERRDL2=Poi esegui di nuovo questo file."
set "MSG_ERRPY=[ERRORE] Impossibile ottenere un Python compatibile (3.12, fino a 3.13). Python 3.14/3.15 rompe pacchetti LibreTranslate (numpy)."
set "MSG_ERRPY2=Installa il Python Manager ed esegui: py install 3.12 - poi esegui di nuovo questo file."
set "MSG_ERRVER=[ERRORE] Serve Python 3.12 (compatibile da 3.8 a 3.13). Esegui: py install 3.12 e riprova."
set "MSG_INSTALLING=LibreTranslate non e ancora installato. Installazione con pip..."
set "MSG_WAIT=(la prima volta puo richiedere alcuni minuti)"
set "MSG_ERRINSTALL=[ERRORE] Installazione fallita. Vedi il messaggio sopra, controlla internet ed esegui di nuovo questo file."
set "MSG_ERREXE=[ERRORE] Installato, ma non trovo libretranslate.exe ne il modulo. Esegui manualmente:"
set "MSG_OPENING=Apertura del server su http://localhost:5000 ..."
set "MSG_MODELS=La prima volta scarica i modelli di lingua (richiede un po')."
set "MSG_AFTER=Poi, in WoWTranslateControl: Gestisci servizi > LibreTranslate > Testa LibreTranslate."
set "MSG_CLOSED=Server chiuso. Se si e chiuso da solo, vedi l'errore sopra"
set "MSG_CLOSED2=(la porta 5000 potrebbe essere gia usata da un altro LibreTranslate)."
goto :eof

:lang_koKR
set "MSG_TAGLINE=로컬 LibreTranslate (무료, 무제한, 내 PC에서 실행)"
set "MSG_INTRO=이 파일은 필요하면 LibreTranslate를 설치하고 WoWTranslateControl용 서버를 http://localhost:5000 에서 엽니다."
set "MSG_KEEPOPEN=게임하는 동안 이 창을 열어 두세요. 중지하려면 Ctrl+C."
set "MSG_PYNOTE=Python 3.12를 사용합니다 (3.13까지 호환). Python 3.14/3.15는 numpy 같은 LibreTranslate 패키지를 아직 깨뜨립니다."
set "MSG_ASK312=Python 3.12를 찾을 수 없습니다. Python Manager에 요청 중..."
set "MSG_DLMANAGER=Python Manager가 응답하지 않습니다. 공식 버전을 다운로드 중..."
set "MSG_INSTALLMANAGER=Python Manager 설치 중 (관리자 권한을 요청할 수 있습니다)..."
set "MSG_ERRDL=[오류] Python Manager를 다운로드할 수 없습니다. 수동으로 다운로드하여 설치하세요:"
set "MSG_ERRDL2=그런 다음 이 파일을 다시 실행하세요."
set "MSG_ERRPY=[오류] 호환되는 Python을 얻을 수 없습니다 (3.12, 3.13까지). Python 3.14/3.15는 LibreTranslate 패키지(numpy)를 깨뜨립니다."
set "MSG_ERRPY2=Python Manager를 설치하고 실행하세요: py install 3.12 - 그런 다음 이 파일을 다시 실행하세요."
set "MSG_ERRVER=[오류] Python 3.12가 필요합니다 (3.8부터 3.13까지 호환). 실행: py install 3.12 후 다시 시도하세요."
set "MSG_INSTALLING=LibreTranslate가 아직 설치되지 않았습니다. pip으로 설치 중..."
set "MSG_WAIT=(처음에는 몇 분 걸릴 수 있습니다)"
set "MSG_ERRINSTALL=[오류] 설치에 실패했습니다. 위 메시지를 확인하고 인터넷을 점검한 뒤 이 파일을 다시 실행하세요."
set "MSG_ERREXE=[오류] 설치했지만 libretranslate.exe나 모듈을 찾을 수 없습니다. 수동으로 실행하세요:"
set "MSG_OPENING=서버를 여는 중: http://localhost:5000 ..."
set "MSG_MODELS=처음에는 언어 모델을 다운로드합니다 (시간이 걸립니다)."
set "MSG_AFTER=그런 다음 WoWTranslateControl에서: 서비스 관리 > LibreTranslate > LibreTranslate 테스트."
set "MSG_CLOSED=서버가 닫혔습니다. 스스로 닫혔다면 위 오류를 확인하세요"
set "MSG_CLOSED2=(포트 5000을 다른 LibreTranslate가 이미 사용 중일 수 있습니다)."
goto :eof

:lang_ptBR
set "MSG_TAGLINE=LibreTranslate local (gratis, sem limite, roda no seu PC)"
set "MSG_INTRO=Este arquivo instala o LibreTranslate se faltar e abre o servidor em http://localhost:5000 para o WoWTranslateControl."
set "MSG_KEEPOPEN=Deixe esta janela aberta enquanto joga. Ctrl+C para parar."
set "MSG_PYNOTE=Usa Python 3.12 (compativel ate 3.13). Python 3.14/3.15 ainda quebra pacotes do LibreTranslate, como o numpy."
set "MSG_ASK312=Python 3.12 nao encontrado. Pedindo ao Python Manager..."
set "MSG_DLMANAGER=Python Manager nao respondeu. Baixando o oficial..."
set "MSG_INSTALLMANAGER=Instalando o Python Manager (pode pedir permissao de administrador)..."
set "MSG_ERRDL=[ERRO] Nao consegui baixar o Python Manager. Baixe e instale manualmente:"
set "MSG_ERRDL2=Depois rode este arquivo de novo."
set "MSG_ERRPY=[ERRO] Nao consegui um Python compativel (3.12, ate 3.13). Python 3.14/3.15 quebra pacotes do LibreTranslate (numpy)."
set "MSG_ERRPY2=Instale o Python Manager e rode: py install 3.12 - depois rode este arquivo de novo."
set "MSG_ERRVER=[ERRO] Precisa de Python 3.12 (compativel de 3.8 ate 3.13). Rode: py install 3.12 e tente de novo."
set "MSG_INSTALLING=LibreTranslate nao instalado ainda. Instalando com pip..."
set "MSG_WAIT=(pode demorar alguns minutos na primeira vez)"
set "MSG_ERRINSTALL=[ERRO] A instalacao falhou. Veja a mensagem acima, confira a internet e rode este arquivo de novo."
set "MSG_ERREXE=[ERRO] Instalou, mas nao achei o libretranslate.exe nem o modulo. Rode manualmente:"
set "MSG_OPENING=Abrindo o servidor em http://localhost:5000 ..."
set "MSG_MODELS=Na primeira vez ele baixa os modelos de idioma (demora um pouco)."
set "MSG_AFTER=Depois, no WoWTranslateControl: Gerenciar servicos > LibreTranslate > Testar LibreTranslate."
set "MSG_CLOSED=Servidor fechado. Se ele fechou sozinho, veja o erro acima"
set "MSG_CLOSED2=(a porta 5000 pode ja estar em uso por outro LibreTranslate)."
goto :eof

:lang_ruRU
set "MSG_TAGLINE=Локальный LibreTranslate (бесплатно, без лимита, работает на вашем ПК)"
set "MSG_INTRO=Этот файл устанавливает LibreTranslate при необходимости и открывает сервер на http://localhost:5000 для WoWTranslateControl."
set "MSG_KEEPOPEN=Оставьте это окно открытым во время игры. Ctrl+C для остановки."
set "MSG_PYNOTE=Используется Python 3.12 (совместим до 3.13). Python 3.14/3.15 все еще ломает пакеты LibreTranslate, такие как numpy."
set "MSG_ASK312=Python 3.12 не найден. Запрашиваю у Python Manager..."
set "MSG_DLMANAGER=Python Manager не отвечает. Скачиваю официальный..."
set "MSG_INSTALLMANAGER=Установка Python Manager (может запросить права администратора)..."
set "MSG_ERRDL=[ОШИБКА] Не удалось скачать Python Manager. Скачайте и установите вручную:"
set "MSG_ERRDL2=Затем запустите этот файл снова."
set "MSG_ERRPY=[ОШИБКА] Не удалось получить совместимый Python (3.12, до 3.13). Python 3.14/3.15 ломает пакеты LibreTranslate (numpy)."
set "MSG_ERRPY2=Установите Python Manager и выполните: py install 3.12 - затем запустите этот файл снова."
set "MSG_ERRVER=[ОШИБКА] Нужен Python 3.12 (совместим от 3.8 до 3.13). Выполните: py install 3.12 и попробуйте снова."
set "MSG_INSTALLING=LibreTranslate еще не установлен. Установка через pip..."
set "MSG_WAIT=(в первый раз может занять несколько минут)"
set "MSG_ERRINSTALL=[ОШИБКА] Установка не удалась. Смотрите сообщение выше, проверьте интернет и запустите файл снова."
set "MSG_ERREXE=[ОШИБКА] Установлено, но не найден libretranslate.exe или модуль. Выполните вручную:"
set "MSG_OPENING=Открытие сервера на http://localhost:5000 ..."
set "MSG_MODELS=В первый раз он скачивает языковые модели (это занимает время)."
set "MSG_AFTER=Затем в WoWTranslateControl: Управление службами > LibreTranslate > Проверить LibreTranslate."
set "MSG_CLOSED=Сервер закрыт. Если он закрылся сам, смотрите ошибку выше"
set "MSG_CLOSED2=(порт 5000 может уже использоваться другим LibreTranslate)."
goto :eof

:lang_zhCN
set "MSG_TAGLINE=本地 LibreTranslate（免费、无限制、在您的电脑上运行）"
set "MSG_INTRO=此文件会在需要时安装 LibreTranslate，并为 WoWTranslateControl 在 http://localhost:5000 打开服务器。"
set "MSG_KEEPOPEN=游戏时请保持此窗口打开。按 Ctrl+C 停止。"
set "MSG_PYNOTE=使用 Python 3.12（兼容至 3.13）。Python 3.14/3.15 仍会破坏 numpy 等 LibreTranslate 软件包。"
set "MSG_ASK312=未找到 Python 3.12。正在向 Python Manager 请求..."
set "MSG_DLMANAGER=Python Manager 没有响应。正在下载官方版本..."
set "MSG_INSTALLMANAGER=正在安装 Python Manager（可能请求管理员权限）..."
set "MSG_ERRDL=[错误] 无法下载 Python Manager。请手动下载并安装："
set "MSG_ERRDL2=然后再次运行此文件。"
set "MSG_ERRPY=[错误] 无法获得兼容的 Python（3.12，至 3.13）。Python 3.14/3.15 会破坏 LibreTranslate 软件包（numpy）。"
set "MSG_ERRPY2=安装 Python Manager 并运行：py install 3.12 - 然后再次运行此文件。"
set "MSG_ERRVER=[错误] 需要 Python 3.12（兼容 3.8 至 3.13）。运行：py install 3.12 后重试。"
set "MSG_INSTALLING=LibreTranslate 尚未安装。正在用 pip 安装..."
set "MSG_WAIT=（第一次可能需要几分钟）"
set "MSG_ERRINSTALL=[错误] 安装失败。请查看上面的消息，检查网络后再次运行此文件。"
set "MSG_ERREXE=[错误] 已安装，但找不到 libretranslate.exe 或模块。请手动运行："
set "MSG_OPENING=正在打开服务器 http://localhost:5000 ..."
set "MSG_MODELS=第一次会下载语言模型（需要一些时间）。"
set "MSG_AFTER=然后在 WoWTranslateControl 中：管理服务 > LibreTranslate > 测试 LibreTranslate。"
set "MSG_CLOSED=服务器已关闭。如果它自行关闭，请查看上面的错误"
set "MSG_CLOSED2=（端口 5000 可能已被另一个 LibreTranslate 使用）。"
goto :eof

:lang_zhTW
set "MSG_TAGLINE=本機 LibreTranslate（免費、無限制、在您的電腦上執行）"
set "MSG_INTRO=此檔案會在需要時安裝 LibreTranslate，並為 WoWTranslateControl 在 http://localhost:5000 開啟伺服器。"
set "MSG_KEEPOPEN=遊戲時請保持此視窗開啟。按 Ctrl+C 停止。"
set "MSG_PYNOTE=使用 Python 3.12（相容至 3.13）。Python 3.14/3.15 仍會破壞 numpy 等 LibreTranslate 套件。"
set "MSG_ASK312=找不到 Python 3.12。正在向 Python Manager 請求..."
set "MSG_DLMANAGER=Python Manager 沒有回應。正在下載官方版本..."
set "MSG_INSTALLMANAGER=正在安裝 Python Manager（可能要求管理員權限）..."
set "MSG_ERRDL=[錯誤] 無法下載 Python Manager。請手動下載並安裝："
set "MSG_ERRDL2=然後再次執行此檔案。"
set "MSG_ERRPY=[錯誤] 無法取得相容的 Python（3.12，至 3.13）。Python 3.14/3.15 會破壞 LibreTranslate 套件（numpy）。"
set "MSG_ERRPY2=安裝 Python Manager 並執行：py install 3.12 - 然後再次執行此檔案。"
set "MSG_ERRVER=[錯誤] 需要 Python 3.12（相容 3.8 至 3.13）。執行：py install 3.12 後重試。"
set "MSG_INSTALLING=LibreTranslate 尚未安裝。正在用 pip 安裝..."
set "MSG_WAIT=（第一次可能需要幾分鐘）"
set "MSG_ERRINSTALL=[錯誤] 安裝失敗。請查看上面的訊息，檢查網路後再次執行此檔案。"
set "MSG_ERREXE=[錯誤] 已安裝，但找不到 libretranslate.exe 或模組。請手動執行："
set "MSG_OPENING=正在開啟伺服器 http://localhost:5000 ..."
set "MSG_MODELS=第一次會下載語言模型（需要一些時間）。"
set "MSG_AFTER=然後在 WoWTranslateControl 中：管理服務 > LibreTranslate > 測試 LibreTranslate。"
set "MSG_CLOSED=伺服器已關閉。如果它自行關閉，請查看上面的錯誤"
set "MSG_CLOSED2=（連接埠 5000 可能已被另一個 LibreTranslate 使用）。"
goto :eof

:lang_trTR
set "MSG_TAGLINE=Yerel LibreTranslate (ucretsiz, sinirsiz, PC'nizde calisir)"
set "MSG_INTRO=Bu dosya gerekirse LibreTranslate'i kurar ve WoWTranslateControl icin sunucuyu http://localhost:5000 adresinde acar."
set "MSG_KEEPOPEN=Oynarken bu pencereyi acik birakin. Durdurmak icin Ctrl+C."
set "MSG_PYNOTE=Python 3.12 kullanir (3.13'e kadar uyumlu). Python 3.14/3.15, numpy gibi LibreTranslate paketlerini hala bozar."
set "MSG_ASK312=Python 3.12 bulunamadi. Python Manager'dan isteniyor..."
set "MSG_DLMANAGER=Python Manager cevap vermedi. Resmi olan indiriliyor..."
set "MSG_INSTALLMANAGER=Python Manager kuruluyor (yonetici izni isteyebilir)..."
set "MSG_ERRDL=[HATA] Python Manager indirilemedi. Manuel olarak indirip kurun:"
set "MSG_ERRDL2=Sonra bu dosyayi tekrar calistirin."
set "MSG_ERRPY=[HATA] Uyumlu bir Python alinamadi (3.12, 3.13'e kadar). Python 3.14/3.15 LibreTranslate paketlerini (numpy) bozar."
set "MSG_ERRPY2=Python Manager'i kurun ve calistirin: py install 3.12 - sonra bu dosyayi tekrar calistirin."
set "MSG_ERRVER=[HATA] Python 3.12 gerekli (3.8'den 3.13'e kadar uyumlu). Calistirin: py install 3.12 ve tekrar deneyin."
set "MSG_INSTALLING=LibreTranslate henuz kurulu degil. pip ile kuruluyor..."
set "MSG_WAIT=(ilk seferde birkac dakika surebilir)"
set "MSG_ERRINSTALL=[HATA] Kurulum basarisiz oldu. Yukaridaki mesaja bakin, interneti kontrol edin ve dosyayi tekrar calistirin."
set "MSG_ERREXE=[HATA] Kuruldu ama libretranslate.exe veya modul bulunamadi. Manuel calistirin:"
set "MSG_OPENING=Sunucu aciliyor: http://localhost:5000 ..."
set "MSG_MODELS=Ilk seferde dil modellerini indirir (biraz surer)."
set "MSG_AFTER=Sonra WoWTranslateControl'da: Hizmetleri yonet > LibreTranslate > LibreTranslate'i test et."
set "MSG_CLOSED=Sunucu kapandi. Kendiliginden kapandiysa yukaridaki hataya bakin"
set "MSG_CLOSED2=(5000 portu baska bir LibreTranslate tarafindan kullaniliyor olabilir)."
goto :eof
