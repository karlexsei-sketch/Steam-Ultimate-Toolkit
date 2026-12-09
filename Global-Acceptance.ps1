# One unattended run: isolated Windows audit, then read-only scenarios in existing account.
[CmdletBinding()]
param([switch]$Live,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue){throw 'Close the previous app completely (including tray), then run this command once.'}
$id=[guid]::NewGuid().ToString('N')
$out=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $PSScriptRoot ('global-results-'+$id)}
if(Test-Path -LiteralPath $out){throw 'Choose a new report directory.'}
$release=([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SteamCardProfitScanner.csproj') -Raw)).SelectSingleNode('/Project/PropertyGroup/InformationalVersion').InnerText
# Child process because Audit-Windows.ps1 exits explicitly.
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Audit-Windows.ps1') -InstallSdk -PublicServices -OutputDirectory $out -NoArchive
$offlineExit=$LASTEXITCODE
$report=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('SteamCardProfitScanner\diagnostics\global-acceptance-'+$id+'.json')
$state='NOT_REQUESTED'
if($Live -and $offlineExit -eq 0){
    $state='BLOCKED'
    $exe=Join-Path $PSScriptRoot 'bin\Release\net10.0-windows\SteamCardProfitScanner.exe'
    $app=$null
    $data=$null
    try {
        $app=Start-Process -FilePath $exe -ArgumentList @('--global-live',$id) -PassThru
        $deadline=[DateTime]::UtcNow.AddMinutes(14)
        do {
            if(Test-Path -LiteralPath $report){try{$data=Get-Content -LiteralPath $report -Raw -Encoding UTF8 | ConvertFrom-Json;if($data.completed -eq $true){$state=if($data.release -ceq $release){'COMPLETED'}else{'RELEASE_MISMATCH'};break}}catch{}}
            if($app.HasExited){$state='PROCESS_EXITED';break}
            Start-Sleep -Seconds 2
        }while([DateTime]::UtcNow -lt $deadline)
        if($state -eq 'BLOCKED'){$state='TIMEOUT'}
    }catch{$state='LAUNCH_FAILED'}
    # The app writes its final marker before exiting. Read once more after observing exit.
    if(Test-Path -LiteralPath $report){
        Copy-Item -LiteralPath $report -Destination (Join-Path $out 'authorized-readonly.json') -Force
        try{$data=Get-Content -LiteralPath (Join-Path $out 'authorized-readonly.json') -Raw -Encoding UTF8 | ConvertFrom-Json;if($data.completed -eq $true){$state=if($data.release -ceq $release){'COMPLETED'}else{'RELEASE_MISMATCH'}}}catch{}
    }
    # A final marker precedes shutdown. Do not start another build while this process holds the account profile.
    if($app){
        try{if(!$app.HasExited -and !$app.WaitForExit(30000)){ $state='PROCESS_STILL_RUNNING' }}finally{$app.Dispose()}
    }
}
if(!(Test-Path -LiteralPath $out)){New-Item -ItemType Directory -Path $out | Out-Null}
$coverageState='NOT_TESTED'
$coverage=Join-Path $out 'requirements-82.json'
$node=Get-Command node.exe -ErrorAction SilentlyContinue
if(!$node){$node=Get-Command node -ErrorAction SilentlyContinue}
if($node){
    & $node.Source (Join-Path $PSScriptRoot 'GlobalCoverage400.js') $out
    if($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $coverage)){$coverageState='COMPLETED'}
}
# A successfully executed audit and a fully accepted release are distinct.
@{release=$release;isolatedExit=$offlineExit;authorizedState=$state;coverageState=$coverageState;all82Accepted=$false;releaseDecision='NOT_ACCEPTED'} | ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $out 'global-summary.json')
& (Join-Path $PSScriptRoot 'Export-SafeReport.ps1') -ReportDirectory $out
if($offlineExit -ne 0){exit 1}
if($Live -and $state -ne 'COMPLETED'){exit 1}
if($Live -and @($data.results|Where-Object {$_.State -in @('FAIL','BLOCKED','SKIPPED')}).Count){exit 1}
if($coverageState -ne 'COMPLETED'){exit 1}
# 2 = audit executed, candidate not fully accepted (not a build failure).
exit 2
