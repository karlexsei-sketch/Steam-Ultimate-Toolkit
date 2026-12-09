# Remove only the GUID-scoped directory allocated for this run. Never clean real user profiles.
function Remove-IsolatedAudit400([string]$Id) {
    if($Id -cnotmatch '^[a-f0-9]{32}$'){throw 'Invalid audit identifier.'}
    $root=Join-Path ([IO.Path]::GetTempPath()) ('SCPS-audit-'+$Id)
    for($attempt=0;$attempt -lt 10;$attempt++){
        if(!(Test-Path -LiteralPath $root)){return}
        $stack=New-Object 'System.Collections.Generic.Stack[string]'
        $stack.Push($root)
        while($stack.Count -gt 0){
            $dir=Get-Item -LiteralPath ($stack.Pop()) -Force -ErrorAction Stop
            if(!$dir.PSIsContainer -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Unexpected audit directory; cleanup refused.'}
            foreach($entry in Get-ChildItem -LiteralPath $dir.FullName -Force -ErrorAction Stop){
                if($entry.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected reparse point; cleanup refused.'}
                if($entry.PSIsContainer){$stack.Push($entry.FullName)}
            }
        }
        try {Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction Stop;return}
        catch {if($attempt -eq 9){throw};Start-Sleep -Milliseconds 500}
    }
}
