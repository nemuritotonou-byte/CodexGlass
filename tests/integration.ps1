param([ValidateSet('Optics','FrameTest','Desktop')][string]$Test='Optics')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\references.ps1')
$files = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\src') -Filter '*.cs').FullName
$files += Join-Path $PSScriptRoot "$Test.cs"
$entry=$Test
if($Test -eq 'Desktop') {
    $entry='DesktopCheck'
    $files+=Join-Path $PSScriptRoot 'SilentAudio.cs'
}
$exe=Join-Path $PSScriptRoot "$Test.exe"
& $cc /nologo /platform:x64 "/main:$entry" /optimize+ /codepage:65001 @ref "/out:$exe" $files
if($LASTEXITCODE){throw 'Compilation failed'}
if($Test -eq 'Desktop'){ & $exe --test-codex } else { & $exe }
if($LASTEXITCODE){throw "Test failed with exit code $LASTEXITCODE"}
