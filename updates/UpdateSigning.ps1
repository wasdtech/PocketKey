Add-Type -AssemblyName System.IO.Compression
if ($PSVersionTable.PSEdition -eq 'Core') { Add-Type -AssemblyName System.Security.Cryptography.ProtectedData }
else { Add-Type -AssemblyName System.Security }

function New-OfflineUpdateKey([string] $PrivateKey, [string] $Certificate) {
    if ((Test-Path -LiteralPath $PrivateKey) -or (Test-Path -LiteralPath $Certificate)) {
        throw 'Já existe material de assinatura. Preserve a chave original da distribuição.'
    }
    New-Item -ItemType Directory -Force -Path (Split-Path $PrivateKey), (Split-Path $Certificate) | Out-Null
    $rsa = [System.Security.Cryptography.RSA]::Create(3072)
    try {
        $request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Teclado Wi-Fi Atualizacoes',
            $rsa, [System.Security.Cryptography.HashAlgorithmName]::SHA256,
            [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $now = [DateTimeOffset]::UtcNow
        $cert = $request.CreateSelfSigned($now.AddDays(-1), $now.AddYears(20))
        try {
            $pfx = $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx)
            try {
                $protected = [System.Security.Cryptography.ProtectedData]::Protect($pfx, $null,
                    [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
                [IO.File]::WriteAllBytes($PrivateKey, $protected)
                [IO.File]::WriteAllBytes($Certificate, $cert.RawData)
            } finally { [Array]::Clear($pfx, 0, $pfx.Length) }
        } finally { $cert.Dispose() }
    } finally { $rsa.Dispose() }
}

function Open-OfflineUpdateKey([string] $PrivateKey, [string] $Certificate) {
    $pfx = [System.Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($PrivateKey), $null,
        [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    try {
        $key = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($pfx, '',
            [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
        $public = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($Certificate)
        try {
            if (!$key.HasPrivateKey -or [Convert]::ToBase64String($key.RawData) -cne [Convert]::ToBase64String($public.RawData)) {
                $key.Dispose()
                throw 'A chave privada não é a mesma incorporada no app.'
            }
        } finally { $public.Dispose() }
        return $key
    } finally { [Array]::Clear($pfx, 0, $pfx.Length) }
}

function New-OfflineUpdateManifest([string] $Platform, [string] $Version, [int] $VersionCode, [string] $Installer) {
    $size = (Get-Item -LiteralPath $Installer).Length
    $hash = (Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash.ToLowerInvariant()
    return "format=1`nproduct=tecladowifi`nplatform=$Platform`nversion=$Version`ncode=$VersionCode`nsize=$size`nsha256=$hash`n"
}

function Write-OfflineUpdatePackage([string] $Output, [string] $Platform, [string] $Installer, [string] $Manifest, $Certificate,
    [switch] $TamperedSignature, [switch] $ExtraEntry) {
    $body = [Text.Encoding]::ASCII.GetBytes($Manifest)
    $rsa = [System.Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($Certificate)
    try {
        $signature = $rsa.SignData($body, [System.Security.Cryptography.HashAlgorithmName]::SHA256,
            [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
    } finally { $rsa.Dispose() }
    if ($TamperedSignature) { $signature[0] = $signature[0] -bxor 1 }
    $extension = if ($Platform -eq 'android') { 'apk' } else { 'msi' }
    $stream = [IO.FileStream]::new($Output, [IO.FileMode]::CreateNew)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($entry in @(@{ Name = 'manifest.txt'; Bytes = $body }, @{ Name = 'manifest.sig'; Bytes = $signature })) {
                $file = $zip.CreateEntry($entry.Name).Open()
                try { $file.Write($entry.Bytes, 0, $entry.Bytes.Length) } finally { $file.Dispose() }
            }
            $payload = $zip.CreateEntry("installer.$extension", [IO.Compression.CompressionLevel]::NoCompression).Open()
            try {
                $input = [IO.File]::OpenRead($Installer)
                try { $input.CopyTo($payload) } finally { $input.Dispose() }
            } finally { $payload.Dispose() }
            if ($ExtraEntry) { $null = $zip.CreateEntry('manifest.txt') }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
}
