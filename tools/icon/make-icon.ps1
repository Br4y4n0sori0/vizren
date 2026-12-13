# Renders the Vizren icon (gauge arc + needle) at several sizes and packs them into one .ico.
# Usage: powershell -File tools/icon/make-icon.ps1 -Out src/Cockpit.Host/Assets/vizren.ico
param([Parameter(Mandatory)] [string] $Out)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

function Color([string] $hex, [int] $a = 255) {
    $c = [System.Drawing.ColorTranslator]::FromHtml($hex); [System.Drawing.Color]::FromArgb($a, $c.R, $c.G, $c.B)
}

function Render([int] $size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    # Rounded dark tile
    $r = 56 * $s; $pad = 8 * $s; $w = $size - 2 * $pad
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tile.AddArc($pad, $pad, $r, $r, 180, 90); $tile.AddArc($pad + $w - $r, $pad, $r, $r, 270, 90)
    $tile.AddArc($pad + $w - $r, $pad + $w - $r, $r, $r, 0, 90); $tile.AddArc($pad, $pad + $w - $r, $r, $r, 90, 90)
    $tile.CloseFigure()
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new(0, 0)), ([System.Drawing.PointF]::new(0, $size)), (Color '#111823'), (Color '#040609')
    $g.FillPath($bg, $tile)
    if ($size -ge 48) { $g.DrawPath((New-Object System.Drawing.Pen (Color '#59e3ff' 70), ([single](3 * $s))), $tile) }

    # Gauge arc: 240 degrees, ice -> ok -> warn -> hot
    $cx = 128 * $s; $cy = 140 * $s; $rad = 80 * $s; $thick = [Math]::Max(2.2, 22 * $s)
    $rect = [System.Drawing.RectangleF]::new($cx - $rad, $cy - $rad, 2 * $rad, 2 * $rad)
    $stops = @(@('#59e3ff', 150, 90), @('#3dffa8', 240, 70), @('#ffb238', 310, 45), @('#ff3157', 355, 35))
    foreach ($st in $stops) {
        $pen = New-Object System.Drawing.Pen (Color $st[0]), ([single]$thick)
        $pen.StartCap = 'Flat'; $pen.EndCap = 'Flat'
        $g.DrawArc($pen, $rect, [single]$st[1], [single]$st[2])
    }

    # Needle pointing into the warm zone
    $ang = [Math]::PI * (-35 / 180.0)
    $len = 72 * $s
    $tip = [System.Drawing.PointF]::new($cx + $len * [Math]::Cos($ang), $cy + $len * [Math]::Sin($ang))
    $needle = New-Object System.Drawing.Pen (Color '#dfe7f2'), ([single][Math]::Max(1.6, 12 * $s))
    $needle.StartCap = 'Round'; $needle.EndCap = 'Triangle'
    $g.DrawLine($needle, [System.Drawing.PointF]::new($cx, $cy), $tip)
    $hub = [Math]::Max(2, 18 * $s)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (Color '#dfe7f2')), [single]($cx - $hub), [single]($cy - $hub), [single](2 * $hub), [single](2 * $hub))
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (Color '#ff3157')), [single]($cx - $hub / 2), [single]($cy - $hub / 2), [single]$hub, [single]$hub)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    , $ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($z in $sizes) { , (Render $z) }

# ICO container: header, one directory entry per image, then PNG payloads
$ico = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ico
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $z = $sizes[$i]; $b = if ($z -ge 256) { 0 } else { $z }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$images[$i].Length); $bw.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Resolve-Path -LiteralPath (Split-Path $Out -Parent)).Path + '\' + (Split-Path $Out -Leaf), $ico.ToArray())
[System.IO.File]::WriteAllBytes([System.IO.Path]::ChangeExtension($Out, '.png'), $images[-1])
"wrote $Out"
