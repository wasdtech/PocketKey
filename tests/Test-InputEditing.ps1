$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path $project ('.build/input-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
$android = Join-Path $project 'android/src/br/com/tecladowifi'
javac -encoding UTF-8 -d $work "$PSScriptRoot/InputEditingSmoke.java" `
    "$android/ReviewDraft.java" "$android/LiveTextEdit.java"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste do editor Android.' }
java -cp $work br.com.tecladowifi.InputEditingSmoke
if ($LASTEXITCODE) { throw 'Falha no teste do editor Android.' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $compiler /nologo /codepage:65001 "/out:$work\ShortcutSmoke.exe" `
    "$PSScriptRoot\ShortcutSmoke.cs" "$project\windows\Keyboard.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de atalhos Windows.' }
& "$work\ShortcutSmoke.exe"
if ($LASTEXITCODE) { throw 'Falha no teste de atalhos Windows.' }
