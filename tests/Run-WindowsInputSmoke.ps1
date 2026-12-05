$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path $project '.build'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $compiler /nologo /codepage:65001 "/out:$work\WinInputSmoke.exe" `
    "$PSScriptRoot\WinInputSmoke.cs" "$project\windows\Keyboard.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste Win32.' }
& "$work\WinInputSmoke.exe" "$project\dist\PocketKey-Windows.exe"
if ($LASTEXITCODE) { throw 'Falha no teste de entrada Win32.' }
