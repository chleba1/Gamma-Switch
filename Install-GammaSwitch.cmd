@echo off
setlocal
title Gamma Switch setup
if not exist "%~dp0Install.ps1" (
    echo Setup files are missing. Extract the entire ZIP before running this installer.
    set "result=1"
    goto finish
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1"
set "result=%ERRORLEVEL%"
if not "%result%"=="0" (
    echo Installation failed. Check the error above.
) else (
    echo Setup complete. Open GammaSwitch from your Desktop.
)
:finish
if /I not "%~1"=="--no-pause" pause
exit /b %result%
