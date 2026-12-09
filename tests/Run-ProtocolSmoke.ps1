$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path $project '.build'
$run = Join-Path $work ('protocol-' + [Guid]::NewGuid().ToString('N'))
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
New-Item -ItemType Directory $run, (Join-Path $run 'classes') | Out-Null

Copy-Item -LiteralPath (Join-Path $work 'QRCoder.dll') -Destination $run
& $compiler /nologo /codepage:65001 /r:System.Security.dll "/out:$run\SmokeServer.exe" "/r:$run\QRCoder.dll" `
    "$PSScriptRoot\SmokeServer.cs" "$project\windows\Receiver.cs" "$project\windows\PairingStore.cs" `
    "$project\windows\Keyboard.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o receptor de teste.' }
javac -encoding UTF-8 -cp "$work/zxing.jar" -d "$run/classes" "$PSScriptRoot/SmokeClient.java" `
    "$PSScriptRoot/android/util/Base64.java" "$project/android/src/br/com/tecladowifi/Connection.java" `
    "$project/android/src/br/com/tecladowifi/TrustedPc.java" "$project/android/src/br/com/tecladowifi/ReviewDraft.java"
if ($LASTEXITCODE) { throw 'Falha ao compilar o cliente de teste.' }

$server = Start-Process -FilePath "$run\SmokeServer.exe" -ArgumentList "`"$run`"" `
    -RedirectStandardOutput "$run/out" -RedirectStandardError "$run/err" -WindowStyle Hidden -PassThru
$clientStatus = 1
try {
    for ($wait = 0; $wait -lt 60 -and !(Test-Path "$run/declined.png") -and !$server.HasExited; $wait++) {
        Start-Sleep -Milliseconds 100
    }
    if (Test-Path "$run/declined.png") {
        java -cp "$work/zxing.jar;$run/classes" br.com.tecladowifi.SmokeClient $run
        $clientStatus = $LASTEXITCODE
    }
} finally { New-Item -ItemType File "$run/stop.txt" | Out-Null }
$server.WaitForExit(5000) | Out-Null
$received = Get-Content "$run/out" -Encoding UTF8
$errors = Get-Content "$run/err" -Encoding UTF8
$received
$errors
$review = 'Cafe' + [char]0x0301 + ' ' + [char]::ConvertFromUtf32(0x1F469) + [char]::ConvertFromUtf32(0x1F3FD) + [char]0x200D + [char]::ConvertFromUtf32(0x1F4BB) + "`nlinha 2"
$expected = @('0:ZGlnaXRhw6fDo28sIMOnIGUgYcOnw6NvIPCfmYI=', '1:', '2:',
    ('0:' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($review))),
    '4:VEFC', '4:Q1RSTF9a', '4:Q1RSTF9Y', '4:Q1RSTF9Z', '0:cmVjb25lY3RvdQ==', '0:QURNSU4=', '0:QkxPUVVFQURP', 'LEGACY FALLBACK OK', 'RESTART OK')
if ($clientStatus -or !$server.HasExited -or $server.ExitCode -or $errors -or
    @($expected | Where-Object { $_ -cnotin $received }).Count -or
    @($received | Where-Object { $_ -match '^[0124]:' }).Count -ne 12) {
    throw 'Falha no teste de protocolo.'
}
