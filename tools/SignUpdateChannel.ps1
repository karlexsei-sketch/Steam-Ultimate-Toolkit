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
    # C# bridge avoids PowerShell binding problems with ReadOnlySpan arguments.
    if (-not ('SteamToolkitLocalSigner' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Security.Cryptography;
public static class SteamToolkitLocalSigner
{
    static string Fingerprint(RSA rsa) => Convert.ToHexString(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
    public static byte[] SignAndVerify(string archive, string publicPem, string privatePath, string expected)
    {
        using var pub = RSA.Create();
        using var signer = RSA.Create();
        pub.ImportFromPem(publicPem);
        if (pub.KeySize < 2048 || Fingerprint(pub) != expected)
            throw new InvalidDataException("Publisher public key mismatch.");
        signer.ImportFromPem(File.ReadAllText(privatePath));
        if (Fingerprint(signer) != expected)
            throw new InvalidDataException("Private key does not match the pinned publisher key.");
        byte[] signature;
        using (var stream = File.OpenRead(archive))
            signature = signer.SignData(stream, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using (var stream = File.OpenRead(archive))
            if (!pub.VerifyData(stream, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new InvalidDataException("Signature verification failed.");
        return signature;
    }
}
'@
    }
    $signature = [SteamToolkitLocalSigner]::SignAndVerify($zip, $publicPem, $keyPath, $expected)
    $fingerprint = $expected
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -cne $verified.archiveSha256) { throw 'Archive changed during signing.' }
    [IO.File]::WriteAllBytes((Join-Path $stage 'release.sig'), $signature)
    [IO.File]::WriteAllText((Join-Path $stage 'public.pem'), $publicPem)
    $hint = @{schema=1; release=[string]$verified.release} | ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Join-Path $stage 'latest.json'), $hint)
    [IO.Directory]::Move($stage, $destinationPath)
    [pscustomobject]@{release=$verified.release;archiveSha256=$verified.archiveSha256;publicKeyFingerprint=$fingerprint;status='SIGNED_LOCAL_NOT_UPLOADED'}
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
