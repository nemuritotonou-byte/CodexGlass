$ErrorActionPreference='Stop'
$files = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\src') -Filter '*.cs').FullName
$test=Join-Path $PSScriptRoot 'Smoke.exe'
. (Join-Path $PSScriptRoot '..\references.ps1')
& $cc /nologo /platform:x64 /main:Smoke /optimize+ /codepage:65001 @ref "/out:$test" $files (Join-Path $PSScriptRoot 'Smoke.cs')
if($LASTEXITCODE) { throw 'Compilation failed' }
& $test
if($LASTEXITCODE) { throw 'Tests failed' }
