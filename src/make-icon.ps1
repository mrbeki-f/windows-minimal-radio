# Draws the Radio logo (white rounded square, geometric "R", red dot notched into the R's top-left corner)
# at every icon size and packs them into src\radio.ico. Also writes docs\logo-256.png.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent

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
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 0x14, 0x14, 0x14)), $stroke
    if ($n -le 24) { $g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(40, 0, 0, 0)), 1), $path) }  # faint edge only at tiny sizes, so it doesn't vanish on light taskbars

    # the R: a geometric sans letter drawn as one even-weight line (64-unit grid, scaled to n)
    $k = $n / 64.0
    $pen2 = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 0x14, 0x14, 0x14)), ([single]([Math]::Max(1.6, 6 * $k)))
    $pen2.LineJoin = 'Miter'
    $rp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $rp.AddLine((23 * $k), (48 * $k), (23 * $k), (16 * $k))
    $rp.AddLine((23 * $k), (16 * $k), (34 * $k), (16 * $k))
    $rp.AddArc((26 * $k), (16 * $k), (16 * $k), (16 * $k), -90, 180)
    $rp.AddLine((34 * $k), (32 * $k), (23 * $k), (32 * $k))
    $g.DrawPath($pen2, $rp)
    $g.DrawLine($pen2, (33 * $k), (32 * $k), (43.5 * $k), (48 * $k))

    # the red dot sits on the R's top-left corner, with a white gap cut around it
    $cx = 18.5 * $k; $cy = 12.5 * $k; $dr = 4.6 * $k; $gap = [Math]::Max(1.0, 1.9 * $k)
    $g.FillEllipse([System.Drawing.Brushes]::White, ($cx - $dr - $gap), ($cy - $dr - $gap), (2 * ($dr + $gap)), (2 * ($dr + $gap)))
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0xFF, 0x4F, 0x1A))), ($cx - $dr), ($cy - $dr), (2 * $dr), (2 * $dr))
    $g.Dispose()
    return $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) { $bmp = Draw-Logo $s; $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); if ($s -eq 256) { $bmp.Save("$root\docs\logo-256.png", [System.Drawing.Imaging.ImageFormat]::Png) }; $bmp.Dispose(); ,$ms.ToArray() }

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
