# Run in a disposable Windows user profile or VM; no Steam account or payments required.
[CmdletBinding()]
param([string]$Exe=(Join-Path $PSScriptRoot 'app\SteamCardProfitScanner.exe'),[ValidateRange(1,1440)][int]$TrayMinutes=60)
$ErrorActionPreference='Stop'
if (-not(Test-Path $Exe)) { throw 'Build or publish the application first.' }
if(Get-Process -Name SteamCardProfitScanner -ErrorAction SilentlyContinue) { throw 'Close all scanner processes before QA.' }
$testFile=Join-Path $env:TEMP 'SteamCardProfitScanner-selftest.txt'
Remove-Item $testFile -ErrorAction SilentlyContinue
$t=Start-Process $Exe -ArgumentList '--self-test' -PassThru
if (!$t.WaitForExit(120000)) { $t.Kill(); throw 'Offline test timed out.' }
if($t.ExitCode -ne 0 -or -not(Test-Path $testFile) -or -not((Get-Content $testFile -Raw).StartsWith('PASS:'))) { throw 'Offline tests failed.' }
Write-Host (Get-Content $testFile -Raw)
$p=Start-Process $Exe -PassThru
$deadline=(Get-Date).AddSeconds(60)
do { Start-Sleep -Milliseconds 500;$p.Refresh();if($p.HasExited){throw 'Application exited during startup.'} } while($p.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline)
if($p.MainWindowHandle -eq 0){throw 'Main window not found.'}
Write-Host 'Main window opened. Review the manual checklist in ACCEPTANCE_RESULTS_V390.csv.'
Read-Host 'After checking non-destructive UI, press Enter to close via X (tray test)'
$p.Refresh();if($p.HasExited -or -not $p.CloseMainWindow()){throw 'Could not close main window.'}
Start-Sleep -Seconds 3;$p.Refresh();if($p.HasExited){throw 'Tray close exited the process.'}
$file=Join-Path $env:TEMP ('SCPS-QA-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.csv')
$rows=@()
$prevCpu=$null;$prevTime=$null
for($i=0;$i -le $TrayMinutes;$i++) {
 $p.Refresh();if($p.HasExited){throw 'Unexpected exit during tray soak.'}
 $now=[DateTime]::UtcNow;$cpu=$p.TotalProcessorTime.TotalSeconds;$percent=$null;if($null -ne $prevCpu -and $now -gt $prevTime){$percent=[math]::Round(100*($cpu-$prevCpu)/(($now-$prevTime).TotalSeconds*[Environment]::ProcessorCount),2)};$prevCpu=$cpu;$prevTime=$now
 $r=[pscustomobject]@{Utc=$now.ToString('o');Minute=$i;CpuPercent=$percent;WorkingSetMiB=[math]::Round($p.WorkingSet64/1MB,2);PrivateMiB=[math]::Round($p.PrivateMemorySize64/1MB,2);Threads=$p.Threads.Count;Handles=$p.HandleCount}
 $r | Export-Csv -NoTypeInformation -Append $file;$rows+=$r
 if($i -lt $TrayMinutes){for($sec=0;$sec -lt 60;$sec++){$left=($TrayMinutes-$i)*60-$sec;Write-Progress -Activity 'Tray soak' -Status "Remaining ${left}s" -SecondsRemaining $left -PercentComplete ([math]::Floor(100*(1-$left/($TrayMinutes*60))));Start-Sleep -Seconds 1}}
}
Write-Progress -Activity 'Tray soak' -Completed
$first=$rows[0];$last=$rows[-1];Write-Host "Tray process survived $TrayMinutes minutes. Private memory delta: $([math]::Round($last.PrivateMiB-$first.PrivateMiB,2)) MiB. This is not proof of no memory leak."
Write-Host "Measurements: $file. Reopen from tray, then choose Exit and verify all worker processes terminate."
