param([switch] $AdministrativeExtract)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$dist = Join-Path $project 'dist'
$msi = Join-Path $dist 'PocketKey-Windows.msi'
$setup = Join-Path $dist 'PocketKey-Windows.exe'
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = $installer.OpenDatabase($msi, 0)

function Read-MsiValues([string] $Query) {
    $view = $database.OpenView($Query)
    try {
        $null = $view.Execute()
        while ($record = $view.Fetch()) { $record.StringData(1) }
    } finally { $null = $view.Close() }
}

if (Read-MsiValues 'SELECT `Value` FROM `Property` WHERE `Property` = ''ALLUSERS''') {
    throw 'O pacote precisa instalar por usuário.'
}
$android = [xml](Get-Content -LiteralPath (Join-Path $project 'android/AndroidManifest.xml') -Raw)
$parts = [Version]$android.DocumentElement.GetAttribute('versionName', 'http://schemas.android.com/apk/res/android')
$version = [Version]::new($parts.Major, $parts.Minor, [Math]::Max(0, $parts.Build))
if ((Read-MsiValues 'SELECT `Value` FROM `Property` WHERE `Property` = ''ProductVersion''') -ne "$version") {
    throw 'A versão do MSI difere do APK.'
}
if ((Read-MsiValues 'SELECT `Value` FROM `Property` WHERE `Property` = ''ProductName''') -ne 'PocketKey' -or
    (Read-MsiValues 'SELECT `Value` FROM `Property` WHERE `Property` = ''UpgradeCode''') -ne '{60F8B419-D03B-4A1C-A458-82D8335C06D3}') {
    throw 'O MSI deve usar a marca PocketKey e manter a identidade de atualização anterior.'
}
if ((Read-MsiValues 'SELECT `Directory_Parent` FROM `Directory` WHERE `Directory` = ''UserPrograms''') -ne 'LocalAppDataFolder') {
    throw 'O pacote precisa preservar o caminho no perfil local.'
}
$files = @(Read-MsiValues 'SELECT `File` FROM `File`')
if (@('DesktopExe', 'QrLibrary', 'QrLicense', 'PocketKeyLicense' | Where-Object { $_ -notin $files }).Count -or
    (Read-MsiValues 'SELECT `Version` FROM `File` WHERE `File` = ''DesktopExe''') -ne "$version.0") {
    throw 'O MSI precisa conter os arquivos do app e uma versão que substitua o executável anterior.'
}
$shortcut = Read-MsiValues 'SELECT `Shortcut` FROM `Shortcut` WHERE `Directory_` = ''ProgramMenuFolder'''
if ($shortcut -ne 'StartMenuShortcut' -or
    (Read-MsiValues 'SELECT `Name` FROM `Shortcut` WHERE `Shortcut` = ''StartMenuShortcut''') -notmatch '(?:^|\|)PocketKey$' -or
    !(Read-MsiValues 'SELECT `FileKey` FROM `RemoveFile` WHERE `FileKey` = ''LegacyShortcut''') -or
    !(Read-MsiValues 'SELECT `UpgradeCode` FROM `Upgrade`') -or
    !(Read-MsiValues 'SELECT `Action` FROM `InstallExecuteSequence` WHERE `Action` = ''RemoveExistingProducts''')) {
    throw 'O MSI precisa migrar o atalho e registrar a atualização.'
}
$registrations = @(Read-MsiValues 'SELECT `Key` FROM `Registry`')
if ($registrations -notcontains 'Software\TecladoWiFi\Installer' -or $registrations.Count -ne 1) {
    throw 'Registro inesperado no MSI.'
}

$assembly = [System.Reflection.Assembly]::LoadFile($setup)
$payload = $assembly.GetManifestResourceStream('PocketKey-Windows.msi')
if (!$payload) { throw 'O EXE não contém o MSI.' }
$sha = [System.Security.Cryptography.SHA256]::Create()
try { $embeddedHash = [BitConverter]::ToString($sha.ComputeHash($payload)).Replace('-', '') }
finally { $payload.Dispose(); $sha.Dispose() }
if ($embeddedHash -ne (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash) {
    throw 'O EXE não carrega o mesmo pacote MSI.'
}
Write-Output 'MSI por usuário, versão, atalho, upgrade e identidade do instalador EXE verificados.'

if ($AdministrativeExtract) {
    $work = Join-Path $project ('.build/msi-image-' + [Guid]::NewGuid().ToString('N'))
    $target = Join-Path $work 'extracted'
    $log = Join-Path $work 'extract.log'
    New-Item -ItemType Directory $target -Force | Out-Null
    $process = Start-Process -FilePath (Join-Path $env:WINDIR 'System32/msiexec.exe') -WindowStyle Hidden -Wait -PassThru `
        -ArgumentList "/a `"$msi`" /qn /norestart TARGETDIR=`"$target`" /l*v `"$log`""
    if ($process.ExitCode -ne 0) { throw "A extração deu código $($process.ExitCode). Veja $log." }
    $contents = @(Get-ChildItem -LiteralPath $target -Recurse -File | ForEach-Object Name)
    if (@('TecladoWiFi.exe', 'QRCoder.dll', 'QRCoder-LICENSE.txt', 'PocketKey-LICENSE.txt' | Where-Object { $_ -notin $contents }).Count) {
        throw 'A imagem extraída não contém todos os arquivos publicados.'
    }
    Write-Output 'Windows Installer extraiu o executável, a biblioteca e a licença sem instalar o app no perfil atual.'
}
