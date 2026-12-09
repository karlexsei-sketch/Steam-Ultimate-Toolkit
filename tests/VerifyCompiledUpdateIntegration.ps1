# Tests the production binary's real signature and extraction routines on the actual compiled ZIP.
# Disposable RSA key in memory; no network channel, publication, or user profile activation.
[CmdletBinding()]
param([string]$Dist = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist'))
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_OS -ne 'Windows') {
    throw 'This integration test is restricted to the disposable Windows CI runner.'
}
$archives = @(Get-ChildItem -LiteralPath $Dist -File -Filter 'SteamCardProfitScanner-*-win-x64.zip')
if ($archives.Count -ne 1) { throw 'Expected exactly one compiled ZIP.' }
$archive = $archives[0]
$expected = (Get-Content -LiteralPath ($archive.FullName + '.sha256') -Raw).Trim().Split()[0].ToUpperInvariant()
if ((Get-FileHash -LiteralPath $archive.FullName -Algorithm SHA256).Hash -cne $expected) { throw 'Candidate checksum mismatch.' }
$payload = Join-Path (Join-Path $Dist $archive.BaseName) 'app/SteamCardProfitScanner.dll'
if (!(Test-Path -LiteralPath $payload -PathType Leaf)) { throw 'Compiled application assembly missing.' }
$work = Join-Path $env:RUNNER_TEMP ('scps-signed-integration-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($work) | Out-Null
try {
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <UseWindowsForms>true</UseWindowsForms>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath (Join-Path $work 'Integration.csproj') -Encoding utf8
    @'
using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;

internal static class Integration
{
    static object? Invoke(Assembly a, string type, string method, params object?[] args) =>
        a.GetType("SteamCardProfitScanner." + type, true)!
            .GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!
            .Invoke(null, args);
    static void Check(bool value, string label)
    {
        if (!value) throw new InvalidDataException(label);
        Console.WriteLine("PASS: " + label);
    }
    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidDataException)
        { Console.WriteLine("PASS: " + label); return; }
        throw new InvalidDataException("Rejected-case test failed: " + label);
    }
    [STAThread]
    static void Main(string[] args)
    {
        string assemblyPath = Path.GetFullPath(args[0]), zip = args[1], hash = args[2], target = args[3];
        var resolver = new AssemblyDependencyResolver(assemblyPath);
        AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        {
            var path = resolver.ResolveAssemblyToPath(name);
            return path == null ? null : ctx.LoadFromAssemblyPath(path);
        };
        var app = AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
        string release;
        using (var z = ZipFile.OpenRead(zip))
        using (var s = z.GetEntry("release-manifest.json")!.Open())
        using (var doc = JsonDocument.Parse(s))
            release = doc.RootElement.GetProperty("release").GetString()!;
        Check((string)Invoke(app,"SignedRelease390","Current")! == release, "actual assembly matches release manifest");
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportSubjectPublicKeyInfoPem();
        var fingerprint = Convert.ToHexString(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
        byte[] sig;
        using (var stream = File.OpenRead(zip))
            sig = rsa.SignData(stream, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Check((string)Invoke(app,"PluginCenter260","VerifyArchive",zip,pem,sig,fingerprint)! == hash, "production verifier accepts actual ZIP signed by temporary test key");
        Check((string)Invoke(app,"SignedRelease390","Inspect",zip,hash,"0.0.0")! == release, "production version and payload validation");
        Check((bool)Invoke(app,"SignedRelease390","AutomaticProfileCompatible",zip,hash)!, "production profile schema check");
        Reject(()=>Invoke(app,"SignedRelease390","Inspect",zip,hash,release),"same-version update rejected");
        Reject(()=>Invoke(app,"PluginCenter260","VerifyArchive",zip,pem,sig,new string('0',64)),"wrong key fingerprint rejected");
        var bad = (byte[])sig.Clone(); bad[0] ^= 1;
        Reject(()=>Invoke(app,"PluginCenter260","VerifyArchive",zip,pem,bad,fingerprint),"altered signature rejected");
        Invoke(app,"ReleaseBackup","ExtractVerified",zip,hash,target);
        var extracted = Path.Combine(target,"app");
        Invoke(app,"SignedRelease390","VerifyExtractedApp",zip,extracted,hash);
        Console.WriteLine("PASS: production extractor and full extracted-tree verifier");
        File.AppendAllText(Path.Combine(extracted,"SteamCardProfitScanner.exe"),"synthetic tamper fixture");
        Reject(()=>Invoke(app,"SignedRelease390","VerifyExtractedApp",zip,extracted,hash),"altered extracted executable rejected");
        Directory.Delete(target,true);
        Invoke(app,"ReleaseBackup","ExtractVerified",zip,hash,target);
        Invoke(app,"SignedRelease390","VerifyExtractedApp",zip,extracted,hash);
    }
}
'@ | Set-Content -LiteralPath (Join-Path $work 'Program.cs') -Encoding utf8
    $extracted = Join-Path $work 'verified'
    dotnet run --project (Join-Path $work 'Integration.csproj') -c Release -- $payload $archive.FullName $expected $extracted
    if ($LASTEXITCODE -ne 0) { throw 'Production update verification integration failed.' }
    $id = [guid]::NewGuid().ToString('N')
    $auditRoot = Join-Path ([IO.Path]::GetTempPath()) ('SCPS-audit-' + $id)
    try {
        $exe = Join-Path $extracted 'app/SteamCardProfitScanner.exe'
        $process = Start-Process -FilePath $exe -ArgumentList @('--audit-offline',$id) -WorkingDirectory (Split-Path -Parent $exe) -PassThru
        try {
            if (!$process.WaitForExit(120000)) { $process.Kill($true); throw 'Extracted candidate offline audit timed out.' }
            if ($process.ExitCode -ne 0) { throw 'Extracted candidate failed offline audit.' }
            $result = Get-Content -LiteralPath (Join-Path $auditRoot 'selftest.txt') -TotalCount 1
            if ($result -notmatch '^PASS: ([1-9][0-9]*)/\1 offline groups v[0-9]+\.[0-9]+\.[0-9]+$') {
                throw 'Extracted candidate audit did not confirm all offline groups.'
            }
            Write-Host "PASS: actual signed-and-extracted candidate ran isolated offline self-test."
        } finally { $process.Dispose() }
    } finally { if (Test-Path -LiteralPath $auditRoot) { Remove-Item -LiteralPath $auditRoot -Recurse -Force } }
    if ((Get-FileHash -LiteralPath $archive.FullName -Algorithm SHA256).Hash -cne $expected) { throw 'Original candidate modified.' }
    Write-Host 'PASS: original candidate unchanged; ephemeral test key only. No live network, publisher signing or automatic activation tested.'
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
