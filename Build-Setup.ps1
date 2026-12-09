# Build a GUI setup from the already-verified candidate output. No access to account profiles.
[CmdletBinding()]
param([string]$Compiler="${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. (Join-Path $PSScriptRoot 'ReleaseManifest390.ps1')
$release=[string]([xml](Get-Content .\SteamCardProfitScanner.csproj -Raw)).Project.PropertyGroup.InformationalVersion
if($release -cnotmatch '^\d+\.\d+\.\d+(?:-RC[1-9]\d*)?$'){throw 'Invalid release version.'}
$dist=Join-Path $PSScriptRoot 'dist'
$payload=Join-Path $dist "SteamCardProfitScanner-v$release-win-x64"
$zip=$payload+'.zip'
if(!(Test-Path -LiteralPath $zip) -or !(Test-Path -LiteralPath ($zip+'.sha256'))){throw 'Run Build-Release.ps1 first.'}
if((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ine (Get-Content -LiteralPath ($zip+'.sha256') -Raw).Trim()){throw 'Candidate ZIP checksum mismatch.'}
if(!(Test-Path -LiteralPath $Compiler)){throw 'Inno Setup 6 compiler not found.'}
# Check original payload against the exact archived tree before embedding it.
. (Join-Path $PSScriptRoot 'ReleasePrivacy400.ps1')
$verify=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-setup-'+[guid]::NewGuid().ToString('N'))
$setup=Join-Path $dist "SteamCardProfitScanner-v$release-Setup-win-x64.exe"
if((Test-Path -LiteralPath $setup) -or (Test-Path -LiteralPath ($setup+'.sha256'))){throw 'Setup output already exists.'}
try {
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 [IO.Compression.ZipFile]::ExtractToDirectory($zip,$verify)
 Assert-IdenticalReleaseTrees400 $payload $verify
 if((Test-ReleaseManifest390 (Join-Path $verify 'app') (Join-Path $verify 'release-manifest.json')) -cne $release){throw 'Candidate manifest mismatch.'}
 Assert-CleanPayload400 (Join-Path $verify 'app')
 # Inno compiles only the exact validated archive files, never the source folder or profile.
 & $Compiler "/DRelease=$release" "/DPayload=$verify" "/DOutputDir=$dist" (Join-Path $PSScriptRoot 'installer\Setup.iss')
 if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $setup)){throw 'Inno Setup compiler failed.'}
 (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash | Set-Content -LiteralPath ($setup+'.sha256') -Encoding ASCII
 Write-Host 'Graphical setup candidate created. Not a statement of full functional acceptance.'
} catch { if(Test-Path -LiteralPath $setup){Remove-Item -LiteralPath $setup -Force}; throw }
finally {if(Test-Path -LiteralPath $verify){Remove-Item -LiteralPath $verify -Recurse -Force}}
