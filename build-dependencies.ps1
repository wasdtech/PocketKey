$dependencyManifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dependencies.json') -Raw | ConvertFrom-Json

function Get-VerifiedDependency([string] $Directory, [string] $Name) {
    $entry = $dependencyManifest.PSObject.Properties[$Name]
    if (!$entry) { throw "Dependência sem registro: $Name" }
    $destination = Join-Path $Directory $Name
    $fileToVerify = $destination
    $download = !(Test-Path -LiteralPath $destination -PathType Leaf)
    if ($download) {
        $fileToVerify = "$destination.$([Guid]::NewGuid().ToString('N')).part"
    }
    try {
        if ($download) { Invoke-WebRequest -UseBasicParsing -Uri $entry.Value.url -OutFile $fileToVerify }
        if ((Get-FileHash -LiteralPath $fileToVerify -Algorithm SHA256).Hash -ine $entry.Value.sha256) {
            throw "SHA-256 inesperado para $Name. Confira o cache e a origem antes de compilar."
        }
        if ($download) { Move-Item -LiteralPath $fileToVerify -Destination $destination }
        return $destination
    } finally {
        if ($download -and (Test-Path -LiteralPath $fileToVerify -PathType Leaf)) {
            Remove-Item -LiteralPath $fileToVerify
        }
    }
}
