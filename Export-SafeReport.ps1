[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$ReportDirectory)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($ReportDirectory)
$node=Get-Command node.exe -ErrorAction SilentlyContinue
if(!$node){$node=Get-Command node -ErrorAction SilentlyContinue}
if(!$node){throw 'Node.js required for safe export. Raw reports remain local; no archive generated.'}
$stage=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-share-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try{
    & $node.Source (Join-Path $PSScriptRoot 'SafeReport400.js') $root (Join-Path $stage 'safe-report.json')
    if($LASTEXITCODE -ne 0){throw 'Safe export failed; no raw logs exported.'}
    $zip=$root+'.zip'
    if(Test-Path -LiteralPath $zip){$zip=$root+'-safe.zip'}
    Compress-Archive -LiteralPath (Join-Path $stage 'safe-report.json') -DestinationPath $zip -ErrorAction Stop
    Write-Host "Shareable report: $zip (status-only, raw logs remain local)"
}finally{Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue}
