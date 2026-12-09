# Clean staged build. Never read or remove the installed user's profile.
function New-CleanBuildSource400([string]$Source) {
    $root=[IO.Path]::GetFullPath($Source)
    $manifest=Get-Content -LiteralPath (Join-Path $root 'CleanSource400.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if($manifest.schema -ne 1 -or @($manifest.files).Count -lt 100){throw 'Invalid clean source manifest.'}
    $stage=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-clean-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage -ErrorAction Stop | Out-Null
    try {
        $names=@{}
        $extras=@('Install.ps1','Install.cmd','Uninstall.ps1','ReleaseManifest390.ps1','README_RU.md','README.md','README.ru.md','USER_GUIDE.md','USER_GUIDE.ru.md','FAQ.md','PRIVACY.md','PRIVACY.ru.md','SECURITY.md','CHANGELOG.md','LICENSE-NOTICE.md','THIRD_PARTY_NOTICES.md','PLUGIN_SDK_RU.md','RELEASE_SIGNING_RU.md','ROADMAP_82_RU.md','ACCEPTANCE_RESULTS_V390.csv','PRIVACY_RELEASE_RU.md','LICENSES/IdleMaster-GPL-2.0.txt','LICENSES/SteamKit2-LGPL-2.1.txt')
        foreach($entry in $manifest.files){
            $name=[string]$entry.path
            # Build sources are flat, with a narrow extension allowlist. No profile or test data.
            if($name -cnotmatch '^[A-Za-z0-9_.-]+\.(cs|csproj|xaml|tsv)$' -and $name -cnotin $extras){throw 'Unexpected clean source path.'}
            if($names.ContainsKey($name) -or $entry.sha256 -notmatch '^[0-9a-fA-F]{64}$'){throw 'Duplicate or invalid clean source entry.'};$names[$name]=$true
            $file=Join-Path $root $name
            $item=Get-Item -LiteralPath $file -ErrorAction Stop
            if($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid source file.'}
            $target=Join-Path $stage $name
            $parent=Split-Path -Parent $target
            if(!(Test-Path -LiteralPath $parent)){New-Item -ItemType Directory -Path $parent -ErrorAction Stop | Out-Null}
            if($name.StartsWith('LICENSES/') -and ((Get-Item -LiteralPath (Join-Path $root 'LICENSES')).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid license source.'}
            Copy-Item -LiteralPath $file -Destination $target -ErrorAction Stop
            if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ine $entry.sha256){throw 'Clean source hash mismatch.'}
        }
        if(!$names.ContainsKey('SteamCardProfitScanner.csproj') -or !$names.ContainsKey('Program.cs')){throw 'Incomplete source manifest.'}
        foreach($extra in $extras){if(!$names.ContainsKey($extra)){throw 'Missing release input.'}}
        return $stage
    } catch { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue;throw }
}
function Assert-CleanPayload400([string]$Payload) {
    foreach($item in Get-ChildItem -LiteralPath $Payload -Force -Recurse){
        if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Reparse point in release.'}
        if($item.PSIsContainer){
            if($item.Name -match '^(profiles?|accounts?|diagnostics|cache|WebView2|EBWebView|User Data|sessions?|backups?|inventory)$'){throw 'Unexpected runtime-data directory.'}
        }else{
            if($item.Name -match '(?i)\.(db|db-wal|db-shm|sqlite3?|sqlite-wal|sqlite-shm|log|pdb|cookie|cookies|csv|jsonl|bak|tmp)$|^(Cookies|Login Data|Local State|Preferences|loginusers\.vdf|config\.vdf)$'){throw 'Unexpected runtime-data file.'}
            if($item.Extension -ieq '.json' -and $item.Name -notin @('SteamCardProfitScanner.deps.json','SteamCardProfitScanner.runtimeconfig.json')){throw 'Unexpected JSON in compiled payload.'}
        }
    }
}

# Run on staged inputs and complete published payload. A missing scanner or Node is a release blocker.
function Assert-PrivacyScan400([string]$Root,[string]$Approved="") {
    $node=Get-Command node -ErrorAction Stop
    if($Approved){& $node.Source (Join-Path $PSScriptRoot 'PrivacyScan400.js') $Root $Approved}
    else{& $node.Source (Join-Path $PSScriptRoot 'PrivacyScan400.js') $Root}
    if($LASTEXITCODE -ne 0){throw 'Privacy scan failed. Do not publish.'}
}

# Verify the entire archive, including the installer and documentation, not only app/.
function Assert-IdenticalReleaseTrees400([string]$Original,[string]$Extracted) {
    $expected=@(Get-ReleaseFiles390 $Original | Sort-Object path)
    $actual=@(Get-ReleaseFiles390 $Extracted | Sort-Object path)
    if($expected.Count -eq 0 -or $expected.Count -ne $actual.Count){throw 'Archive file count differs.'}
    for($i=0;$i -lt $expected.Count;$i++){
        if($expected[$i].path -cne $actual[$i].path -or $expected[$i].length -ne $actual[$i].length -or $expected[$i].sha256 -cne $actual[$i].sha256){throw 'Archive contents differ.'}
    }
}
