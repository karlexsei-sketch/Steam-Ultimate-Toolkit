# Exercise the exact signing script in an isolated synthetic workspace.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('scps-sign-test-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($tmp) | Out-Null
$rsa = $null
$wrong = $null
try {
    foreach ($sub in @('tools','docs')) { [IO.Directory]::CreateDirectory((Join-Path $tmp $sub)) | Out-Null }
    Copy-Item (Join-Path $root 'PrepareUpdateChannel404.py') $tmp
    $rsa = [Security.Cryptography.RSA]::Create(2048)
    $wrong = [Security.Cryptography.RSA]::Create(2048)
    $key = Join-Path $tmp 'fixture-private.pem'
    $wrongKey = Join-Path $tmp 'wrong-private.pem'
    [IO.File]::WriteAllText($key,$rsa.ExportPkcs8PrivateKeyPem())
    [IO.File]::WriteAllText($wrongKey,$wrong.ExportPkcs8PrivateKeyPem())
    $pub = $rsa.ExportSubjectPublicKeyInfoPem()
    [IO.File]::WriteAllText((Join-Path $tmp 'docs/update-publisher-public.pem'),$pub)
    $fp = (Get-FileHash -InputStream ([IO.MemoryStream]::new($rsa.ExportSubjectPublicKeyInfo())) -Algorithm SHA256).Hash
    $source = [IO.File]::ReadAllText((Join-Path $root 'tools/SignUpdateChannel.ps1'))
    $pin = '186FF9CA0159646BE25EDB39DB967592CC9A93686B9BF20D357D83D81BA24231'
    if (!$source.Contains($pin)) { throw 'Production signing pin missing' }
    $fixtureSigner = Join-Path $tmp 'tools/SignUpdateChannel.ps1'
    [IO.File]::WriteAllText($fixtureSigner,$source.Replace($pin,$fp))
    $fixture = @'
import hashlib, json, pathlib, sys, zipfile
root=pathlib.Path(sys.argv[1])
sys.path.insert(0,str(root))
import PrepareUpdateChannel404 as c
data=b"synthetic fixture only; not a runnable application"
manifest={"schema":1,"profileSchema":1,"release":"4.0.0-RC4","files":[{"path":"SteamCardProfitScanner.exe","length":len(data),"sha256":hashlib.sha256(data).hexdigest().upper()}]}
archive=root/"fixture.zip"
with zipfile.ZipFile(archive,"w") as z:
    z.writestr("release-manifest.json",json.dumps(manifest))
    z.writestr("app/SteamCardProfitScanner.exe",data)
    z.writestr("SELFTEST_RESULT.txt","PASS: isolated offline tests; synthetic fixture only.")
approval={"release":"4.0.0-RC4","archiveSha256":c.digest(archive),"all82Accepted":True,"rows":[{"id":i,"status":"PASS","evidence":["synthetic-fixture-only"]} for i in sorted(c.REQUIREMENTS)]}
(root/"fixture-approval.json").write_text(json.dumps(approval),encoding="utf-8")
approval["all82Accepted"]=False
(root/"rejected-approval.json").write_text(json.dumps(approval),encoding="utf-8")
'@
    python -c $fixture $tmp
    if ($LASTEXITCODE -ne 0) { throw 'Fixture creation failed' }
    $archive = Join-Path $tmp 'fixture.zip'
    $approval = Join-Path $tmp 'fixture-approval.json'
    $rejected = Join-Path $tmp 'rejected-approval.json'
    $dest = Join-Path $tmp 'signed'
    $status = & $fixtureSigner -Archive $archive -Approval $approval -Destination $dest -PrivateKey $key
    if ($status.status -ne 'SIGNED_LOCAL_NOT_UPLOADED' -or $status.publicKeyFingerprint -ne $fp) { throw 'Signing failed' }
    if ((Get-FileHash (Join-Path $dest 'release.zip')).Hash -ne (Get-FileHash $archive).Hash) { throw 'Archive changed' }
    if (@(Get-ChildItem $dest -File).Count -ne 4 -or !(Test-Path (Join-Path $dest 'release.sig'))) { throw 'Incomplete channel' }
    $bad = Join-Path $tmp 'rejected'
    $threw = $false
    try { & $fixtureSigner -Archive $archive -Approval $rejected -Destination $bad -PrivateKey $key | Out-Null } catch { $threw=$true }
    if (!$threw -or (Test-Path $bad)) { throw 'Unapproved archive signed' }
    $threw = $false
    try { & $fixtureSigner -Archive $archive -Approval $approval -Destination $bad -PrivateKey $wrongKey | Out-Null } catch { $threw=$true }
    if (!$threw -or (Test-Path $bad)) { throw 'Wrong publisher key accepted' }
    Write-Host 'PASS: local PowerShell signing, exact archive, wrong key and missing approval rejection (synthetic only)'
} finally {
    if ($null -ne $rsa) { $rsa.Dispose() }
    if ($null -ne $wrong) { $wrong.Dispose() }
    Remove-Item -LiteralPath $tmp -Recurse -Force
}
