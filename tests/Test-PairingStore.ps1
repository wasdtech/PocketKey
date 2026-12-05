$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path $project ('.build/pairing-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $compiler /nologo /codepage:65001 /r:System.Security.dll "/out:$work\PairingStoreSmoke.exe" `
    "$PSScriptRoot\PairingStoreSmoke.cs" "$project\windows\PairingStore.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de persistência.' }
& "$work\PairingStoreSmoke.exe" $work
if ($LASTEXITCODE) { throw 'Falha no teste de persistência.' }
