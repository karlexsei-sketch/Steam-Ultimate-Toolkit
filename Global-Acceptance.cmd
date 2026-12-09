@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Global-Acceptance.ps1" %*
exit /b %ERRORLEVEL%
