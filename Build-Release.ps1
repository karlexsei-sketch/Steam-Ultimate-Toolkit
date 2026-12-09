# Build on Windows with .NET 10 SDK. Creates self-contained x64 distribution, not a single-file executable.
[CmdletBinding()]
param([ValidateSet('win-x64')][string]$Runtime='win-x64')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install .NET 10 SDK first: https://dotnet.microsoft.com/download/dotnet/10.0' }
if (-not ((dotnet --list-sdks) -match '^10\.')) { throw '.NET 10 SDK is required.' }
. (Join-Path $PSScriptRoot 'ReleaseManifest390.ps1')
. (Join-Path $PSScriptRoot 'ReleasePrivacy400.ps1')
. (Join-Path $PSScriptRoot 'AuditCleanup400.ps1')
$project=([xml](Get-Content .\SteamCardProfitScanner.csproj -Raw)).Project.PropertyGroup
$version=[string]$project.Version
$release=[string]$project.InformationalVersion
if ($release -cnotmatch ('^'+[regex]::Escape($version)+'(?:-RC[1-9]\d*)?$')) { throw 'Invalid release identifier.' }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid project version.' }
$out=Join-Path $PSScriptRoot "dist\SteamCardProfitScanner-v$release-$Runtime"
$node=Get-Command node.exe -ErrorAction SilentlyContinue
if(!$node){$node=Get-Command node -ErrorAction Stop}
foreach($privacyTest in 'privacy-gate400.test.js','privacy-provenance406.test.js','privacy-signed407.test.js'){
    & $node.Source (Join-Path $PSScriptRoot ('tests\'+$privacyTest))
    if($LASTEXITCODE -ne 0){throw 'Privacy verifier self-test failed. Do not distribute.'}
}
$gate=Join-Path $PSScriptRoot 'Verify-OfflineEvidence405.js'
& $node.Source $gate --selftest (Join-Path $PSScriptRoot 'SelfTests.cs')
if($LASTEXITCODE -ne 0){throw 'Evidence verifier self-test failed. Do not distribute.'}
# Preserve any previously interrupted publish, without touching profiles or accepted archives.
if(Test-Path -LiteralPath ($out+'.zip')){throw 'A release archive already exists. It will not be overwritten.'}
if(Test-Path -LiteralPath ($out+'.zip.sha256')){throw 'A release checksum already exists. It will not be overwritten.'}
if(Test-Path -LiteralPath ($out+'.zip.pending')){throw 'A pending archive already exists. It will not be overwritten.'}
if(Test-Path -LiteralPath $out){
    $existing=Get-Item -LiteralPath $out -Force
    if(!$existing.PSIsContainer -or ($existing.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid existing output directory.'}
    $previous=$out+'.incomplete-'+[guid]::NewGuid().ToString('N')
    Move-Item -LiteralPath $out -Destination $previous -ErrorAction Stop
    Write-Host 'Previous incomplete build preserved separately.'
}
$clean=New-CleanBuildSource400 $PSScriptRoot
$approved=''
try {
    Assert-PrivacyScan400 $clean
    dotnet publish (Join-Path $clean 'SteamCardProfitScanner.csproj') -c Release -r $Runtime --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -o (Join-Path $out 'app')
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed. No installer was generated.' }
    foreach ($file in 'Install.ps1','Install.cmd','Uninstall.ps1','ReleaseManifest390.ps1','README_RU.md','README.md','README.ru.md','USER_GUIDE.md','USER_GUIDE.ru.md','FAQ.md','PRIVACY.md','PRIVACY.ru.md','SECURITY.md','CHANGELOG.md','LICENSE-NOTICE.md','THIRD_PARTY_NOTICES.md','PLUGIN_SDK_RU.md','RELEASE_SIGNING_RU.md','ROADMAP_82_RU.md','ACCEPTANCE_RESULTS_V390.csv','PRIVACY_RELEASE_RU.md') { Copy-Item (Join-Path $clean $file) $out }
    Copy-Item (Join-Path $clean 'LICENSES') $out -Recurse
    . (Join-Path $PSScriptRoot 'tools/CopyVerifiedLicenseNotices.ps1')
    Copy-VerifiedLicenseNotices (Join-Path $clean 'obj/project.assets.json') (Join-Path $out 'LICENSES')
    $upstreamLicense=Join-Path $PSScriptRoot 'tools/Additional-Upstream-Licenses.txt'
    $packagedLicense=Join-Path $out 'LICENSES/Additional-Upstream-Licenses.txt'
    Copy-Item -LiteralPath $upstreamLicense -Destination $packagedLicense -ErrorAction Stop
    if ((Get-FileHash -LiteralPath $upstreamLicense -Algorithm SHA256).Hash -cne (Get-FileHash -LiteralPath $packagedLicense -Algorithm SHA256).Hash) { throw 'Upstream license bundle differs from source.' }
    # Prove public dependency metadata before removing the isolated restore graph.
    Get-ChildItem -LiteralPath (Join-Path $out 'app') -File -Recurse -Filter '*.pdb' | Remove-Item -Force
    $approved=& $node.Source (Join-Path $PSScriptRoot 'PrivacyScan400.js') --prove $out (Join-Path $clean 'obj\project.assets.json')
    if($LASTEXITCODE -ne 0 -or $approved -isnot [string] -or $approved -notmatch '^[A-Za-z0-9+/]+={0,2}$'){throw 'Dependency provenance check failed.'}
} finally { Remove-Item -LiteralPath $clean -Recurse -Force }
Get-ChildItem -LiteralPath (Join-Path $out 'app') -File -Recurse -Filter '*.pdb' | Remove-Item -Force
Assert-CleanPayload400 (Join-Path $out 'app')
$exe=Join-Path $out 'app\SteamCardProfitScanner.exe'
if (-not (Test-Path $exe)) { throw 'Published EXE not found.' }
New-ReleaseManifest390 (Join-Path $out 'app') $release (Join-Path $out 'release-manifest.json')
if ((Test-ReleaseManifest390 (Join-Path $out 'app') (Join-Path $out 'release-manifest.json')) -cne $release) { throw 'Payload verification failed.' }
$auditId=[guid]::NewGuid().ToString('N')
$result=Join-Path (Join-Path ([IO.Path]::GetTempPath()) ('SCPS-audit-'+$auditId)) 'selftest.txt'
if(Test-Path -LiteralPath (Split-Path -Parent $result)){throw 'Audit root already exists.'}
$test=$null
try {
    $test=Start-Process -FilePath $exe -ArgumentList @('--audit-offline',$auditId) -PassThru
    if (!$test.WaitForExit(120000)) { $test.Kill(); throw 'Self-test timeout. Do not distribute.' }
    $groupFile=Join-Path (Split-Path -Parent $result) 'offline-groups.json'
    if ($test.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $result) -or -not (Test-Path -LiteralPath $groupFile)) { throw 'Offline self-tests failed or incomplete. Do not distribute.' }
    & $node.Source $gate (Join-Path $PSScriptRoot 'SelfTests.cs') $groupFile $result $version
    if($LASTEXITCODE -ne 0){throw 'Offline evidence verification failed. Do not distribute.'}
} finally {
    if($test -and !$test.HasExited){$test.Kill();$test.WaitForExit(10000) | Out-Null}
    if($test -and !$test.HasExited){throw 'Self-test process still running.'}
    Remove-IsolatedAudit400 $auditId
}
'PASS: isolated offline tests; no user data included.' | Set-Content (Join-Path $out 'SELFTEST_RESULT.txt') -Encoding UTF8
if ((Test-ReleaseManifest390 (Join-Path $out 'app') (Join-Path $out 'release-manifest.json')) -cne $release) { throw 'Payload changed during build.' }
Assert-PrivacyScan400 $out $approved
$zip=$out+'.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
# Do not expose an archive until its actual extracted contents pass verification.
$pending=$zip+'.pending'
$verify=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-verify-'+[guid]::NewGuid().ToString('N'))
if((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath $pending) -or (Test-Path -LiteralPath ($zip+'.sha256'))){throw 'Existing archive or checksum. Choose a clean output directory.'}
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($out,$pending,[IO.Compression.CompressionLevel]::Optimal,$false)
    [IO.Compression.ZipFile]::ExtractToDirectory($pending,$verify)
    Assert-PrivacyScan400 $verify $approved
    Assert-CleanPayload400 (Join-Path $verify 'app')
    if((Test-ReleaseManifest390 (Join-Path $verify 'app') (Join-Path $verify 'release-manifest.json')) -cne $release){throw 'Archive payload verification failed.'}
    Assert-IdenticalReleaseTrees400 $out $verify
    $hash=(Get-FileHash -LiteralPath $pending -Algorithm SHA256).Hash
    Move-Item -LiteralPath $pending -Destination $zip -ErrorAction Stop
    try { $hash | Set-Content -LiteralPath ($zip+'.sha256') -Encoding ASCII -ErrorAction Stop }
    catch { Remove-Item -LiteralPath $zip -Force; throw }
} finally {
    if(Test-Path -LiteralPath $pending){Remove-Item -LiteralPath $pending -Force}
    if(Test-Path -LiteralPath $verify){Remove-Item -LiteralPath $verify -Recurse -Force}
}
Write-Host "Created candidate $zip. NOT approved for public release: Windows UI, Steam account, full acceptance and soak tests still required." 
