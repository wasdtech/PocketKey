# Gera windows/pocketkey.ico com o mesmo desenho do ícone Android (android/res/drawable/pocketkey_icon.xml).
# Tamanhos até 128 px ficam em BMP de 32 bits, lidos por qualquer versão do Windows e do System.Drawing;
# 256 px fica em PNG, como o Windows espera para o ícone grande.
param([string] $Output = (Join-Path $PSScriptRoot 'pocketkey.ico'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundRect([float] $x, [float] $y, [float] $w, [float] $h, [float] $r) {
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconBitmap([int] $size) {
    $bitmap = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $k = $size / 48.0
    $ink = [Drawing.Color]::FromArgb(255, 0x11, 0x1A, 0x22)
    $mint = [Drawing.Color]::FromArgb(255, 0x91, 0xF1, 0xCD)

    # Fundo: quadrado arredondado. Nos tamanhos pequenos ocupa a área toda para não sumir na barra de tarefas.
    $inset = if ($size -le 24) { 0.5 } else { 2 * $k }
    $background = New-RoundRect $inset $inset ($size - 2 * $inset) ($size - 2 * $inset) ([Math]::Max(2.5, 8 * $k))
    $g.FillPath((New-Object Drawing.SolidBrush $ink), $background)

    if ($size -le 20) {
        # Em 16 e 20 px o desenho é feito pixel a pixel: o traço suavizado viraria uma mancha.
        $g.SmoothingMode = 'None'; $g.PixelOffsetMode = 'None'
        $brush = New-Object Drawing.SolidBrush $mint
        if ($size -eq 16) { $l = 2; $r = 13; $t = 4; $b = 11; $keyRow = 6; $keyX = 4, 6, 9, 11; $space = 9; $sl = 5; $sr = 10 }
        else { $l = 3; $r = 16; $t = 5; $b = 14; $keyRow = 8; $keyX = 5, 8, 11, 14; $space = 11; $sl = 6; $sr = 13 }
        $g.FillRectangle($brush, $l + 1, $t, $r - $l - 1, 1)
        $g.FillRectangle($brush, $l + 1, $b, $r - $l - 1, 1)
        $g.FillRectangle($brush, $l, $t + 1, 1, $b - $t - 1)
        $g.FillRectangle($brush, $r, $t + 1, 1, $b - $t - 1)
        foreach ($x in $keyX) { $g.FillRectangle($brush, $x, $keyRow, 1, 1) }
        $g.FillRectangle($brush, $sl, $space, $sr - $sl + 1, 1)
        $g.Dispose()
        return $bitmap
    }

    # Teclado: contorno, teclas e barra de espaço.
    $stroke = [Math]::Max(1.25, 2.5 * $k)
    $pen = New-Object Drawing.Pen $mint, $stroke
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $outline = New-RoundRect (9 * $k) (15 * $k) (30 * $k) (18 * $k) ([Math]::Max(1.5, 4 * $k))
    $g.DrawPath($pen, $outline)
    $keys = if ($size -le 20) { @(16, 24, 32) } else { @(15, 21, 27, 33) }
    $brush = New-Object Drawing.SolidBrush $mint
    $dot = [Math]::Max(1.4, 2.6 * $k)
    foreach ($x in $keys) {
        $g.FillEllipse($brush, ($x + 0.5) * $k - $dot / 2, 21 * $k - $dot / 2, $dot, $dot)
    }
    $g.DrawLine($pen, 17 * $k, 27 * $k, 31 * $k, 27 * $k)
    $g.Dispose()
    return $bitmap
}

function Get-BmpEntry([Drawing.Bitmap] $bitmap) {
    $size = $bitmap.Width
    $stream = New-Object IO.MemoryStream
    $writer = New-Object IO.BinaryWriter $stream
    # BITMAPINFOHEADER: a altura conta a imagem e a máscara AND.
    $writer.Write([int]40); $writer.Write([int]$size); $writer.Write([int]($size * 2))
    $writer.Write([int16]1); $writer.Write([int16]32); $writer.Write([int]0)
    $maskStride = [int]([Math]::Ceiling($size / 32.0) * 4)
    $writer.Write([int]($size * $size * 4 + $maskStride * $size))
    $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0)
    for ($y = $size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $size; $x++) {
            $c = $bitmap.GetPixel($x, $y)
            $writer.Write([byte]$c.B); $writer.Write([byte]$c.G); $writer.Write([byte]$c.R); $writer.Write([byte]$c.A)
        }
    }
    # Máscara AND: transparência vem do canal alfa; pixels totalmente transparentes ficam marcados para Windows antigos.
    for ($y = $size - 1; $y -ge 0; $y--) {
        $row = New-Object byte[] $maskStride
        for ($x = 0; $x -lt $size; $x++) {
            if ($bitmap.GetPixel($x, $y).A -eq 0) { $row[[int][Math]::Floor($x / 8)] = $row[[int][Math]::Floor($x / 8)] -bor (0x80 -shr ($x % 8)) }
        }
        $writer.Write($row)
    }
    $writer.Flush()
    # A vírgula impede o PowerShell de desmontar o byte[] em uma lista de objetos.
    return ,$stream.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$entries = foreach ($size in $sizes) {
    $bitmap = New-IconBitmap $size
    if ($size -eq 256) {
        $png = New-Object IO.MemoryStream
        $bitmap.Save($png, [Drawing.Imaging.ImageFormat]::Png)
        $data = $png.ToArray()
    } else {
        $data = Get-BmpEntry $bitmap
    }
    $bitmap.Dispose()
    [pscustomobject]@{ Size = $size; Data = [byte[]]$data }
}

$file = New-Object IO.MemoryStream
$writer = New-Object IO.BinaryWriter $file
$writer.Write([int16]0); $writer.Write([int16]1); $writer.Write([int16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($entry in $entries) {
    $dimension = if ($entry.Size -ge 256) { 0 } else { $entry.Size }
    $writer.Write([byte]$dimension); $writer.Write([byte]$dimension); $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([int16]1); $writer.Write([int16]32)
    $writer.Write([int]$entry.Data.Length); $writer.Write([int]$offset)
    $offset += $entry.Data.Length
}
foreach ($entry in $entries) { $writer.Write($entry.Data) }
$writer.Flush()
[IO.File]::WriteAllBytes($Output, $file.ToArray())
Write-Output "$Output ($($entries.Count) tamanhos, $([Math]::Round($file.Length / 1kb)) KB)"
