@echo off
cd /d "%~dp0"
del "%TEMP%\SteamCardProfitScanner-selftest.txt" 2>nul
dotnet run --project SteamCardProfitScanner.csproj -- --self-test
if errorlevel 1 (echo FAIL & pause & exit /b 1)
if exist "%TEMP%\SteamCardProfitScanner-selftest.txt" (type "%TEMP%\SteamCardProfitScanner-selftest.txt") else (echo FAIL: no test result & pause & exit /b 1)
findstr /b /c:"PASS:" "%TEMP%\SteamCardProfitScanner-selftest.txt" >nul || (echo FAIL: test result & pause & exit /b 1)
pause
