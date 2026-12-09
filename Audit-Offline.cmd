@echo off
cd /d "%~dp0"
echo Offline-only audit. Network probes and tray benchmark are skipped.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Audit-Windows.ps1" -InstallSdk -OfflineOnly
set "RC=%ERRORLEVEL%"
echo Audit exit code: %RC%
pause
exit /b %RC%
