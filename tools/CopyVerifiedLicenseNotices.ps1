# Copy only reviewed, exact package notice bytes. The application's payload is unchanged.
function Get-VerifiedNoticePins {
    $data = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VerifiedLicenseNoticePins.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($data.schema -ne 1 -or @($data.files).Count -ne 8) { throw 'Invalid legal notice pin list.' }
    $names=@{}
    foreach ($pin in $data.files) {
        if ($pin.package -cnotmatch '^[A-Za-z0-9][A-Za-z0-9_.-]+$' -or
            $pin.version -cnotmatch '^[0-9][A-Za-z0-9.+-]+$' -or
            $pin.source -notmatch '^[A-Za-z0-9_.-]+\.txt -or
            $pin.destination -cnotmatch '^[A-Za-z0-9_.-]+\.txt$' -or
            $pin.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $names.ContainsKey($pin.destination)) {
            throw 'Invalid or duplicate notice pin.'
        }
        $names[$pin.destination]=$true
        $pin
    }
}
function Assert-VerifiedLicenseNotices([string]$Directory) {
    foreach ($pin in Get-VerifiedNoticePins) {
        $path = Join-Path $Directory $pin.destination
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or
            ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $pin.sha256) {
            throw "Required legal notice missing or changed: $($pin.destination)"
        }
    }
}
function Copy-VerifiedLicenseNotices([string]$Assets,[string]$Directory) {
    $graph = Get-Content -LiteralPath $Assets -Raw -Encoding UTF8 | ConvertFrom-Json
    $targets = @($graph.targets.PSObject.Properties | Where-Object Name -Like '*/win-x64')
    if ($targets.Count -eq 0) { throw 'No exact Windows restore target.' }
    $folders = @($graph.packageFolders.PSObject.Properties.Name)
    foreach ($pin in Get-VerifiedNoticePins) {
        $id = $pin.package+'/'+$pin.version
        $selected = @($targets | Where-Object { $_.Value.PSObject.Properties.Name -contains $id })
        $library = $graph.libraries.PSObject.Properties[$id]
        if ($selected.Count -gt 0 -and $null -ne $library -and $library.Value.type -eq 'package') {
            $rel = [string]$library.Value.path
        } elseif ($pin.package -cmatch '^Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64
        if ($rel -ine $id -or $rel -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9.+-]+$') {
            throw 'Unexpected package path.'
        }
        $source = $null
        foreach ($folder in $folders) {
            $candidate = Join-Path (Join-Path $folder $rel) $pin.source
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                if ((Get-Item -LiteralPath $candidate).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked package notice.' }
                if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ine $pin.sha256) { throw "Package notice changed: $id" }
                $source=$candidate
                break
            }
        }
        if ($null -eq $source) { throw "Missing package notice: $id" }
        $destination=Join-Path $Directory $pin.destination
        if (Test-Path -LiteralPath $destination) { throw 'Existing notice destination.' }
        Copy-Item -LiteralPath $source -Destination $destination -ErrorAction Stop
    }
    Assert-VerifiedLicenseNotices $Directory
    Write-Host 'PASS: eight exact upstream copyright/license/notice files included.'
}
 -or
            $pin.destination -cnotmatch '^[A-Za-z0-9_.-]+\.txt$' -or
            $pin.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $names.ContainsKey($pin.destination)) {
            throw 'Invalid or duplicate notice pin.'
        }
        $names[$pin.destination]=$true
        $pin
    }
}
function Assert-VerifiedLicenseNotices([string]$Directory) {
    foreach ($pin in Get-VerifiedNoticePins) {
        $path = Join-Path $Directory $pin.destination
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or
            ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $pin.sha256) {
            throw "Required legal notice missing or changed: $($pin.destination)"
        }
    }
}
function Copy-VerifiedLicenseNotices([string]$Assets,[string]$Directory) {
    $graph = Get-Content -LiteralPath $Assets -Raw -Encoding UTF8 | ConvertFrom-Json
    $targets = @($graph.targets.PSObject.Properties | Where-Object Name -Like '*/win-x64')
    if ($targets.Count -eq 0) { throw 'No exact Windows restore target.' }
    $folders = @($graph.packageFolders.PSObject.Properties.Name)
    foreach ($pin in Get-VerifiedNoticePins) {
        $id = $pin.package+'/'+$pin.version
        $selected = @($targets | Where-Object { $_.Value.PSObject.Properties.Name -contains $id })
        $library = $graph.libraries.PSObject.Properties[$id]
        if ($selected.Count -eq 0 -or $null -eq $library -or $library.Value.type -ne 'package') {
            throw "Reviewed package version is not selected: $id"
        }
        $rel = [string]$library.Value.path
        if ($rel -ine $id -or $rel -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9.+-]+$') {
            throw 'Unexpected package path.'
        }
        $source = $null
        foreach ($folder in $folders) {
            $candidate = Join-Path (Join-Path $folder $rel) $pin.source
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                if ((Get-Item -LiteralPath $candidate).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked package notice.' }
                if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ine $pin.sha256) { throw "Package notice changed: $id" }
                $source=$candidate
                break
            }
        }
        if ($null -eq $source) { throw "Missing package notice: $id" }
        $destination=Join-Path $Directory $pin.destination
        if (Test-Path -LiteralPath $destination) { throw 'Existing notice destination.' }
        Copy-Item -LiteralPath $source -Destination $destination -ErrorAction Stop
    }
    Assert-VerifiedLicenseNotices $Directory
    Write-Host 'PASS: five exact upstream copyright/license/notice files included.'
}
) {
            $exact = @(
                foreach ($framework in $graph.project.frameworks.PSObject.Properties) {
                    foreach ($dep in $framework.Value.downloadDependencies) {
                        if ($dep.name -ieq $pin.package -and $dep.version -in @("[$($pin.version)]","[$($pin.version), $($pin.version)]","[$($pin.version),$($pin.version)]")) { $dep }
                    }
                }
            )
            if ($exact.Count -eq 0) { throw "Reviewed runtime pack not selected: $id" }
            $rel = $id.ToLowerInvariant()
        } else {
            throw "Reviewed package version is not selected: $id"
        }
        if ($rel -ine $id -or $rel -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9.+-]+$') {
            throw 'Unexpected package path.'
        }
        $source = $null
        foreach ($folder in $folders) {
            $candidate = Join-Path (Join-Path $folder $rel) $pin.source
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                if ((Get-Item -LiteralPath $candidate).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked package notice.' }
                if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ine $pin.sha256) { throw "Package notice changed: $id" }
                $source=$candidate
                break
            }
        }
        if ($null -eq $source) { throw "Missing package notice: $id" }
        $destination=Join-Path $Directory $pin.destination
        if (Test-Path -LiteralPath $destination) { throw 'Existing notice destination.' }
        Copy-Item -LiteralPath $source -Destination $destination -ErrorAction Stop
    }
    Assert-VerifiedLicenseNotices $Directory
    Write-Host 'PASS: five exact upstream copyright/license/notice files included.'
}
 -or
            $pin.destination -cnotmatch '^[A-Za-z0-9_.-]+\.txt$' -or
            $pin.sha256 -cnotmatch '^[a-f0-9]{64}$' -or $names.ContainsKey($pin.destination)) {
            throw 'Invalid or duplicate notice pin.'
        }
        $names[$pin.destination]=$true
        $pin
    }
}
function Assert-VerifiedLicenseNotices([string]$Directory) {
    foreach ($pin in Get-VerifiedNoticePins) {
        $path = Join-Path $Directory $pin.destination
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or
            ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $pin.sha256) {
            throw "Required legal notice missing or changed: $($pin.destination)"
        }
    }
}
function Copy-VerifiedLicenseNotices([string]$Assets,[string]$Directory) {
    $graph = Get-Content -LiteralPath $Assets -Raw -Encoding UTF8 | ConvertFrom-Json
    $targets = @($graph.targets.PSObject.Properties | Where-Object Name -Like '*/win-x64')
    if ($targets.Count -eq 0) { throw 'No exact Windows restore target.' }
    $folders = @($graph.packageFolders.PSObject.Properties.Name)
    foreach ($pin in Get-VerifiedNoticePins) {
        $id = $pin.package+'/'+$pin.version
        $selected = @($targets | Where-Object { $_.Value.PSObject.Properties.Name -contains $id })
        $library = $graph.libraries.PSObject.Properties[$id]
        if ($selected.Count -eq 0 -or $null -eq $library -or $library.Value.type -ne 'package') {
            throw "Reviewed package version is not selected: $id"
        }
        $rel = [string]$library.Value.path
        if ($rel -ine $id -or $rel -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9.+-]+$') {
            throw 'Unexpected package path.'
        }
        $source = $null
        foreach ($folder in $folders) {
            $candidate = Join-Path (Join-Path $folder $rel) $pin.source
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                if ((Get-Item -LiteralPath $candidate).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked package notice.' }
                if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ine $pin.sha256) { throw "Package notice changed: $id" }
                $source=$candidate
                break
            }
        }
        if ($null -eq $source) { throw "Missing package notice: $id" }
        $destination=Join-Path $Directory $pin.destination
        if (Test-Path -LiteralPath $destination) { throw 'Existing notice destination.' }
        Copy-Item -LiteralPath $source -Destination $destination -ErrorAction Stop
    }
    Assert-VerifiedLicenseNotices $Directory
    Write-Host 'PASS: five exact upstream copyright/license/notice files included.'
}
