@echo off
cd /d "%~dp0"
echo Full audit plus isolated 15-minute tray soak. No account data.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Audit-Windows.ps1" -InstallSdk -PublicServices -TraySoak
set "RC=%ERRORLEVEL%"
echo Audit exit code: %RC%
pause
exit /b %RC%
