$ErrorActionPreference='Stop'
$plugin=Join-Path $PSScriptRoot 'plugins\codex-glass'
$exe=Join-Path $PSScriptRoot 'CodexGlass.exe'
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Run build.ps1 first.'}
Copy-Item -LiteralPath $exe -Destination (Join-Path $plugin 'CodexGlass.exe') -Force
(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash | Set-Content -LiteralPath (Join-Path $plugin 'SHA256.txt') -Encoding ASCII
$dist=New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'dist') -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files=@(
    '.agents/plugins/marketplace.json',
    'plugins/codex-glass/.codex-plugin/plugin.json',
    'plugins/codex-glass/skills/glass/SKILL.md',
    'plugins/codex-glass/launch.ps1',
    'plugins/codex-glass/CodexGlass.exe',
    'plugins/codex-glass/SHA256.txt',
    'README.md'
)
$zip=Join-Path $dist.FullName 'CodexGlass-0.2.0-win-x64.zip'
$stream=[IO.File]::Open($zip,[IO.FileMode]::Create)
try {
    $archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach($file in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $PSScriptRoot $file),$file)
        }
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }
Write-Output $zip
