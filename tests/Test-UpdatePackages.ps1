param([switch] $Published)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
. (Join-Path $project 'updates/UpdateSigning.ps1')
$work = Join-Path $project ('.build/update-test-' + [Guid]::NewGuid().ToString('N'))
$private = Join-Path $work 'test-key.dpapi'
$public = Join-Path $work 'public.cer'
New-OfflineUpdateKey $private $public
$key = Open-OfflineUpdateKey $private $public
$payload = Join-Path $work 'payload'
$modified = Join-Path $work 'modified'
[IO.File]::WriteAllText($payload, 'test-data')
[IO.File]::WriteAllText($modified, 'fake-data')
try {
    foreach ($platform in 'windows', 'android') {
        $manifest = New-OfflineUpdateManifest $platform '0.7.0' 7 $payload
        Write-OfflineUpdatePackage (Join-Path $work "valid-$platform.twupdate") $platform $payload $manifest $key
        Write-OfflineUpdatePackage (Join-Path $work "bad-signature-$platform.twupdate") $platform $payload $manifest $key -TamperedSignature
        Write-OfflineUpdatePackage (Join-Path $work "changed-$platform.twupdate") $platform $modified $manifest $key
        Write-OfflineUpdatePackage (Join-Path $work "extra-entry-$platform.twupdate") $platform $payload $manifest $key -ExtraEntry
        $wrongSize = $manifest.Replace("size=9`n", "size=8`n")
        Write-OfflineUpdatePackage (Join-Path $work "wrong-size-$platform.twupdate") $platform $payload $wrongSize $key
        $wrongProduct = $manifest.Replace("product=tecladowifi`n", "product=unrelated`n")
        Write-OfflineUpdatePackage (Join-Path $work "wrong-product-$platform.twupdate") $platform $payload $wrongProduct $key
        foreach ($old in 5, 6) {
            $olderManifest = New-OfflineUpdateManifest $platform "0.$old.0" $old $payload
            Write-OfflineUpdatePackage (Join-Path $work "old-$platform-$old.twupdate") $platform $payload $olderManifest $key
        }
    }
} finally { $key.Dispose() }
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /codepage:65001 /r:System.IO.Compression.dll "/out:$work\PackageSmoke.exe" `
    "$PSScriptRoot\UpdatePackageSmoke.cs" "$project\windows\OfflineUpdate.cs" "$project\windows\WindowsUpdate.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar verificador Windows.' }
& "$work\PackageSmoke.exe" $work
if ($LASTEXITCODE) { throw 'Falha no verificador Windows.' }
javac -encoding UTF-8 -d $work "$PSScriptRoot/UpdatePackageSmoke.java" "$project/android/src/br/com/tecladowifi/OfflineUpdate.java"
if ($LASTEXITCODE) { throw 'Falha ao compilar verificador Android.' }
java -cp $work br.com.tecladowifi.UpdatePackageSmoke $work
if ($LASTEXITCODE) { throw 'Falha no verificador Android.' }

if ($Published) {
    $dist = Join-Path $project 'dist'
    $trust = Join-Path $project 'updates/update-public.cer'
    $manifest = [xml](Get-Content -LiteralPath (Join-Path $project 'android/AndroidManifest.xml') -Raw)
    $namespace = 'http://schemas.android.com/apk/res/android'
    $parts = [Version]$manifest.DocumentElement.GetAttribute('versionName', $namespace)
    $version = [Version]::new($parts.Major, $parts.Minor, [Math]::Max(0, $parts.Build))
    $code = $manifest.DocumentElement.GetAttribute('versionCode', $namespace)
    & "$work\PackageSmoke.exe" (Join-Path $dist "PocketKey-Windows-$version.twupdate") $work $trust `
        (Join-Path $dist 'PocketKey-Windows.msi') "$version"
    if ($LASTEXITCODE) { throw "Falha ao verificar o pacote MSI da $version." }
    java -cp $work br.com.tecladowifi.UpdatePackageSmoke (Join-Path $dist "PocketKey-Android-$version.twupdate") $work $trust `
        (Join-Path $dist 'PocketKey-Android.apk') "$version" $code
    if ($LASTEXITCODE) { throw "Falha ao verificar o pacote APK da $version." }
}
