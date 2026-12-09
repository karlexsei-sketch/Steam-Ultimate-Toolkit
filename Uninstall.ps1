$ErrorActionPreference='Stop'
if (Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue) { throw 'Exit the application from the tray first.' }
$root = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs\SteamCardProfitScanner'))
# Serialize changes to the per-user installation tree, across sessions.
New-Item -ItemType Directory -Path $root -Force | Out-Null
if ((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Installation root is a reparse point.' }
$lockPath=Join-Path $root '.install.lock'
if ((Test-Path -LiteralPath $lockPath) -and ((Get-Item -LiteralPath $lockPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Invalid installation lock path.' }
$installLock=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
$dest = [IO.Path]::GetFullPath($PSScriptRoot)
$version = Split-Path $dest -Leaf
if ((Split-Path $dest -Parent) -ine $root -or $version -notmatch '^\d+\.\d+\.\d+(?:-RC[1-9]\d*)?$' -or -not (Test-Path (Join-Path $dest 'SteamCardProfitScanner.exe'))) { throw 'Run Uninstall.ps1 only from the installed version folder.' }
if ((Get-Item -LiteralPath $dest -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Installed version is a reparse point.' }
if((Read-Host "Remove installed v$version? Account data and browser profiles will be retained. Type YES") -cne 'YES') { exit }
$menu=Join-Path ([Environment]::GetFolderPath('Programs')) 'Steam Ultimate Toolkit'
Remove-Item (Join-Path $menu "Steam Ultimate Toolkit $version.lnk"),(Join-Path $menu "Uninstall $version.lnk") -ErrorAction SilentlyContinue
Set-Location $env:TEMP
if(Test-Path $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
Write-Host 'Removed application files only.'

} finally { $installLock.Dispose() }
