$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ReleaseManifest390.ps1')
$root=Join-Path ([IO.Path]::GetTempPath()) ('scps-manifest390-'+[guid]::NewGuid().ToString('N'))
$app=Join-Path $root 'app'
$manifest=Join-Path $root 'manifest.json'
function Must-Reject([scriptblock]$Action){
  $failed=$false
  try { $null=& $Action } catch { $failed=$true }
  if(-not $failed){throw 'Expected integrity rejection.'}
}
try {
  New-Item -ItemType Directory -Path (Join-Path $app 'nested') -Force | Out-Null
  Set-Content -LiteralPath (Join-Path $app 'SteamCardProfitScanner.exe') -Value 'fixture' -Encoding ASCII
  $dep=Join-Path $app 'nested\dep.dll'
  Set-Content -LiteralPath $dep -Value 'data' -Encoding ASCII
  New-ReleaseManifest390 $app '3.9.0-RC1' $manifest
  if((Test-ReleaseManifest390 $app $manifest) -cne '3.9.0-RC1'){throw 'Roundtrip failed.'}
  Set-Content -LiteralPath $dep -Value 'evil' -Encoding ASCII
  Must-Reject { Test-ReleaseManifest390 $app $manifest }
  Set-Content -LiteralPath $dep -Value 'data' -Encoding ASCII
  $extra=Join-Path $app 'unexpected.dll'
  Set-Content -LiteralPath $extra -Value 'extra'
  Must-Reject { Test-ReleaseManifest390 $app $manifest }
  Remove-Item -LiteralPath $extra
  Remove-Item -LiteralPath $dep
  Must-Reject { Test-ReleaseManifest390 $app $manifest }
  Set-Content -LiteralPath $dep -Value 'data' -Encoding ASCII
  $data=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
  $data.files+=@($data.files[0])
  $data | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifest -Encoding UTF8
  Must-Reject { Test-ReleaseManifest390 $app $manifest }
  Write-Host 'PASS: release integrity roundtrip, modified, extra, missing, duplicate.'
} finally { if(Test-Path -LiteralPath $root){Remove-Item -LiteralPath $root -Recurse -Force} }
