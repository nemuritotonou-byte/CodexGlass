$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'references.ps1')
$sources = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot src) -Filter '*.cs').FullName
$app = Join-Path $PSScriptRoot 'CodexGlass.exe'
& $cc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror+ "/win32icon:$PSScriptRoot\src\Glass.ico" "/out:$app" @ref $sources
if ($LASTEXITCODE) { throw 'Build failed' }
Write-Output $app
