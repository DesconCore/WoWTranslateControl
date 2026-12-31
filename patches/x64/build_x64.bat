@echo off
rem WoWTranslateDirect x64 build script (MSVC x64, static CRT, MASM detour)
rem Finds Visual Studio 2022 via vswhere (works locally and on GitHub Actions).
setlocal
cd /d %~dp0
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSINSTALL=%%i"
if not defined VSINSTALL (
  echo Visual Studio 2022 with C++ tools not found.
  exit /b 1
)
call "%VSINSTALL%\VC\Auxiliary\Build\vcvarsall.bat" x64
if errorlevel 1 exit /b 1
if not exist build mkdir build
del /q build\*.dll build\*.obj build\*.lib build\*.exp build\*.map 2>nul
echo === assemble detour stub (MASM x64) ===
ml64 /nologo /c /Fo build\detour_x64.obj src\detour_x64.asm
if errorlevel 1 goto fail
if not exist build\detour_x64.obj goto fail
echo === build dinput8.dll (x64 proxy) ===
cl /nologo /utf-8 /O2 /MT /EHsc /LD /W3 /Fe:build\dinput8.dll src\dinput8_proxy.cpp /link /DEF:src\dinput8.def
if errorlevel 1 goto fail
echo === build WoWTranslateDirect.dll (x64 engine) ===
cl /nologo /utf-8 /O2 /MT /EHsc /LD /W3 /std:c++17 /I third_party /Fe:build\WoWTranslateDirect.dll src\direct_main.cpp src\translator.cpp src\wt_log.cpp build\detour_x64.obj /link winhttp.lib /MAP:build\WoWTranslateDirect.map /MAPINFO:EXPORTS
if errorlevel 1 goto fail
if not exist build\WoWTranslateDirect.dll goto fail
if not exist ..\..\assets\direct-dll-x64 mkdir ..\..\assets\direct-dll-x64
copy /y build\dinput8.dll ..\..\assets\direct-dll-x64\dinput8.dll >nul
copy /y build\WoWTranslateDirect.dll ..\..\assets\direct-dll-x64\WoWTranslateDirect.dll >nul
echo BUILD OK
exit /b 0
:fail
echo BUILD FAILED
exit /b 1
