# Draws the Radio logo from src\logo.jpg onto a white rounded square
# at every icon size and packs them into src\radio.ico. Also writes docs\logo-256.png.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent

$script:art = [System.Drawing.Image]::FromFile((Join-Path $PSScriptRoot 'logo.jpg'))

function Draw-Logo([int]$n) {
    $bmp = New-Object System.Drawing.Bitmap $n, $n, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $stroke = [Math]::Max(1.0, $n / 40.0)                # thin outline, never under 1px
    $inset  = $stroke / 2 + [Math]::Max(0.5, $n / 64.0)
    $size   = $n - 2 * $inset
    $r      = $size * 0.24                                 # corner radius
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $path.AddArc($inset, $inset, $d, $d, 180, 90)
    $path.AddArc($inset + $size - $d, $inset, $d, $d, 270, 90)
    $path.AddArc($inset + $size - $d, $inset + $size - $d, $d, $d, 0, 90)
    $path.AddArc($inset, $inset + $size - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $g.FillPath([System.Drawing.Brushes]::White, $path)

    # the artwork: src\logo.jpg (white background, R with the red dot), clipped to the rounded square
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.SetClip($path)
    $art = $size * 0.86; $o = $inset + ($size - $art) / 2   # a little padding inside the rounded square
    $g.DrawImage($script:art, (New-Object System.Drawing.RectangleF $o, ($o + $size * 0.005), $art, $art))
    $g.ResetClip()
    if ($n -le 24) { $g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(40, 0, 0, 0)), 1), $path) }  # faint edge at tiny sizes so it shows on light taskbars
    $g.Dispose()
    return $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) { $bmp = Draw-Logo $s; $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); if ($s -eq 256) { $bmp.Save("$root\docs\logo-256.png", [System.Drawing.Imaging.ImageFormat]::Png); $big = Draw-Logo 512; $big.Save("$root\docs\logo.png", [System.Drawing.Imaging.ImageFormat]::Png); $big.Dispose() }; $bmp.Dispose(); ,$ms.ToArray() }

# ICO container: header, one directory entry per size, then the PNG images
$out = New-Object System.IO.MemoryStream; $w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush(); [System.IO.File]::WriteAllBytes("$root\src\radio.ico", $out.ToArray())
Write-Host "Wrote src\radio.ico ($($sizes -join ', ') px) and docs\logo-256.png"
