param(
    [string] $AndroidSdk = $env:ANDROID_HOME,
    [ValidateSet('All', 'Windows', 'Android')] [string] $Target = 'All',
    [ValidateSet('Release', 'Development')] [string] $SigningMode = 'Release'
)

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$work = Join-Path $project '.build'
$dist = Join-Path $project 'dist'
$staging = Join-Path $work ('build-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $work, $dist, $staging | Out-Null
. (Join-Path $project 'build-dependencies.ps1')
$manifest = Join-Path $project 'android/AndroidManifest.xml'
$releaseVersion = ([xml](Get-Content -LiteralPath $manifest -Raw)).DocumentElement.GetAttribute('versionName', 'http://schemas.android.com/apk/res/android')
$versionParts = [Version]$releaseVersion
$msiVersion = [Version]::new($versionParts.Major, $versionParts.Minor, [Math]::Max(0, $versionParts.Build))
$updateCertificate = Join-Path $project 'updates/update-public.cer'
if (!(Test-Path -LiteralPath $updateCertificate -PathType Leaf)) { throw 'O certificado público do atualizador está ausente.' }
$components = @()

function Invoke-BuildTool {
    param([string] $Tool, [Parameter(ValueFromRemainingArguments)] [string[]] $Arguments)
    # Avisos em stderr (javac, apksigner) não podem encerrar o build quando a saída é redirecionada no
    # PowerShell 5.1; o resultado é julgado só pelo código de saída.
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Tool @Arguments 2>&1 | ForEach-Object { "$_" } } finally { $ErrorActionPreference = $previous }
    if ($LASTEXITCODE -ne 0) { throw "$Tool retornou $LASTEXITCODE" }
}

