# Run on Windows. No Steam login, transactions or personal browser profile are used by this automatic audit.
[CmdletBinding()]
param([switch]$InstallSdk,[string]$OutputDirectory,[switch]$PublicServices,[switch]$OfflineOnly,[switch]$TraySoak,[switch]$NoArchive)
if ($OfflineOnly -and $TraySoak) { throw "TraySoak requires full audit." }
if ($PublicServices -and $OfflineOnly) { throw "Choose full or offline audit, not both." }
$fullAudit = !$OfflineOnly
$ErrorActionPreference='Stop'
# Avoid locale-dependent native output in diagnostic logs.
$env:DOTNET_CLI_UI_LANGUAGE='en-US'
[Console]::OutputEncoding=[System.Text.UTF8Encoding]::new($false)
$OutputEncoding=[Console]::OutputEncoding
Set-Location $PSScriptRoot
. (Join-Path $PSScriptRoot 'AuditCleanup400.ps1')
if ($env:OS -ne 'Windows_NT') { throw 'Windows is required for WPF audit.' }
if (!$OutputDirectory) { $OutputDirectory=Join-Path $PSScriptRoot ('audit-results-'+[guid]::NewGuid().ToString('N')) }
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path $OutputDirectory) { throw 'Choose a new output directory.' }
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
$rows=New-Object 'System.Collections.Generic.List[object]'
$projectXml=[xml](Get-Content (Join-Path $PSScriptRoot 'SteamCardProfitScanner.csproj') -Raw)
$offlineNames=@(Select-String -Path (Join-Path $PSScriptRoot 'SelfTests.cs') -Pattern '^\s*Check\("([^"]+)"' | ForEach-Object {$_.Matches[0].Groups[1].Value})
$offlineExpected=$offlineNames.Count
$version=$projectXml.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
$release=$projectXml.SelectSingleNode('/Project/PropertyGroup/InformationalVersion').InnerText
$required=@('--audit-offline','--audit-sqlite','--audit-ui','--audit-webview','release-integrity')
if($fullAudit){$required+=@('--audit-tray','--audit-public')}
if($TraySoak){$required+=@('--audit-tray-soak')}
$manifest=[ordered]@{version=[string]$version;release=[string]$release;mode=$(if($fullAudit){'full'}else{'offline'});started=[DateTime]::UtcNow.ToString('o');completed=$false;required=$required}
function Save-Manifest { $manifest | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $OutputDirectory 'audit-manifest.json') -Encoding UTF8 }
Save-Manifest
Write-Host "Audit v$version mode: $($manifest.mode)"
function Add-Result($Name,$State,$Details) { $rows.Add([pscustomobject]@{name=$Name;state=$State;details=$Details}); Write-Host "[$State] $Name : $Details"; $rows | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $OutputDirectory 'results.json') -Encoding UTF8 }
function Invoke-Logged($Name,$Command,$Arguments) {
    Write-Host "Starting: $Name (duration depends on environment)"
    try {
        & $Command @Arguments 2>&1 | Out-File -FilePath (Join-Path $OutputDirectory ($Name+'.log')) -Encoding utf8
        if ($LASTEXITCODE -ne 0) { throw "$Command exit code $LASTEXITCODE" }
        Add-Result $Name 'PASS' 'Exit code 0'; return $true
    } catch { Add-Result $Name 'FAIL' $_.Exception.Message; return $false }
}
function Has-Sdk { $cmd=Get-Command dotnet -ErrorAction SilentlyContinue; if (!$cmd) { return $false }; return [bool]((& dotnet --list-sdks) -match '^10\.') }
# A progress read must allow the app to atomically replace its checkpoint.
function Read-SharedAuditJson($Path) {
    $share=[IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::Read,$share)
    try { $reader=[IO.StreamReader]::new($stream,[Text.Encoding]::UTF8,$true);try { return ($reader.ReadToEnd() | ConvertFrom-Json) } finally { $reader.Dispose() } } finally { $stream.Dispose() }
}
function Run-AppAudit($Exe,$Mode,$Marker,$TimeoutSeconds) {
    $id=[guid]::NewGuid().ToString('N');$root=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-audit-'+$id)
    if(Test-Path -LiteralPath $root){Add-Result $Mode 'FAIL' 'Audit root already exists.';return}
    $p=$null
    try {
        $p=Start-Process -FilePath $Exe -ArgumentList @($Mode,$id) -PassThru
        $clock=[Diagnostics.Stopwatch]::StartNew()
        Write-Host "Starting: $Mode (timeout ${TimeoutSeconds}s)"
        while(!$p.WaitForExit(1000)) {
            $left=[math]::Max(0,[math]::Ceiling($TimeoutSeconds-$clock.Elapsed.TotalSeconds));$percent=[math]::Min(99,[math]::Floor(100*$clock.Elapsed.TotalSeconds/$TimeoutSeconds))
            $progressText="Timeout in ${left}s (not an estimate of test progress)"
            if($Mode -eq '--audit-offline') {
                $partial=Join-Path $root 'offline-groups.json'
                if(Test-Path -LiteralPath $partial){try{$probe=Read-SharedAuditJson $partial;$count=@($probe).Count;$failed=@($probe | Where-Object {!$_.pass}).Count;$percent=[math]::Min(100,[math]::Floor(100*$count/[math]::Max(1,$offlineExpected)));$progressText="$count/$offlineExpected groups; errors: $failed; timeout in ${left}s"}catch{}}
            }
            if($Mode -eq '--audit-tray') {
                $partial=Join-Path $root ($Marker -replace '\.json$','-progress.json')
                if(Test-Path -LiteralPath $partial){try{$probe=Read-SharedAuditJson $partial;$count=[int]$probe.count;$percent=[math]::Min(100,[math]::Floor(100*[math]::Max(0,$count-1)/24));$sampleLeft=120;if($count -gt 0){$sampleLeft=[math]::Max(0,120-[math]::Floor($probe.seconds))};$progressText="$count/25 samples; up to ${sampleLeft}s of sampling; timeout in ${left}s"}catch{}}
            }
            if($Mode -eq '--audit-tray-soak') {
                $partial=Join-Path $root ($Marker -replace '\.json$','-progress.json')
                if(Test-Path -LiteralPath $partial){try{$probe=Read-SharedAuditJson $partial;$count=[int]$probe.count;$percent=[math]::Min(100,[math]::Floor(100*[math]::Max(0,$count-1)/180));$progressText="$count/181 samples; timeout in ${left}s"}catch{}}
            }
            if($Mode -eq '--audit-public') {
                $partial=Join-Path $root $Marker
                if(Test-Path -LiteralPath $partial){try{$probe=Read-SharedAuditJson $partial;$count=@($probe.checks).Count;$percent=[math]::Min(100,[math]::Floor(100*$count/13));$progressText="$count/13 checks; timeout in ${left}s"}catch{}}
            }
            Write-Progress -Activity $Mode -Status $progressText -PercentComplete $percent -SecondsRemaining $left
            if($left -le 0){Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue;throw 'Audit timed out.'}
        }
        Write-Progress -Activity $Mode -Completed
        $file=Join-Path $root $Marker
        if (!(Test-Path $file)) { throw "No result marker. Exit code $($p.ExitCode)" }
        Copy-Item $file (Join-Path $OutputDirectory $Marker)
        if($Mode -ne '--audit-offline'){
            $markerData=Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json
            if([string]$markerData.version -ne [string]$version){throw 'Result marker version mismatch.'}
        }else{
            $groups=Join-Path $root 'offline-groups.json'
            $offlineRows=@()
            if (Test-Path -LiteralPath $groups) {
                Copy-Item -LiteralPath $groups -Destination (Join-Path $OutputDirectory 'offline-groups.json') -Force
                $offlineRows=@(Read-SharedAuditJson $groups)
            }
            $firstLine=(Get-Content -LiteralPath $file -Encoding UTF8 -TotalCount 1)
            $failed=@($offlineRows | Where-Object {$_.pass -is [bool] -and !$_.pass}).Count
            if($p.ExitCode -ne 0){
                $kind='UNCLASSIFIED'
                if($firstLine -match '^FAIL: (IOException|UnauthorizedAccessException|InvalidOperationException|InvalidDataException|JsonException|TimeoutException|Win32Exception):'){$kind=$Matches[1]}
                throw "Offline self-test exited $($p.ExitCode); groups $($offlineRows.Count)/$offlineExpected; failed $failed; category $kind."
            }
            $pattern='^PASS: '+$offlineExpected+'/'+$offlineExpected+' offline groups v'+[regex]::Escape([string]$version)+'
        if($Mode -in @('--audit-tray','--audit-tray-soak') -and [string]$markerData.release -ne $release){throw 'Release tray marker mismatch.'}
        if ($p.ExitCode -ne 0) {
            if($Mode -in @('--audit-tray','--audit-tray-soak')){throw "Application exit code $($p.ExitCode); $($markerData.error)"}
            throw "Application exit code $($p.ExitCode)"
        }
        if ($Mode -eq '--audit-ui') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass -or @($m.pages).Count -ne 17) { throw 'Navigation/tray marker failed.' } }
        elseif ($Mode -eq '--audit-tray') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass -or !$m.completed -or @($m.samples).Count -ne 25 -or $m.expectedSamples -ne 25 -or $m.expectedSeconds -ne 120 -or $null -eq $m.first30Seconds -or $null -eq $m.remaining90Seconds -or $null -eq $m.overall) { throw 'Tray sample incomplete.' }; if (@($m.treeSamples).Count -ne 25 -or $m.treePeakProcessCount -lt 1 -or @($m.memorySamples).Count -ne $m.expectedSamples) { throw 'Tree sample incomplete.' } }
        elseif ($Mode -eq '--audit-tray-soak') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass -or !$m.completed -or @($m.samples).Count -ne 181 -or $m.expectedSamples -ne 181 -or $m.expectedSeconds -ne 900 -or $null -eq $m.overall -or $m.overall.ElapsedSeconds -lt 899 -or $null -eq $m.privateDeltaBytes) { throw 'Soak sample incomplete.' }; if (@($m.treeSamples).Count -ne 181 -or $m.treePeakProcessCount -lt 1 -or @($m.memorySamples).Count -ne $m.expectedSamples) { throw 'Tree sample incomplete.' } }
        elseif ($Mode -in @('--audit-webview','--audit-sqlite')) { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass) { throw 'Smoke marker failed.' } }
        elseif ($Mode -eq '--audit-public') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.completed -or @($m.checks).Count -ne 13 -or @($m.checks | Group-Object Source).Count -ne 13 -or @($m.checks | Where-Object {$_.State -notin @('PASS','PARTIAL','BLOCKED')}).Count -gt 0) { throw 'Public audit marker incomplete or invalid.' }; Add-Result $Mode 'INFO' ("Public probes completed: "+@($m.checks | Where-Object {$_.State -eq 'PASS'}).Count+"/13 PASS; "+@($m.checks | Where-Object {$_.State -eq 'PARTIAL'}).Count+" PARTIAL; "+@($m.checks | Where-Object {$_.State -eq 'BLOCKED'}).Count+" BLOCKED. See public-services.json.");return }
        elseif (!(Get-Content $file -Raw -Encoding UTF8).StartsWith('PASS:')) { throw 'Offline regression marker failed.' }
        Add-Result $Mode 'PASS' $Marker
    } catch { Add-Result $Mode 'FAIL' $_.Exception.Message }
    finally {
        try {
            if($p -and !$p.HasExited){$p.Kill();$p.WaitForExit(10000) | Out-Null}
            if($p -and !$p.HasExited){throw 'Audit process still running.'}
            if(Test-Path -LiteralPath $root){
                if($Mode -eq '--audit-offline'){
                    $partial=Join-Path $root 'offline-groups.json'
                    if(Test-Path -LiteralPath $partial){Copy-Item -LiteralPath $partial -Destination (Join-Path $OutputDirectory 'offline-groups.json') -Force}
                }
                if($Mode -in @('--audit-public','--audit-tray','--audit-tray-soak')){
                    foreach($n in @('public-services.json','public-services-error.json','tray-smoke.json','tray-soak.json','tray-smoke-lifecycle.jsonl','tray-soak-lifecycle.jsonl','tray-smoke-samples.jsonl','tray-soak-samples.jsonl','tray-smoke-progress.json','tray-soak-progress.json')){
                        $partial=Join-Path $root $n
                        if(Test-Path -LiteralPath $partial){Copy-Item -LiteralPath $partial -Destination (Join-Path $OutputDirectory $n) -Force -ErrorAction SilentlyContinue}
                    }
                }
                Remove-IsolatedAudit400 $id
                Write-Host "Isolated audit data removed."
            }
        } catch { Add-Result ($Mode+'-cleanup') 'FAIL' $_.Exception.Message }
    }
}
try {
    if (!(Has-Sdk) -and $InstallSdk) {
        if (Get-Command winget -ErrorAction SilentlyContinue) {
            $installed=Invoke-Logged 'sdk-install' 'winget' @('install','--id','Microsoft.DotNet.SDK.10','--exact','--source','winget','--accept-package-agreements','--accept-source-agreements')
            $env:Path=(Join-Path $env:ProgramFiles 'dotnet')+';'+$env:Path
        }
    }
    if (!(Has-Sdk)) { Add-Result 'sdk' 'BLOCKED' 'Install .NET 10 SDK or run with -InstallSdk.' }
    else {
        Add-Result 'sdk' 'PASS' '10.x SDK found'
        $null=Invoke-Logged 'dotnet-info' 'dotnet' @('--info')
        if (Invoke-Logged 'restore' 'dotnet' @('restore','SteamCardProfitScanner.csproj')) {
            if (Invoke-Logged 'build' 'dotnet' @('build','SteamCardProfitScanner.csproj','-c','Release','--no-restore')) {
                $exe=Join-Path $PSScriptRoot 'bin\Release\net10.0-windows\SteamCardProfitScanner.exe'
                Run-AppAudit $exe '--audit-offline' 'selftest.txt' 180
                Run-AppAudit $exe '--audit-sqlite' 'sqlite-smoke.json' 60
                Run-AppAudit $exe '--audit-ui' 'ui-smoke.json' 90
                Run-AppAudit $exe '--audit-webview' 'webview-smoke.json' 90
                if($fullAudit){Run-AppAudit $exe '--audit-tray' 'tray-smoke.json' 180;Run-AppAudit $exe '--audit-public' 'public-services.json' 420}
                if($TraySoak){Run-AppAudit $exe '--audit-tray-soak' 'tray-soak.json' 1020}
            } else { Add-Result 'app-audit' 'BLOCKED' 'Build failed.' }
        } else { Add-Result 'app-audit' 'BLOCKED' 'Restore failed.' }
    }
    try {
        & (Join-Path $PSScriptRoot 'Test-ReleaseManifest390.ps1') *>&1 | Out-File -FilePath (Join-Path $OutputDirectory 'release-integrity.log') -Encoding utf8
        Add-Result 'release-integrity' 'PASS' 'Synthetic release manifest checks.'
    } catch { Add-Result 'release-integrity' 'FAIL' $_.Exception.Message }
    if (Get-Command node -ErrorAction SilentlyContinue) {
        $files=@(Get-ChildItem tests -Filter '*.test.js' | ForEach-Object FullName)
        if ($files.Count) { $null=Invoke-Logged 'dom' 'node' (@('--test')+$files) } else { Add-Result 'dom' 'FAIL' 'No fixtures' }
    } else { Add-Result 'dom' 'BLOCKED' 'Node.js not found.' }
    # SQLite is exercised by the actual .NET provider above; Python is not required.
} catch { Add-Result 'audit-runner' 'FAIL' $_.Exception.Message }
finally {
    # Missing stages must never be mistaken for a complete full audit.
    foreach($stage in $required){if(@($rows | Where-Object {$_.name -eq $stage}).Count -eq 0){Add-Result $stage 'BLOCKED' 'Required stage did not run.'}}
    if(!$fullAudit){Add-Result '--audit-tray' 'SKIPPED' 'Explicit offline-only mode.';Add-Result '--audit-public' 'SKIPPED' 'Explicit offline-only mode.'}
    $manifest['completed']=(@($rows | Where-Object {$_.state -in @('FAIL','BLOCKED')}).Count -eq 0)
    $manifest['publicResultsAreNotAcceptance']=$true
    $manifest['finished']=[DateTime]::UtcNow.ToString('o')
    Save-Manifest
    Add-Result 'live-steam' 'MANUAL' 'Requires owner account and approved read-only operations.'
    Add-Result 'live-stores-discord' 'MANUAL' 'Public probes do not verify activation, personal offers or Discord.'
    Add-Result 'tray-soak' 'MANUAL' 'Loaded-account soak still requires manual verification; tree CPU is an observed lower bound.'
    $rows | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $OutputDirectory 'results.json') -Encoding UTF8
    $rows | Format-Table -AutoSize | Out-Host
    if(!$NoArchive){
        & (Join-Path $PSScriptRoot 'Export-SafeReport.ps1') -ReportDirectory $OutputDirectory
    }
}
if (@($rows | Where-Object {$_.state -in @('FAIL','BLOCKED')}).Count) { exit 1 }
exit 0

            if($firstLine -notmatch $pattern){throw 'Offline completion marker missing or version/count mismatch.'}
            if($offlineExpected -le 0 -or $offlineRows.Count -ne $offlineExpected -or @($offlineRows | Group-Object name).Count -ne $offlineExpected -or @($offlineRows | Where-Object {$_.pass -isnot [bool] -or !$_.pass -or $_.name -cnotin $offlineNames}).Count -ne 0){throw 'Offline group evidence missing, duplicated or failed.'}
        }
        if($Mode -in @('--audit-tray','--audit-tray-soak') -and [string]$markerData.release -ne $release){throw 'Release tray marker mismatch.'}
        if ($p.ExitCode -ne 0) {
            if($Mode -in @('--audit-tray','--audit-tray-soak')){throw "Application exit code $($p.ExitCode); $($markerData.error)"}
            throw "Application exit code $($p.ExitCode)"
        }
        if ($Mode -eq '--audit-ui') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass -or @($m.pages).Count -ne 17) { throw 'Navigation/tray marker failed.' } }
        elseif ($Mode -eq '--audit-tray') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass -or !$m.completed -or @($m.samples).Count -ne 25 -or $m.expectedSamples -ne 25 -or $m.expectedSeconds -ne 120 -or $null -eq $m.first30Seconds -or $null -eq $m.remaining90Seconds -or $null -eq $m.overall) { throw 'Tray sample incomplete.' }; if (@($m.treeSamples).Count -ne 25 -or $m.treePeakProcessCount -lt 1 -or @($m.memorySamples).Count -ne $m.expectedSamples) { throw 'Tree sample incomplete.' } }
        elseif ($Mode -eq '--audit-tray-soak') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass -or !$m.completed -or @($m.samples).Count -ne 181 -or $m.expectedSamples -ne 181 -or $m.expectedSeconds -ne 900 -or $null -eq $m.overall -or $m.overall.ElapsedSeconds -lt 899 -or $null -eq $m.privateDeltaBytes) { throw 'Soak sample incomplete.' }; if (@($m.treeSamples).Count -ne 181 -or $m.treePeakProcessCount -lt 1 -or @($m.memorySamples).Count -ne $m.expectedSamples) { throw 'Tree sample incomplete.' } }
        elseif ($Mode -in @('--audit-webview','--audit-sqlite')) { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.pass) { throw 'Smoke marker failed.' } }
        elseif ($Mode -eq '--audit-public') { $m=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json; if (!$m.completed -or @($m.checks).Count -ne 13 -or @($m.checks | Group-Object Source).Count -ne 13 -or @($m.checks | Where-Object {$_.State -notin @('PASS','PARTIAL','BLOCKED')}).Count -gt 0) { throw 'Public audit marker incomplete or invalid.' }; Add-Result $Mode 'INFO' ("Public probes completed: "+@($m.checks | Where-Object {$_.State -eq 'PASS'}).Count+"/13 PASS; "+@($m.checks | Where-Object {$_.State -eq 'PARTIAL'}).Count+" PARTIAL; "+@($m.checks | Where-Object {$_.State -eq 'BLOCKED'}).Count+" BLOCKED. See public-services.json.");return }
        elseif (!(Get-Content $file -Raw -Encoding UTF8).StartsWith('PASS:')) { throw 'Offline regression marker failed.' }
        Add-Result $Mode 'PASS' $Marker
    } catch { Add-Result $Mode 'FAIL' $_.Exception.Message }
    finally {
        try {
            if($p -and !$p.HasExited){$p.Kill();$p.WaitForExit(10000) | Out-Null}
            if($p -and !$p.HasExited){throw 'Audit process still running.'}
            if(Test-Path -LiteralPath $root){
                if($Mode -in @('--audit-public','--audit-tray','--audit-tray-soak')){
                    foreach($n in @('public-services.json','public-services-error.json','tray-smoke.json','tray-soak.json','tray-smoke-lifecycle.jsonl','tray-soak-lifecycle.jsonl','tray-smoke-samples.jsonl','tray-soak-samples.jsonl','tray-smoke-progress.json','tray-soak-progress.json')){
                        $partial=Join-Path $root $n
                        if(Test-Path -LiteralPath $partial){Copy-Item -LiteralPath $partial -Destination (Join-Path $OutputDirectory $n) -Force -ErrorAction SilentlyContinue}
                    }
                }
                Remove-IsolatedAudit400 $id
                Write-Host "Isolated audit data removed."
            }
        } catch { Add-Result ($Mode+'-cleanup') 'FAIL' $_.Exception.Message }
    }
}
try {
    if (!(Has-Sdk) -and $InstallSdk) {
        if (Get-Command winget -ErrorAction SilentlyContinue) {
            $installed=Invoke-Logged 'sdk-install' 'winget' @('install','--id','Microsoft.DotNet.SDK.10','--exact','--source','winget','--accept-package-agreements','--accept-source-agreements')
            $env:Path=(Join-Path $env:ProgramFiles 'dotnet')+';'+$env:Path
        }
    }
    if (!(Has-Sdk)) { Add-Result 'sdk' 'BLOCKED' 'Install .NET 10 SDK or run with -InstallSdk.' }
    else {
        Add-Result 'sdk' 'PASS' '10.x SDK found'
        $null=Invoke-Logged 'dotnet-info' 'dotnet' @('--info')
        if (Invoke-Logged 'restore' 'dotnet' @('restore','SteamCardProfitScanner.csproj')) {
            if (Invoke-Logged 'build' 'dotnet' @('build','SteamCardProfitScanner.csproj','-c','Release','--no-restore')) {
                $exe=Join-Path $PSScriptRoot 'bin\Release\net10.0-windows\SteamCardProfitScanner.exe'
                Run-AppAudit $exe '--audit-offline' 'selftest.txt' 180
                Run-AppAudit $exe '--audit-sqlite' 'sqlite-smoke.json' 60
                Run-AppAudit $exe '--audit-ui' 'ui-smoke.json' 90
                Run-AppAudit $exe '--audit-webview' 'webview-smoke.json' 90
                if($fullAudit){Run-AppAudit $exe '--audit-tray' 'tray-smoke.json' 180;Run-AppAudit $exe '--audit-public' 'public-services.json' 420}
                if($TraySoak){Run-AppAudit $exe '--audit-tray-soak' 'tray-soak.json' 1020}
            } else { Add-Result 'app-audit' 'BLOCKED' 'Build failed.' }
        } else { Add-Result 'app-audit' 'BLOCKED' 'Restore failed.' }
    }
    try {
        & (Join-Path $PSScriptRoot 'Test-ReleaseManifest390.ps1') *>&1 | Out-File -FilePath (Join-Path $OutputDirectory 'release-integrity.log') -Encoding utf8
        Add-Result 'release-integrity' 'PASS' 'Synthetic release manifest checks.'
    } catch { Add-Result 'release-integrity' 'FAIL' $_.Exception.Message }
    if (Get-Command node -ErrorAction SilentlyContinue) {
        $files=@(Get-ChildItem tests -Filter '*.test.js' | ForEach-Object FullName)
        if ($files.Count) { $null=Invoke-Logged 'dom' 'node' (@('--test')+$files) } else { Add-Result 'dom' 'FAIL' 'No fixtures' }
    } else { Add-Result 'dom' 'BLOCKED' 'Node.js not found.' }
    # SQLite is exercised by the actual .NET provider above; Python is not required.
} catch { Add-Result 'audit-runner' 'FAIL' $_.Exception.Message }
finally {
    # Missing stages must never be mistaken for a complete full audit.
    foreach($stage in $required){if(@($rows | Where-Object {$_.name -eq $stage}).Count -eq 0){Add-Result $stage 'BLOCKED' 'Required stage did not run.'}}
    if(!$fullAudit){Add-Result '--audit-tray' 'SKIPPED' 'Explicit offline-only mode.';Add-Result '--audit-public' 'SKIPPED' 'Explicit offline-only mode.'}
    $manifest['completed']=(@($rows | Where-Object {$_.state -in @('FAIL','BLOCKED')}).Count -eq 0)
    $manifest['publicResultsAreNotAcceptance']=$true
    $manifest['finished']=[DateTime]::UtcNow.ToString('o')
    Save-Manifest
    Add-Result 'live-steam' 'MANUAL' 'Requires owner account and approved read-only operations.'
    Add-Result 'live-stores-discord' 'MANUAL' 'Public probes do not verify activation, personal offers or Discord.'
    Add-Result 'tray-soak' 'MANUAL' 'Loaded-account soak still requires manual verification; tree CPU is an observed lower bound.'
    $rows | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $OutputDirectory 'results.json') -Encoding UTF8
    $rows | Format-Table -AutoSize | Out-Host
    if(!$NoArchive){
        & (Join-Path $PSScriptRoot 'Export-SafeReport.ps1') -ReportDirectory $OutputDirectory
    }
}
if (@($rows | Where-Object {$_.state -in @('FAIL','BLOCKED')}).Count) { exit 1 }
exit 0
