# Windows PowerShell 5.1 compatible. Integrity only, not an authenticity signature.
function Get-ReleaseFiles390([string]$Root) {
    $base=[IO.Path]::GetFullPath($Root).TrimEnd([char[]]@('\','/'))
    if (-not (Test-Path -LiteralPath $base -PathType Container)) { throw 'Payload directory missing.' }
    if ((Get-Item -LiteralPath $base -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Payload root is a reparse point.' }
    $pending=New-Object 'System.Collections.Generic.Stack[string]'
    $pending.Push($base)
    $count=0
    while ($pending.Count -gt 0) {
        foreach ($item in Get-ChildItem -LiteralPath ($pending.Pop()) -Force -ErrorAction Stop) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Reparse points are not allowed in the payload.' }
            if ($item.PSIsContainer) { $pending.Push($item.FullName); continue }
            $count++
            if ($count -gt 20000) { throw 'Too many payload files.' }
            $relative=$item.FullName.Substring($base.Length+1).Replace('\','/')
            [pscustomobject]@{path=$relative;length=[long]$item.Length;sha256=(Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash}
        }
    }
}
function New-ReleaseManifest390([string]$Root,[string]$Release,[string]$Destination) {
    if ($Release -cnotmatch '^\d+\.\d+\.\d+(?:-RC[1-9]\d*)?$') { throw 'Invalid release identifier.' }
    $files=@(Get-ReleaseFiles390 $Root | Sort-Object path)
    if ($files.Count -eq 0 -or -not ($files.path -ccontains 'SteamCardProfitScanner.exe')) { throw 'Missing published executable.' }
    [ordered]@{schema=1;profileSchema=1;release=$Release;files=$files} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $Destination -Encoding UTF8
}
function Test-ReleaseManifest390([string]$Root,[string]$Manifest) {
    $info=Get-Item -LiteralPath $Manifest -ErrorAction Stop
    if ($info.PSIsContainer -or ($info.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $info.Length -gt 8000000) { throw 'Invalid release manifest.' }
    $data=Get-Content -LiteralPath $Manifest -Raw | ConvertFrom-Json
    if ($data.schema -ne 1 -or $data.release -cnotmatch '^\d+\.\d+\.\d+(?:-RC[1-9]\d*)?$') { throw 'Invalid release manifest schema.' }
    $expected=@($data.files)
    if ($expected.Count -lt 1 -or $expected.Count -gt 20000) { throw 'Invalid manifest file count.' }
    $index=@{}
    foreach ($row in $expected) {
        if ($row.path -isnot [string] -or [string]::IsNullOrWhiteSpace($row.path) -or $row.path -match '(^/|\\|:|(^|/)\.\.?(/|$)|//|/$)' -or $row.sha256 -cnotmatch '^[A-F0-9]{64}$' -or $row.length -isnot [ValueType] -or $row.length -lt 0 -or $index.ContainsKey($row.path)) { throw 'Invalid or duplicate manifest row.' }
        $index.Add($row.path,$row)
    }
    $actual=@(Get-ReleaseFiles390 $Root)
    if ($actual.Count -ne $expected.Count -or -not $index.ContainsKey('SteamCardProfitScanner.exe')) { throw 'Payload file count differs.' }
    foreach ($file in $actual) {
        if (-not $index.ContainsKey($file.path)) { throw "Unexpected file: $($file.path)" }
        $row=$index[$file.path]
        if ($row.path -cne $file.path -or $row.length -ne $file.length -or $row.sha256 -cne $file.sha256) { throw "Payload changed: $($file.path)" }
    }
    return [string]$data.release
}
