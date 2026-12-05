$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path $project '.build/qr-test-classes'
$zxing = Join-Path $project '.build/zxing.jar'
New-Item -ItemType Directory -Force -Path $work | Out-Null
javac -encoding UTF-8 -cp $zxing -d $work "$PSScriptRoot/QrFrameSmoke.java" `
    "$project/android/src/br/com/tecladowifi/QrFrameDecoder.java"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de QR.' }
java -cp "$work;$zxing" br.com.tecladowifi.QrFrameSmoke
if ($LASTEXITCODE) { throw 'Falha no teste de QR.' }
