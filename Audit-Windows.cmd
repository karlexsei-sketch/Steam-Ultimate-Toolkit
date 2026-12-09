@echo off
cd /d "%~dp0"
echo Full audit: offline tests, 120s tray benchmark, public read-only Steam/store probes.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Audit-Windows.ps1" -InstallSdk -PublicServices
set "RC=%ERRORLEVEL%"
echo Audit exit code: %RC%
pause
exit /b %RC%
