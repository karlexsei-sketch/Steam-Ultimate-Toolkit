# Per-user installation. Account data and previous versions remain untouched.
$ErrorActionPreference='Stop'
$src=Join-Path $PSScriptRoot 'app'
if (-not (Test-Path -LiteralPath (Join-Path $src 'SteamCardProfitScanner.exe'))) { throw 'No compiled app. Run Build-Release.cmd in the source archive first.' }
if (Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue) { throw 'Exit all versions from the tray before installing.' }
. (Join-Path $PSScriptRoot 'ReleaseManifest390.ps1')
$manifest=Join-Path $PSScriptRoot 'release-manifest.json'
$release=Test-ReleaseManifest390 $src $manifest
$root=Join-Path $env:LOCALAPPDATA 'Programs\SteamCardProfitScanner'
$version=(Get-Item -LiteralPath (Join-Path $src 'SteamCardProfitScanner.exe')).VersionInfo.FileVersion
if ($version -notmatch '^(\d+\.\d+\.\d+)(?:\.\d+)?$') { throw 'Invalid executable version.' }
$version=$Matches[1]
if ($release -cnotmatch ('^'+[regex]::Escape($version)+'(?:-RC[1-9]\d*)?$')) { throw 'Executable and release manifest versions differ.' }
# Serialize changes to the per-user installation tree, across sessions.
New-Item -ItemType Directory -Path $root -Force | Out-Null
if ((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Installation root is a reparse point.' }
$lockPath=Join-Path $root '.install.lock'
if ((Test-Path -LiteralPath $lockPath) -and ((Get-Item -LiteralPath $lockPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Invalid installation lock path.' }
$installLock=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
$dest=Join-Path $root $release
$menu=Join-Path ([Environment]::GetFolderPath('Programs')) 'Steam Ultimate Toolkit'
$linkPath=Join-Path $menu "Steam Ultimate Toolkit $release.lnk"
$uninstallPath=Join-Path $menu "Uninstall $release.lnk"
if ((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath $linkPath) -or (Test-Path -LiteralPath $uninstallPath)) { throw 'Release directory or shortcut already exists. No files overwritten.' }
$stage=Join-Path $root ('.install-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$published=$false
try {
 foreach($item in Get-ChildItem -LiteralPath $src -Force){Copy-Item -LiteralPath $item.FullName -Destination $stage -Recurse -Force}
 if ((Test-ReleaseManifest390 $stage $manifest) -cne $release) { throw 'Staged payload integrity check failed.' }
 $docs=Join-Path $stage 'release-docs'
 if ((Test-Path -LiteralPath $docs) -or (Test-Path -LiteralPath (Join-Path $stage 'Uninstall.ps1'))) { throw 'Reserved installer path exists in payload.' }
 New-Item -ItemType Directory -Path $docs | Out-Null
 foreach($file in 'README_RU.md','README.md','README.ru.md','USER_GUIDE.md','USER_GUIDE.ru.md','FAQ.md','PRIVACY.md','PRIVACY.ru.md','SECURITY.md','CHANGELOG.md','LICENSE-NOTICE.md','THIRD_PARTY_NOTICES.md','PLUGIN_SDK_RU.md','RELEASE_SIGNING_RU.md','ROADMAP_82_RU.md','ACCEPTANCE_RESULTS_V390.csv','PRIVACY_RELEASE_RU.md','release-manifest.json') { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $docs }
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSES') -Destination $docs -Recurse
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall.ps1') -Destination $stage
 if (Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue) { throw 'Exit the running application before installation.' }
 New-Item -ItemType Directory -Path $menu -Force | Out-Null
 [IO.Directory]::Move($stage,$dest)
 $published=$true
 $shell=New-Object -ComObject WScript.Shell
 $link=$shell.CreateShortcut($linkPath)
 $link.TargetPath=Join-Path $dest 'SteamCardProfitScanner.exe';$link.WorkingDirectory=$dest;$link.Save()
 $uninstall=$shell.CreateShortcut($uninstallPath)
 $uninstall.TargetPath=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe';$uninstall.Arguments='-NoProfile -File "'+(Join-Path $dest 'Uninstall.ps1')+'"';$uninstall.Save()
 Write-Host "Installed: $dest. WebView2 Runtime must be installed for embedded Steam."
} catch {
 if($published){
   Remove-Item -LiteralPath $linkPath,$uninstallPath -Force -ErrorAction SilentlyContinue
   Remove-Item -LiteralPath $dest -Recurse -Force -ErrorAction SilentlyContinue
 }
 throw
} finally {
 if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}
}

} finally { $installLock.Dispose() }
