<#
.SYNOPSIS
    Regenerates src/DisplaySwitcher.App/Assets/app.ico (multi-size, PNG-compressed entries).
.DESCRIPTION
    The icon is drawn in code so it can be changed without any design tool:
    two monitors on a blue rounded tile, the right one dimmed ("switched off").
    Run with Windows PowerShell 5.1 or PowerShell 7 on Windows.
#>
param(
    [string]$OutFile = (Join-Path $PSScriptRoot '..\src\DisplaySwitcher.App\Assets\app.ico')
)

Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

function New-RoundedRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconPng([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $u = $s / 32.0
    $tile = New-RoundedRect (1 * $u) (1 * $u) (30 * $u) (30 * $u) (7 * $u)
    $rect = New-Object System.Drawing.RectangleF 0, 0, $s, $s
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0, 120, 212)), ([System.Drawing.Color]::FromArgb(255, 0, 74, 158)), 45.0
    $g.FillPath($grad, $tile)

    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $dim = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(110, 255, 255, 255))
    $screen = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0, 95, 184))

    # Left monitor (on)
    $g.FillPath($white, (New-RoundedRect (4.5 * $u) (8 * $u) (14 * $u) (10 * $u) (1.5 * $u)))
    $g.FillRectangle($screen, 6 * $u, 9.5 * $u, 11 * $u, 7 * $u)
    $g.FillRectangle($white, 10.5 * $u, 18 * $u, 2 * $u, 3 * $u)
    $g.FillPath($white, (New-RoundedRect (8 * $u) (21 * $u) (7 * $u) (1.6 * $u) (0.8 * $u)))

    # Right monitor (off / dimmed)
    $g.FillPath($dim, (New-RoundedRect (17 * $u) (11 * $u) (11 * $u) (8 * $u) (1.3 * $u)))
    $g.FillRectangle($dim, 21.7 * $u, 19 * $u, 1.6 * $u, 2.5 * $u)
    $g.FillPath($dim, (New-RoundedRect (19.5 * $u) (21.5 * $u) (6 * $u) (1.4 * $u) (0.7 * $u)))

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$images = foreach ($s in $sizes) { , (New-IconPng $s) }

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $data = $images[$i]
    $dimByte = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$dimByte); $w.Write([byte]$dimByte); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$data.Length); $w.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $images) { $w.Write([byte[]]$data) }
$w.Flush()

New-Item -ItemType Directory -Force -Path (Split-Path $OutFile) | Out-Null
[System.IO.File]::WriteAllBytes((Resolve-Path -LiteralPath (Split-Path $OutFile)).Path + '\' + (Split-Path $OutFile -Leaf), $out.ToArray())
Write-Host "Wrote $OutFile ($($out.Length) bytes)"
