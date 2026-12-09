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
$p=Start-Process -FilePath $setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-' -PassThru
if(!$p.WaitForExit(120000)){ $p.Kill();throw 'Setup timeout' }
if($p.ExitCode -ne 0){throw 'Setup failed.'}
if(!(Test-Path -LiteralPath $installed)){throw 'Installation missing.'}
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
if(Test-Path -LiteralPath $profile){throw 'Installer created account state unexpectedly.'}
# A sentinel in the user-data directory must survive uninstall. Never use a real profile here.
New-Item -ItemType Directory -Path $profile -ErrorAction Stop | Out-Null
$sentinel=Join-Path $profile 'ci-sentinel.txt'; 'CI isolation fixture' | Set-Content -LiteralPath $sentinel
$uninstall=@(Get-ChildItem -LiteralPath $installed -File -Filter 'unins*.exe')
if($uninstall.Count -ne 1){throw 'Uninstaller missing.'}
$u=Start-Process -FilePath $uninstall[0].FullName -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru
if(!$u.WaitForExit(120000)){ $u.Kill();throw 'Uninstall timeout' }
if($u.ExitCode -ne 0){throw 'Uninstall failed.'}
if((Test-Path -LiteralPath (Join-Path $installed 'SteamCardProfitScanner.exe')) -or !(Test-Path -LiteralPath $sentinel)){throw 'Removal or profile preservation failed.'}
Remove-Item -LiteralPath $sentinel -Force
Remove-Item -LiteralPath $profile
Write-Host 'PASS: installed payload hashes, uninstall and preservation of synthetic local state.'
