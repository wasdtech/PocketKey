$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$work = Join-Path $project ('.build/strings-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null

# Chaves usadas no código: todo literal em CamelCase das telas precisa existir nas tabelas de idioma.
$technical = @('PocketKey', 'TecladoWiFi', 'Receiver', 'UpgradeCode', 'ProductVersion')
function Write-UsedKeys([string[]] $Files, [string] $Output) {
    $keys = foreach ($file in $Files) {
        [regex]::Matches([IO.File]::ReadAllText($file), '"([A-Z][a-z][A-Za-z0-9]*)"') | ForEach-Object { $_.Groups[1].Value }
    }
    $keys | Sort-Object -Unique | Where-Object { $_ -notin $technical } | Set-Content -LiteralPath $Output -Encoding Ascii
}
$windows = Join-Path $project 'windows'
$android = Join-Path $project 'android/src/br/com/tecladowifi'
Write-UsedKeys (@('App.cs', 'Receiver.cs', 'WindowsUpdate.cs', 'OfflineUpdate.cs', 'Setup.cs') | ForEach-Object { Join-Path $windows $_ }) "$work/windows-keys.txt"
Write-UsedKeys (@('MainActivity.java', 'UpdateActivity.java', 'UpdateInstallReceiver.java', 'RemoteKey.java', 'OfflineUpdate.java') |
    ForEach-Object { Join-Path $android $_ }) "$work/android-keys.txt"

$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /codepage:65001 "/out:$work\StringsSmoke.exe" "$PSScriptRoot\StringsSmoke.cs" "$windows\Strings.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de idiomas do Windows.' }
& "$work\StringsSmoke.exe" "$work/windows-keys.txt"
if ($LASTEXITCODE) { throw 'Falha nas tabelas de idioma do Windows.' }

javac -encoding UTF-8 -d $work "$PSScriptRoot/StringsSmoke.java" "$android/Strings.java"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de idiomas do Android.' }
java -cp $work br.com.tecladowifi.StringsSmoke "$work/android-keys.txt"
if ($LASTEXITCODE) { throw 'Falha nas tabelas de idioma do Android.' }
