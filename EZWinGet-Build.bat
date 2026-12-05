@echo off
cd /d "%~dp0"

set "VERSION=2.5"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "VERFILE=%TEMP%\EZWinGet_Version.cs"

echo ============================================
echo   EZWinGet Build - version %VERSION%
echo ============================================
echo.
echo Folder: %CD%
echo.

echo Stamping version %VERSION%...
> "%VERFILE%" echo using System.Reflection;
>> "%VERFILE%" echo [assembly: AssemblyTitle("EZWinGet")]
>> "%VERFILE%" echo [assembly: AssemblyProduct("EZWinGet")]
>> "%VERFILE%" echo [assembly: AssemblyCopyright("ChronoZaga")]
>> "%VERFILE%" echo [assembly: AssemblyVersion("%VERSION%")]
>> "%VERFILE%" echo [assembly: AssemblyFileVersion("%VERSION%")]
>> "%VERFILE%" echo [assembly: AssemblyInformationalVersion("%VERSION%")]

echo Compiling EZWinGet.cs to EZWinGet.exe, x64...
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /out:EZWinGet.exe /win32icon:EZWinGet.ico /resource:EZWinGet.ico,EZWinGet.EZ.ico /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll EZWinGet.cs "%VERFILE%"
set "RESULT=%ERRORLEVEL%"

del "%VERFILE%"

if "%RESULT%"=="0" (
    echo Build succeeded.
) else (
    echo.
    echo BUILD FAILED. See the errors above.
    echo If EZWinGet is running, exit it from the tray and try again.
)
echo.

if exist "EZWinGet.ini" (
    echo EZWinGet.ini already exists - left unchanged.
) else (
    echo Creating default EZWinGet.ini...
    > "EZWinGet.ini" echo [Settings]
    >> "EZWinGet.ini" echo UpdateIntervalHours=0
    >> "EZWinGet.ini" echo ShowExitOption=true
    >> "EZWinGet.ini" echo ShowWinGetConsoleOption=true
    >> "EZWinGet.ini" echo CheckUpdatesOnUnlock=true
    >> "EZWinGet.ini" echo ShowBlockUnblockOption=true
    >> "EZWinGet.ini" echo ShowAutostartChange=false
    >> "EZWinGet.ini" echo EnableAutostartOnLaunch=true
)
echo.

if "%RESULT%"=="0" echo Done. EZWinGet.exe version %VERSION% is ready.
echo.
pause
