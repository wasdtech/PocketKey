$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
. (Join-Path $project 'build-dependencies.ps1')
$work = Join-Path $project ('.build/integrity-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
$copies = 'zxing.jar', 'qrcoder.zip', 'QRCoder-LICENSE.txt', 'ZXing-LICENSE.txt'
foreach ($name in $copies) {
    Copy-Item -LiteralPath (Join-Path $project ".build/$name") -Destination $work
    $null = Get-VerifiedDependency -Directory $work -Name $name
}
[System.IO.File]::AppendAllText((Join-Path $work 'zxing.jar'), 'alterado para teste')
$rejected = $false
try { $null = Get-VerifiedDependency -Directory $work -Name 'zxing.jar' }
catch { if ($_.Exception.Message -notmatch 'SHA-256') { throw }; $rejected = $true }
if (!$rejected) { throw 'A dependência alterada foi aceita.' }
Write-Output 'Hashes esperados verificados e dependência alterada rejeitada.'
