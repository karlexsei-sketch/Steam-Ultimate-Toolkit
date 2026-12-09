[CmdletBinding()]
param([ValidateRange(1,1440)][int]$Minutes=15,[switch]$CollectOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if($env:OS -ne 'Windows_NT'){throw 'Windows required.'}
$checklist=Join-Path $PSScriptRoot 'ACCEPTANCE_82_RU.csv'
if(!$CollectOnly){
    $targets=@(Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue)
    if($targets.Count -ne 1){throw 'Start exactly one SteamCardProfitScanner process first.'}
    $p=$targets[0];$id=$p.Id;$started=$p.StartTime
    Write-Host "Monitoring PID $id for $Minutes minutes. Close the main window to tray before starting. No account data is collected."
    $null=Read-Host 'Press Enter to begin'
    $samples=New-Object 'System.Collections.Generic.List[object]'
    $prevCpu=$null;$prevTime=$null;$failure=$null
    $csv=Join-Path $PSScriptRoot 'tray-samples.csv';$json=Join-Path $PSScriptRoot 'tray-summary.json'
    foreach($file in @($csv,$json)){if(Test-Path -LiteralPath $file){Move-Item -LiteralPath $file -Destination ($file+'.'+[guid]::NewGuid().ToString('N')+'.previous')}}
    $clock=[Diagnostics.Stopwatch]::StartNew();$duration=$Minutes*60
    function Save-Summary([string]$State){
        $summary=[ordered]@{state=$State;failure=$failure;requestedMinutes=$Minutes;elapsedSeconds=[math]::Round($clock.Elapsed.TotalSeconds,1);sampleCount=$samples.Count;scope='Main process only; tray state and restart must be checked manually.'}
        if($samples.Count -gt 0){$summary['privateDeltaMiB']=[math]::Round($samples[$samples.Count-1].privateMiB-$samples[0].privateMiB,2);$summary['peakPrivateMiB']=($samples | Measure-Object privateMiB -Maximum).Maximum;$cpuRows=@($samples | Where-Object {$null -ne $_.cpuPercent});if($cpuRows.Count){$summary['averageCpuPercent']=[math]::Round(($cpuRows | Measure-Object cpuPercent -Average).Average,2);$summary['peakCpuPercent']=($cpuRows | Measure-Object cpuPercent -Maximum).Maximum}}
        $summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 ($json+'.tmp');Move-Item -LiteralPath ($json+'.tmp') -Destination $json -Force
    }
    Write-Host "Started. Intermediate data: $csv and $json. Keep this console open until COMPLETED."
    $state='INTERRUPTED';$nextSample=0
    try {
        do {
            $elapsed=$clock.Elapsed.TotalSeconds;$remaining=[math]::Max(0,[math]::Ceiling($duration-$elapsed));$pct=[math]::Min(100,[math]::Floor(100*$elapsed/$duration))
            Write-Progress -Activity 'Tray performance test' -Status ("{0}% | remaining {1:hh\:mm\:ss}" -f $pct,[TimeSpan]::FromSeconds($remaining)) -PercentComplete $pct -SecondsRemaining $remaining
            if($elapsed -ge $nextSample -or $remaining -eq 0){
                $p=Get-Process -Id $id -ErrorAction Stop
                if($p.StartTime -ne $started){throw 'Process replaced.'}
                $now=[DateTime]::UtcNow;$cpu=$p.TotalProcessorTime.TotalSeconds;$percent=$null
                if($null -ne $prevCpu -and $now -gt $prevTime){$percent=[math]::Round(100*($cpu-$prevCpu)/(($now-$prevTime).TotalSeconds*[Environment]::ProcessorCount),2)}
                $sample=[pscustomobject]@{elapsedSeconds=[math]::Round($elapsed,1);cpuPercent=$percent;workingSetMiB=[math]::Round($p.WorkingSet64/1MB,2);privateMiB=[math]::Round($p.PrivateMemorySize64/1MB,2);threads=$p.Threads.Count;handles=$p.HandleCount}
                $sample | Export-Csv -NoTypeInformation -Append -Encoding UTF8 $csv;$samples.Add($sample);$prevCpu=$cpu;$prevTime=$now;$nextSample=$elapsed+15
                Save-Summary 'RUNNING';Write-Host ("{0}% | remaining {1:hh\:mm\:ss} | RAM {2} MiB | samples {3}" -f $pct,[TimeSpan]::FromSeconds($remaining),$sample.privateMiB,$samples.Count)
            }
            if($remaining -eq 0){$state='PASS';break}
            Start-Sleep -Seconds 1
        } while($true)
    } catch {$failure='Target process exited, was replaced or could not be measured: '+$_.Exception.GetType().Name;$state='FAIL';Write-Host $failure -ForegroundColor Red}
    finally {Write-Progress -Activity 'Tray performance test' -Completed;Save-Summary $state}
    Write-Host "COMPLETED: $state. Results: $csv ; $json. Restore the window from tray and record the result manually."

}
$files=@($checklist,(Join-Path $PSScriptRoot 'windows-offline-evidence.json'))
if($CollectOnly -and !(Test-Path (Join-Path $PSScriptRoot 'tray-summary.json'))){Write-Warning 'No tray measurement found; this archive will not contain performance evidence.'}
foreach($name in @('tray-samples.csv','tray-summary.json')){$path=Join-Path $PSScriptRoot $name;if(Test-Path -LiteralPath $path){$files+=$path}}
$zip=Join-Path $PSScriptRoot ('live-audit-results-'+[guid]::NewGuid().ToString('N')+'.zip')
Compress-Archive -LiteralPath $files -DestinationPath $zip
Write-Host "Report: $zip"
Write-Host 'Review checklist comments before sharing. No credentials, cookies, logs or app profile are included by this script.'
if(!$CollectOnly -and $state -ne 'PASS'){exit 1}
