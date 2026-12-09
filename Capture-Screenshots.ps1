# Render the actual WPF window under an isolated, empty audit data root.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Exe,[Parameter(Mandatory=$true)][string]$OutputDirectory,[ValidateSet('ru','en')][string]$Language='ru')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'AuditCleanup400.ps1')
$exePath=(Resolve-Path -LiteralPath $Exe).Path
if(Test-Path -LiteralPath $OutputDirectory){throw 'Use a new screenshot directory.'}
$id=[guid]::NewGuid().ToString('N')
$root=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-audit-'+$id)
if(Test-Path -LiteralPath $root){throw 'Audit root already exists.'}
$process=$null
try {
 $mode=if($Language -eq 'en'){'--audit-screenshots-en'}else{'--audit-screenshots'}
 $process=Start-Process -FilePath $exePath -ArgumentList @($mode,$id) -PassThru
 if(!$process.WaitForExit(120000)){ $process.Kill(); throw 'Screenshot timeout.' }
 if($process.ExitCode -ne 0){throw 'Screenshot mode failed.'}
 $result=Get-Content -LiteralPath (Join-Path $root 'ui-smoke.json') -Raw -Encoding UTF8 | ConvertFrom-Json
 if(!$result.pass -or @($result.pages).Count -ne 17 -or $result.language -cne $Language -or @($result.languageReview).Count -ne 17){throw 'Incomplete navigation report.'}
 $images=@(Get-ChildItem -LiteralPath (Join-Path $root 'screenshots') -Filter 'screen-*.png' -File)
 if($images.Count -ne 17){throw 'Incomplete screenshot set.'}
 New-Item -ItemType Directory -Path $OutputDirectory -ErrorAction Stop | Out-Null
 foreach($image in $images){Copy-Item -LiteralPath $image.FullName -Destination $OutputDirectory}
 Copy-Item -LiteralPath (Join-Path $root 'ui-smoke.json') -Destination $OutputDirectory
 $untranslated=@($result.languageReview | ForEach-Object { $_.untranslated } | Where-Object { $_ } | Sort-Object -Unique)
 if($Language -eq 'en' -and $untranslated.Count -gt 0){
   Write-Warning "English screenshot review: $($untranslated.Count) untranslated labels. Do not publish."
 }
 Write-Host "Captured 17 actual WPF client views in $Language with an empty, isolated profile; untranslated labels: $($untranslated.Count). Review images before publishing."
} finally {
 if($process -and !$process.HasExited){$process.Kill();$process.WaitForExit(10000)|Out-Null}
 if($process -and !$process.HasExited){throw 'Screenshot process still running.'}
 Remove-IsolatedAudit400 $id
}
