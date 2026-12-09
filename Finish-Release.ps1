# Unattended verification and candidate build. Never installs, signs, uploads, or deletes user data.
[CmdletBinding()]
param([switch]$NoAccount)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if($env:OS -ne 'Windows_NT'){throw 'Windows is required.'}
if(Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue){throw 'Exit Steam Ultimate Toolkit completely using its tray menu, then start this file again.'}
if(!(Get-Command dotnet -ErrorAction SilentlyContinue)){throw '.NET 10 SDK is required.'}
if(!(Get-Command node -ErrorAction SilentlyContinue)){throw 'Node.js is required for the privacy and acceptance gates.'}
$report=Join-Path $PSScriptRoot ('global-results-'+[guid]::NewGuid().ToString('N'))
$release=([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SteamCardProfitScanner.csproj') -Raw)).SelectSingleNode('/Project/PropertyGroup/InformationalVersion').InnerText
$target=Join-Path $PSScriptRoot "dist\SteamCardProfitScanner-v$release-win-x64.zip"
# Run every stage in a child process because the audit scripts use explicit exit codes.
if($NoAccount){
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Global-Acceptance.ps1') -OutputDirectory $report
}else{
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Global-Acceptance.ps1') -Live -OutputDirectory $report
}
$auditExit=$LASTEXITCODE
Write-Host "Audit exit: $auditExit (2 means executed but not accepted)."
if(Test-Path -LiteralPath ($report+'.zip')){Write-Host ('Sanitized report: '+$report+'.zip')}
if($auditExit -ne 2){throw 'Verification failed or did not finish. See sanitized report. No new candidate will be built.'}
if(Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue){throw 'Audit process still running; publication blocked.'}
if(Test-Path -LiteralPath $target){throw 'Candidate archive already exists. Use a fresh source folder; existing files were not overwritten.'}
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Build-Release.ps1')
$buildExit=$LASTEXITCODE
if($buildExit -ne 0 -or !(Test-Path -LiteralPath $target) -or !(Test-Path -LiteralPath ($target+'.sha256'))){throw 'Candidate build failed or no verified archive was created.'}
Write-Host ('Verified binary candidate: '+$target)
Write-Host 'NOT ACCEPTED FOR PUBLIC RELEASE. Full acceptance and a trusted publisher channel are still required.'
# A candidate exists; this deliberately does not return public-release success.
exit 2
