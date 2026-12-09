# PowerShell 7 / .NET RSA publisher signing; the private key stays local.
# No upload, no automatic approval, no OpenSSL requirement.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][string]$Approval,
    [Parameter(Mandatory)][string]$Destination,
    [string]$PrivateKey = (Join-Path $env:USERPROFILE 'SteamToolkitKeys/private.pem'),
    [string]$Python = 'python'
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'PowerShell 7 is required.' }
$root = Split-Path -Parent $PSScriptRoot
$archivePath = (Resolve-Path -LiteralPath $Archive).ProviderPath
$approvalPath = (Resolve-Path -LiteralPath $Approval).ProviderPath
$keyPath = (Resolve-Path -LiteralPath $PrivateKey).ProviderPath
$destinationPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $destinationPath) { throw 'Destination already exists.' }
$parent = [IO.Path]::GetDirectoryName($destinationPath)
[IO.Directory]::CreateDirectory($parent) | Out-Null
$stage = Join-Path $parent ('.scps-channel-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($stage) | Out-Null
$rsa = $null
$public = $null
try {
    $zip = Join-Path $stage 'release.zip'
    [IO.File]::Copy($archivePath, $zip, $false)
    # Reuse the production archive and release-specific approval checks.
    $preflight = @'
import sys, json
from pathlib import Path
sys.path.insert(0, sys.argv[1])
import PrepareUpdateChannel404 as channel
archive, approval = map(Path, sys.argv[2:])
release = channel.inspect(archive)
sha = channel.digest(archive)
channel.check_approval(approval, release, sha)
print(json.dumps({"release": release, "archiveSha256": sha}))
'@
    $result = & $Python -c $preflight $root $zip $approvalPath
    if ($LASTEXITCODE -ne 0) { throw 'Release preflight failed. No signature produced.' }
    $verified = $result | ConvertFrom-Json
    $publicPem = [IO.File]::ReadAllText((Join-Path $root 'docs/update-publisher-public.pem'))
    $expected = '186FF9CA0159646BE25EDB39DB967592CC9A93686B9BF20D357D83D81BA24231'
    $public = [Security.Cryptography.RSA]::Create()
    $public.ImportFromPem($publicPem)
    $fingerprint = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($public.ExportSubjectPublicKeyInfo()))
    if ($fingerprint -cne $expected -or $public.KeySize -lt 2048) { throw 'Publisher public key mismatch.' }
    $rsa = [Security.Cryptography.RSA]::Create()
    $rsa.ImportFromPem([IO.File]::ReadAllText($keyPath))
    $actual = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($rsa.ExportSubjectPublicKeyInfo()))
    if ($actual -cne $expected) { throw 'Private key does not match the pinned publisher key.' }
    $hashAlgorithm = [Security.Cryptography.HashAlgorithmName]::SHA256
    $padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
    $stream = [IO.File]::OpenRead($zip)
    try { $signature = $rsa.SignData($stream, $hashAlgorithm, $padding) } finally { $stream.Dispose() }
    $stream = [IO.File]::OpenRead($zip)
    try {
        if (!$public.VerifyData($stream, $signature, $hashAlgorithm, $padding)) { throw 'Signature verification failed.' }
    } finally { $stream.Dispose() }
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -cne $verified.archiveSha256) { throw 'Archive changed during signing.' }
    [IO.File]::WriteAllBytes((Join-Path $stage 'release.sig'), $signature)
    [IO.File]::WriteAllText((Join-Path $stage 'public.pem'), $publicPem)
    $hint = @{schema=1; release=[string]$verified.release} | ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Join-Path $stage 'latest.json'), $hint)
    [IO.Directory]::Move($stage, $destinationPath)
    [pscustomobject]@{release=$verified.release;archiveSha256=$verified.archiveSha256;publicKeyFingerprint=$fingerprint;status='SIGNED_LOCAL_NOT_UPLOADED'}
} finally {
    if ($null -ne $rsa) { $rsa.Dispose() }
    if ($null -ne $public) { $public.Dispose() }
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
