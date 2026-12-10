# Destructive only to the newly installed candidate in a disposable GitHub-hosted runner.
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Installer smoke test is restricted to GitHub-hosted CI.'}
Set-Location $PSScriptRoot
$release=[string]([xml](Get-Content .\SteamCardProfitScanner.csproj -Raw)).Project.PropertyGroup.InformationalVersion
if($release -cnotmatch '^\d+\.\d+\.\d+(?:-RC[1-9]\d*)?$'){throw 'Invalid version.'}
$root=Join-Path $env:LOCALAPPDATA 'Programs\SteamCardProfitScanner'
$profile=Join-Path $env:LOCALAPPDATA 'SteamCardProfitScanner'
$installed=Join-Path $root $release
if((Test-Path -LiteralPath $root) -or (Test-Path -LiteralPath $profile)){throw 'Expected empty CI profile.'}
$payload=Join-Path $PSScriptRoot "dist\SteamCardProfitScanner-v$release-win-x64"
$setup=Join-Path $PSScriptRoot "dist\SteamCardProfitScanner-v$release-Setup-win-x64.exe"
$desktopLink=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) "Steam Ultimate Toolkit $release.lnk"
$menuLink=Join-Path ([Environment]::GetFolderPath('Programs')) "Steam Ultimate Toolkit\Steam Ultimate Toolkit $release.lnk"
function Assert-Shortcut([string]$Link,[string]$Destination) {
    if(!(Test-Path -LiteralPath $Link -PathType Leaf)){throw 'Application shortcut missing.'}
    $shell=New-Object -ComObject WScript.Shell
    $shortcut=$shell.CreateShortcut($Link)
    if($shortcut.TargetPath -ine (Join-Path $Destination 'SteamCardProfitScanner.exe') -or $shortcut.WorkingDirectory -ine $Destination){throw 'Shortcut target or working directory mismatch.'}
    $icon=Join-Path $Destination 'release-docs\Toolkit.ico'
    if($shortcut.IconLocation -ine ($icon+',0')){throw "Shortcut icon mismatch."}
    if(!(Test-Path -LiteralPath $icon -PathType Leaf) -or (Get-FileHash -LiteralPath $icon).Hash -ine (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'installer\Toolkit.ico')).Hash){throw 'Installed icon hash mismatch.'}
}
# Reproduce the released legacy setup using the exact original .iss and current verified payload.
# No Steam network requests or real account profiles.
$legacyRoot=Join-Path $env:RUNNER_TEMP ('sut-legacy-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $legacyRoot | Out-Null
$legacySource=Join-Path $legacyRoot 'Legacy.iss'
$legacyLines=git show 'cf9372f1e1ff681ee71b7567cec9d24e7df0e937:installer/Setup.iss'
if($LASTEXITCODE -ne 0 -or !$legacyLines){throw 'Cannot retrieve legacy installer source.'}
$legacyLines | Set-Content -LiteralPath $legacySource -Encoding ascii
$compiler="${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
& $compiler "/DRelease=$release" "/DPayload=$payload" "/DOutputDir=$legacyRoot" $legacySource
if($LASTEXITCODE -ne 0){throw 'Legacy setup fixture build failed.'}
$legacySetup=Join-Path $legacyRoot "SteamCardProfitScanner-v$release-Setup-win-x64.exe"
$p=Start-Process -FilePath $legacySetup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-' -PassThru
if(!$p.WaitForExit(120000)){ $p.Kill();throw 'Legacy setup timeout.' }
if($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $installed 'SteamCardProfitScanner.exe')) -or (Test-Path -LiteralPath $desktopLink)){throw 'Legacy install fixture failed.'}
if(Test-Path -LiteralPath $profile){throw 'Legacy installer created account state unexpectedly.'}
New-Item -ItemType Directory -Path $profile -ErrorAction Stop | Out-Null
$sentinel=Join-Path $profile 'ci-sentinel.txt'; 'CI isolation fixture' | Set-Content -LiteralPath $sentinel
$sentinelHash=(Get-FileHash -LiteralPath $sentinel).Hash
Write-Host 'PASS: reproduced prior released installer with no desktop shortcut.'
$p=Start-Process -FilePath $setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-' -PassThru
if(!$p.WaitForExit(120000)){ $p.Kill();throw 'Setup timeout' }
if($p.ExitCode -ne 0){throw 'Setup failed.'}
if(!(Test-Path -LiteralPath $installed)){throw 'Installation missing.'}
Assert-Shortcut $desktopLink $installed
Assert-Shortcut $menuLink $installed
Write-Host 'PASS: default desktop and Start menu shortcuts target the installed executable and branded icon.'
# Verify every application file, not only the executable.
$m=Get-Content -LiteralPath (Join-Path $payload 'release-manifest.json') -Raw | ConvertFrom-Json
foreach($entry in $m.files){$f=Join-Path $installed $entry.path;if(!(Test-Path -LiteralPath $f) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ine $entry.sha256){throw 'Installed application integrity mismatch.'}}
# Verify legal notices survive packaging and installation, byte for byte.
foreach($notice in @('LICENSE-NOTICE.md','THIRD_PARTY_NOTICES.md','LICENSES/IdleMaster-GPL-2.0.txt','LICENSES/SteamKit2-LGPL-2.1.txt')){
    $source=Join-Path $PSScriptRoot $notice
    $archived=Join-Path $payload $notice
    $target=Join-Path (Join-Path $installed 'release-docs') $notice
    foreach($file in @($source,$archived,$target)){
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing license notice: $notice"}
    }
    $expected=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
    if((Get-FileHash -LiteralPath $archived -Algorithm SHA256).Hash -cne $expected -or (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -cne $expected){throw "License notice mismatch: $notice"}
}
Write-Host 'PASS: third-party notices and included license texts preserved in installer.'
. (Join-Path $PSScriptRoot 'tools/CopyVerifiedLicenseNotices.ps1')
Assert-VerifiedLicenseNotices (Join-Path $payload 'LICENSES')
Assert-VerifiedLicenseNotices (Join-Path $installed 'release-docs/LICENSES')
Write-Host 'PASS: exact upstream package notices survive installation.'
$additionalSource=Join-Path $PSScriptRoot 'tools/Additional-Upstream-Licenses.txt'
$additionalHash=(Get-FileHash -LiteralPath $additionalSource -Algorithm SHA256).Hash
foreach ($licenseRoot in @((Join-Path $payload 'LICENSES'), (Join-Path $installed 'release-docs/LICENSES'))) {
    $additional=Join-Path $licenseRoot 'Additional-Upstream-Licenses.txt'
    if (!(Test-Path -LiteralPath $additional -PathType Leaf) -or (Get-FileHash -LiteralPath $additional -Algorithm SHA256).Hash -cne $additionalHash) { throw 'Additional upstream licenses missing or changed.' }
}
Write-Host 'PASS: additional upstream MIT and Apache notices preserved.'
if(!(Test-Path -LiteralPath $sentinel) -or (Get-FileHash -LiteralPath $sentinel).Hash -ine $sentinelHash){throw 'Reinstall changed the existing profile.'}
Write-Host 'PASS: legacy RC4 upgraded in place without uninstall; shortcuts repaired and profile preserved.'
# A registered installation must not be silently moved to another folder.
$moveTarget=Join-Path $legacyRoot 'different folder'
$move=Start-Process -FilePath $setup -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="'+$moveTarget+'"')) -PassThru
if(!$move.WaitForExit(120000)){ $move.Kill();throw 'Relocation guard timeout.' }
if($move.ExitCode -eq 0 -or (Test-Path -LiteralPath (Join-Path $moveTarget 'SteamCardProfitScanner.exe'))){throw 'Existing install was silently relocated.'}
Assert-Shortcut $desktopLink $installed
Assert-Shortcut $menuLink $installed
Write-Host 'PASS: relocation guard preserves existing installation.'

$uninstall=@(Get-ChildItem -LiteralPath $installed -File -Filter 'unins*.exe')
if($uninstall.Count -ne 1){throw 'Uninstaller missing.'}
$u=Start-Process -FilePath $uninstall[0].FullName -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru
if(!$u.WaitForExit(120000)){ $u.Kill();throw 'Uninstall timeout' }
if($u.ExitCode -ne 0){throw 'Uninstall failed.'}
if((Test-Path -LiteralPath (Join-Path $installed 'SteamCardProfitScanner.exe')) -or !(Test-Path -LiteralPath $sentinel)){throw 'Removal or profile preservation failed.'}
if((Test-Path -LiteralPath $desktopLink) -or (Test-Path -LiteralPath $menuLink)){throw 'Shortcut removal failed.'}
$custom=Join-Path $env:RUNNER_TEMP ('SUT install test '+[guid]::NewGuid().ToString('N'))
$occupied=Join-Path $custom 'occupied'
$destination=Join-Path $custom 'custom destination'
New-Item -ItemType Directory -Path $occupied -Force | Out-Null
$keep=Join-Path $occupied 'keep.txt'
'Do not overwrite' | Set-Content -LiteralPath $keep
$keepHash=(Get-FileHash -LiteralPath $keep).Hash
function Invoke-TestSetup([string]$Destination) {
    $args=@('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/DIR="'+$Destination+'"'))
    $proc=Start-Process -FilePath $setup -ArgumentList $args -PassThru
    if(!$proc.WaitForExit(120000)){ $proc.Kill();throw 'Custom setup timeout.' }
    return $proc.ExitCode
}
if((Invoke-TestSetup $occupied) -eq 0 -or (Get-FileHash -LiteralPath $keep).Hash -ine $keepHash -or @(Get-ChildItem -LiteralPath $occupied -Force).Count -ne 1){throw 'Unsafe occupied-folder installation was not rejected.'}
if((Invoke-TestSetup $profile) -eq 0 -or !(Test-Path -LiteralPath $sentinel)){throw 'Unsafe profile-folder installation was not rejected.'}
New-Item -ItemType Directory -Path $destination -Force | Out-Null
if((Invoke-TestSetup $destination) -ne 0){throw 'Installation into an empty custom directory failed.'}
foreach($entry in $m.files){
    $file=Join-Path $destination $entry.path
    if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file).Hash -ine $entry.sha256){throw 'Custom installed application integrity mismatch.'}
}
Assert-Shortcut $desktopLink $destination
Assert-Shortcut $menuLink $destination
$uninstaller=@(Get-ChildItem -LiteralPath $destination -File -Filter 'unins*.exe')
if($uninstaller.Count -ne 1){throw 'Custom uninstaller missing.'}
$u=Start-Process -FilePath $uninstaller[0].FullName -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru
if(!$u.WaitForExit(120000)){ $u.Kill();throw 'Custom uninstall timeout.' }
if($u.ExitCode -ne 0 -or (Test-Path -LiteralPath (Join-Path $destination 'SteamCardProfitScanner.exe')) -or (Test-Path -LiteralPath $desktopLink) -or (Test-Path -LiteralPath $menuLink) -or !(Test-Path -LiteralPath $sentinel)){throw 'Custom uninstall or profile preservation failed.'}
# Inno may remove the destination asynchronously on exit. Use literal .NET
# operations on this unique CI fixture, not the PowerShell provider's directory removal.
[IO.File]::Delete($keep)
[IO.Directory]::Delete($occupied, $false)
for($attempt=0; $attempt -lt 30 -and [IO.Directory]::Exists($destination); $attempt++){
    try { [IO.Directory]::Delete($destination, $false) }
    catch [IO.DirectoryNotFoundException] { break }
    catch [IO.IOException] { Start-Sleep -Milliseconds 250 }
    catch [UnauthorizedAccessException] { Start-Sleep -Milliseconds 250 }
}
if([IO.Directory]::Exists($destination)){throw 'Custom install directory still contains files or is locked after uninstall.'}
[IO.Directory]::Delete($custom, $false)
Write-Host 'PASS: custom folder with spaces, empty-folder installation, desktop and Start menu icons, rejection of occupied/profile folders, uninstall and profile preservation.'
Remove-Item -LiteralPath $sentinel -Force
Remove-Item -LiteralPath $profile
Write-Host 'PASS: installed payload hashes, uninstall and preservation of synthetic local state.'
