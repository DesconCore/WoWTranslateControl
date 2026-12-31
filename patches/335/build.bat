@echo off
rem WoWTranslateDirect build script (MSVC x86, static CRT)
rem Finds Visual Studio 2022 via vswhere (works locally and on GitHub Actions).
setlocal
cd /d %~dp0
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSINSTALL=%%i"
if not defined VSINSTALL (
  echo Visual Studio 2022 with C++ tools not found.
  exit /b 1
)
call "%VSINSTALL%\VC\Auxiliary\Build\vcvarsall.bat" x86
if errorlevel 1 exit /b 1
if not exist build mkdir build
del /q build\*.dll build\*.obj build\*.lib build\*.exp build\*.map 2>nul
echo === build dinput8.dll (proxy) ===
cl /nologo /utf-8 /O2 /MT /EHsc /LD /W3 /Fe:build\dinput8.dll src\dinput8_proxy.cpp /link /DEF:src\dinput8.def
if errorlevel 1 goto fail
echo === build WoWTranslateDirect.dll (engine) ===
cl /nologo /utf-8 /O2 /MT /EHsc /LD /W3 /std:c++17 /I third_party /Fe:build\WoWTranslateDirect.dll src\direct_main.cpp src\translator.cpp src\wt_log.cpp /link winhttp.lib
if errorlevel 1 goto fail
if not exist build\WoWTranslateDirect.dll goto fail
if not exist ..\..\assets\direct-dll mkdir ..\..\assets\direct-dll
copy /y build\dinput8.dll ..\..\assets\direct-dll\dinput8.dll >nul
copy /y build\WoWTranslateDirect.dll ..\..\assets\direct-dll\WoWTranslateDirect.dll >nul
echo BUILD OK
exit /b 0
:fail
echo BUILD FAILED
exit /b 1