if ($Target -ne 'Android') {
    $package = Get-VerifiedDependency $work 'qrcoder.zip'
    $components += $dependencyManifest.'qrcoder.zip'
    $license = Get-VerifiedDependency $work 'QRCoder-LICENSE.txt'
    Expand-Archive -LiteralPath $package -DestinationPath (Join-Path $staging 'qrcoder')
    $qrcoder = Join-Path $staging 'qrcoder/lib/net40/QRCoder.dll'
    Copy-Item -LiteralPath $qrcoder -Destination $work -Force
    Copy-Item -LiteralPath $qrcoder, $license -Destination $staging
    $projectLicense = Join-Path $project 'LICENSE'
    Copy-Item -LiteralPath $projectLicense -Destination (Join-Path $staging 'PocketKey-LICENSE.txt')
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    $app = Join-Path $staging 'TecladoWiFi.exe'
    $versionInfo = Join-Path $staging 'ReleaseVersion.cs'
    @("[assembly: System.Reflection.AssemblyFileVersion(`"$msiVersion.0`")]", '[assembly: System.Reflection.AssemblyTitle("PocketKey")]') |
        Set-Content -LiteralPath $versionInfo -Encoding Ascii
    $appManifest = Join-Path $project 'windows/app.manifest'
    $appIcon = Join-Path $project 'windows/pocketkey.ico'
    Copy-Item -LiteralPath $appIcon -Destination $staging
    $appArguments = @('/nologo', '/target:winexe', '/codepage:65001', '/r:System.Security.dll', "/out:$app", "/r:$qrcoder",
        '/r:System.IO.Compression.dll', "/resource:$updateCertificate,TecladoWiFi.UpdatePublic.cer", "/resource:$appIcon,TecladoWiFi.Icon.ico",
        "/resource:$projectLicense,TecladoWiFi.License.txt", "/resource:$license,TecladoWiFi.QRCoderLicense.txt",
        "/win32icon:$appIcon", "/win32manifest:$appManifest", $versionInfo,
        (Join-Path $project 'windows/App.cs'), (Join-Path $project 'windows/Strings.cs'), (Join-Path $project 'windows/Receiver.cs'),
        (Join-Path $project 'windows/Keyboard.cs'), (Join-Path $project 'windows/PairingStore.cs'), (Join-Path $project 'windows/NetworkCheck.cs'),
        (Join-Path $project 'windows/OfflineUpdate.cs'), (Join-Path $project 'windows/WindowsUpdate.cs'))
    Invoke-BuildTool $compiler @appArguments
    $wixPackage = Get-VerifiedDependency $work 'wix.5.0.2.zip'
    $wixFiles = Join-Path $staging 'wix'
    Expand-Archive -LiteralPath $wixPackage -DestinationPath $wixFiles
    $wix = Join-Path $wixFiles 'tools/net6.0/any/wix.dll'
    $msi = Join-Path $staging 'PocketKey-Windows.msi'
    Invoke-BuildTool 'dotnet' '--roll-forward' 'Major' $wix 'build' '-arch' 'x86' '-d' "ProductVersion=$msiVersion" `
        '-d' "PayloadDir=$staging" '-intermediateFolder' (Join-Path $staging 'wix-intermediates') `
        '-o' $msi (Join-Path $project 'windows/Installer.wxs')
    $setup = Join-Path $staging 'PocketKey-Windows.exe'
    $setupArguments = @('/nologo', '/target:winexe', '/codepage:65001', "/out:$setup", "/win32icon:$appIcon",
        "/resource:$msi,PocketKey-Windows.msi", (Join-Path $project 'windows/Setup.cs'), (Join-Path $project 'windows/Strings.cs'))
    Invoke-BuildTool $compiler @setupArguments
}

if ($Target -ne 'Windows') {
    if (!$AndroidSdk) { $AndroidSdk = Join-Path $env:LOCALAPPDATA 'Android/Sdk' }
    $tools = Join-Path $AndroidSdk 'build-tools/36.0.0'
    $platform = Join-Path $AndroidSdk 'platforms/android-35/android.jar'
    if (!(Test-Path -LiteralPath $platform) -or !(Test-Path -LiteralPath (Join-Path $tools 'aapt2.exe'))) {
        throw 'Configure o Android SDK com a plataforma 35 e Build Tools 36.0.0.'
    }
    $zxing = Get-VerifiedDependency $work 'zxing.jar'
    $components += $dependencyManifest.'zxing.jar'
    $zxingLicense = Get-VerifiedDependency $work 'ZXing-LICENSE.txt'
    $classes = Join-Path $staging 'classes'
    $dex = Join-Path $staging 'dex'
    $assets = Join-Path $staging 'assets'
    New-Item -ItemType Directory -Force -Path $classes, $dex, $assets | Out-Null
    Copy-Item -LiteralPath $zxingLicense -Destination $assets
    Copy-Item -LiteralPath (Join-Path $project 'LICENSE') -Destination (Join-Path $assets 'PocketKey-LICENSE.txt')
    Copy-Item -LiteralPath $updateCertificate -Destination $assets
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $project 'android/src') -Recurse -Filter '*.java' |
        ForEach-Object { $_.FullName })
    Invoke-BuildTool 'javac' '--release' '8' '-Xlint:-options' '-encoding' 'UTF-8' '-classpath' "$platform;$zxing" '-d' $classes @sources
    $jar = Join-Path $staging 'classes.jar'
    Invoke-BuildTool 'jar' 'cf' $jar '-C' $classes '.'
    Invoke-BuildTool (Join-Path $tools 'd8.bat') '--release' '--min-api' '23' '--lib' $platform '--output' $dex $jar $zxing
    $unsigned = Join-Path $staging 'unsigned.apk'
    $aligned = Join-Path $staging 'aligned.apk'
    $aapt = Join-Path $tools 'aapt2.exe'
    $resources = Join-Path $staging 'resources.zip'
    Invoke-BuildTool $aapt 'compile' '--dir' (Join-Path $project 'android/res') '-o' $resources
    Invoke-BuildTool $aapt 'link' '-I' $platform '--manifest' $manifest '-A' $assets '-o' $unsigned $resources
    Invoke-BuildTool 'jar' 'uf' $unsigned '-C' $dex 'classes.dex'
    Invoke-BuildTool (Join-Path $tools 'zipalign.exe') '-f' '-p' '4' $unsigned $aligned
    if ($SigningMode -eq 'Release') {
        $key = $env:TECLADOWIFI_RELEASE_KEYSTORE
        $passwordFile = $env:TECLADOWIFI_RELEASE_PASSWORD_FILE
        # A chave fica em .signing, junto da chave de atualização, e nunca em .build, que é cache descartável.
        if (!$key) { $key = Join-Path $project '.signing/apk-release.p12' }
        if (!$passwordFile) { $passwordFile = Join-Path $project '.signing/apk-release-password.txt' }
        if (!(Test-Path -LiteralPath $key -PathType Leaf) -or !(Test-Path -LiteralPath $passwordFile -PathType Leaf)) {
            throw 'A chave original do APK não está em .signing\apk-release.p12. Restaure-a do backup ou configure TECLADOWIFI_RELEASE_KEYSTORE e TECLADOWIFI_RELEASE_PASSWORD_FILE.'
        }
        $apk = Join-Path $staging 'PocketKey-Android.apk'
    } else {
        $key = Join-Path $work 'development.p12'
        $passwordFile = Join-Path $work 'development-password.txt'
        if (!(Test-Path -LiteralPath $key)) {
            Set-Content -LiteralPath $passwordFile -Encoding Ascii -Value ([Guid]::NewGuid().ToString('N'))
            Invoke-BuildTool 'keytool' '-genkeypair' '-keystore' $key '-storetype' 'PKCS12' '-alias' 'tecladowifi' `
                '-keyalg' 'RSA' '-keysize' '2048' '-validity' '10000' '-dname' 'CN=Teclado Wi-Fi Development' '-storepass:file' $passwordFile
        }
        $apk = Join-Path $staging 'PocketKey-Android-Development.apk'
    }
    $signer = Join-Path $tools 'apksigner.bat'
    Invoke-BuildTool $signer 'sign' '--ks' $key '--ks-pass' "file:$passwordFile" `
        '--v4-signing-enabled' 'false' '--out' $apk $aligned
    $signature = Invoke-BuildTool $signer 'verify' '--verbose' '--print-certs' $apk
    if ($SigningMode -eq 'Release' -and $signature -notcontains 'Signer #1 certificate SHA-256 digest: d4e7f218b6b458618481ebd7d5edd1fe43cd8f44bc11d5410315231c2d930cfc') {
        throw 'O certificado do APK difere do certificado publicado. O instalador existente foi preservado.'
    }
    $signature | Where-Object { $_ -notmatch 'SHA-1|MD5' }
}

foreach ($artifact in @($setup, $msi, $apk) | Where-Object { $_ }) {
    Copy-Item -LiteralPath $artifact -Destination $dist -Force
}

$sbom = @{
    bomFormat = 'CycloneDX'
    specVersion = '1.6'
    version = 1
    metadata = @{ component = @{
        type = 'application'
        name = 'PocketKey'
        version = $releaseVersion
    } }
    components = @($components | ForEach-Object {
        $item = @{
            type = 'library'
            name = $_.name
            version = $_.version
            purl = $_.id
            hashes = @(@{ alg = 'SHA-256'; content = $_.sha256 })
            licenses = @(@{ license = @{ id = $_.license } })
        }
        if ($_.group) { $item.group = $_.group }
        $item
    })
}
$sbomFile = Join-Path $dist "PocketKey-$Target-$SigningMode.cdx.json"
$sbom | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $sbomFile -Encoding UTF8
