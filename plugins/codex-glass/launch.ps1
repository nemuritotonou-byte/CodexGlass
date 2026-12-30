param([ValidateSet('Open','Restore')][string]$Action='Open')
$ErrorActionPreference='Stop'
$exe=Join-Path $PSScriptRoot 'CodexGlass.exe'
$expected=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SHA256.txt') -Raw).Trim()
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne $expected) { throw 'Codex Glass checksum mismatch.' }
if ($Action -eq 'Restore') {
    $p=Start-Process -FilePath $exe -ArgumentList '--restore' -WindowStyle Hidden -PassThru -Wait
    if ($p.ExitCode -eq 2) { Write-Output 'No running 0.2 assistant found.' }
    elseif ($p.ExitCode) { throw 'Restore request failed.' }
    else { Write-Output 'Restore requested.' }
} else {
    Start-Process -FilePath $exe -WindowStyle Normal
    Write-Output 'Settings requested.'
}
