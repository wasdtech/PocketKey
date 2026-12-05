param([string] $AndroidSdk = $env:ANDROID_HOME)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'UpdateSigning.ps1')
$project = Split-Path $PSScriptRoot
$dist = Join-Path $project 'dist'
$manifest = [xml](Get-Content -LiteralPath (Join-Path $project 'android/AndroidManifest.xml') -Raw)
$androidNamespace = 'http://schemas.android.com/apk/res/android'
$androidVersion = $manifest.DocumentElement.GetAttribute('versionName', $androidNamespace)
$parts = [Version]$androidVersion
$version = [Version]::new($parts.Major, $parts.Minor, [Math]::Max(0, $parts.Build)).ToString()
$code = [int]$manifest.DocumentElement.GetAttribute('versionCode', $androidNamespace)
if (!$AndroidSdk) { $AndroidSdk = Join-Path $env:LOCALAPPDATA 'Android/Sdk' }
$sdkTools = Join-Path $AndroidSdk 'build-tools/36.0.0'
$apk = Join-Path $dist 'PocketKey-Android.apk'
$msi = Join-Path $dist 'PocketKey-Windows.msi'
$package = & (Join-Path $sdkTools 'aapt2.exe') dump badging $apk | Select-String '^package:'
if ($LASTEXITCODE -or "$package" -notmatch "name='br\.com\.tecladowifi' versionCode='$code' versionName='$([regex]::Escape($androidVersion))'") {
    throw 'O APK não corresponde à versão de lançamento. Execute o build antes de empacotar.'
}
$signature = & (Join-Path $sdkTools 'apksigner.bat') verify --print-certs $apk
if ($LASTEXITCODE -or $signature -notcontains 'Signer #1 certificate SHA-256 digest: d4e7f218b6b458618481ebd7d5edd1fe43cd8f44bc11d5410315231c2d930cfc') {
    throw 'O APK não tem o certificado de distribuição do PocketKey.'
}
$installerDb = New-Object -ComObject WindowsInstaller.Installer
$database = $installerDb.OpenDatabase($msi, 0)
function Get-MsiProperty([string] $name) {
    $view = $database.OpenView(('SELECT `Value` FROM `Property` WHERE `Property` = ''{0}''' -f $name))
    try {
        $null = $view.Execute()
        $row = $view.Fetch()
        if ($row) { return $row.StringData(1) }
    } finally { $null = $view.Close() }
}
if ((Get-MsiProperty 'UpgradeCode') -ne '{60F8B419-D03B-4A1C-A458-82D8335C06D3}' -or
    (Get-MsiProperty 'ProductVersion') -ne $version) { throw 'O MSI não corresponde ao produto ou à versão de lançamento.' }
$key = Open-OfflineUpdateKey (Join-Path $project '.signing/update-key.dpapi') (Join-Path $PSScriptRoot 'update-public.cer')
try {
    foreach ($platform in 'windows', 'android') {
        $extension = if ($platform -eq 'windows') { 'msi' } else { 'apk' }
        $name = if ($platform -eq 'windows') { 'Windows' } else { 'Android' }
        $installer = Join-Path $dist "PocketKey-$name.$extension"
        if ((Get-Item -LiteralPath $installer).Length -gt 32MB) { throw "Instalador grande demais: $installer" }
        $metadata = New-OfflineUpdateManifest $platform $version $code $installer
        $output = Join-Path $dist "PocketKey-$name-$version.twupdate"
        $temporary = "$output.$([Guid]::NewGuid().ToString('N')).part"
        try {
            Write-OfflineUpdatePackage $temporary $platform $installer $metadata $key
            Move-Item -LiteralPath $temporary -Destination $output -Force
        } finally {
            if (Test-Path -LiteralPath $temporary -PathType Leaf) { Remove-Item -LiteralPath $temporary }
        }
        Write-Output (Split-Path $output -Leaf)
    }
} finally { $key.Dispose() }

Set-Content -LiteralPath (Join-Path $dist 'version.txt') -Value $version -Encoding ascii
$assets = @('PocketKey-Windows.msi', 'PocketKey-Windows.exe', 'PocketKey-Android.apk',
    "PocketKey-Windows-$version.twupdate", "PocketKey-Android-$version.twupdate", 'PocketKey-All-Release.cdx.json', 'version.txt')
$assets | ForEach-Object {
    (Get-FileHash -LiteralPath (Join-Path $dist $_)).Hash.ToLowerInvariant() + '  ' + $_
} | Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
