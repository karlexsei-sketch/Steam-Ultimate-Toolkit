@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Finish-Release.ps1" %*
set "RC=%ERRORLEVEL%"
echo.
echo Exit %RC% - 2 means a binary candidate exists, not public release approval.
pause
exit /b %RC%
