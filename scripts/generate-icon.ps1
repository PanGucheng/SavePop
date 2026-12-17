Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [float]($size * 0.08)
    $w = [float]($size - 2 * $pad)
    $r = [float]($size * 0.24)

    # Rounded background badge (modern blue)
    $bgPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bgPath.AddArc($pad, $pad, $r * 2, $r * 2, 180, 90)
    $bgPath.AddArc($pad + $w - $r * 2, $pad, $r * 2, $r * 2, 270, 90)
    $bgPath.AddArc($pad + $w - $r * 2, $pad + $w - $r * 2, $r * 2, $r * 2, 0, 90)
    $bgPath.AddArc($pad, $pad + $w - $r * 2, $r * 2, $r * 2, 90, 90)
    $bgPath.CloseFigure()

    $p1 = [System.Drawing.PointF]::new($pad, $pad)
    $p2 = [System.Drawing.PointF]::new($pad + $w, $pad + $w)
    $c1 = [System.Drawing.Color]::FromArgb(255, 37, 99, 235)
    $c2 = [System.Drawing.Color]::FromArgb(255, 29, 78, 216)
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($p1, $p2, $c1, $c2)
    $g.FillPath($brush, $bgPath)

    # Overlapping copy-sheet glyphs (white)
    $stroke = [Math]::Max(1.2, $size * 0.075)
    $penBack = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(200, 255, 255, 255), $stroke)
    $penBack.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $backX = [float]($size * 0.27)
    $backY = [float]($size * 0.24)
    $sheetW = [float]($size * 0.34)
    $sheetH = [float]($size * 0.40)
    $g.DrawRectangle($penBack, $backX, $backY, $sheetW, $sheetH)

    $frontX = [float]($size * 0.39)
    $frontY = [float]($size * 0.36)
    $frontBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillRectangle($frontBrush, $frontX, $frontY, $sheetW, $sheetH)

    $g.Dispose()
    $brush.Dispose()
    $penBack.Dispose()
    $frontBrush.Dispose()
    $bgPath.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 256)
$pngStreams = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngStreams += ,@($s, $ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$outPath = Join-Path $PSScriptRoot "..\assets\savepop.ico"
$fs = [System.IO.File]::Open($outPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$pngStreams.Count)

$offset = 6 + (16 * $pngStreams.Count)
foreach ($entry in $pngStreams) {
    $s = $entry[0]
    $bytes = $entry[1]
    $dim = if ($s -ge 256) { [byte]0 } else { [byte]$s }
    $bw.Write($dim)
    $bw.Write($dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $bytes.Length
}

foreach ($entry in $pngStreams) {
    $bw.Write([byte[]]$entry[1])
}

$bw.Dispose()
$fs.Dispose()
Write-Output "Generated icon: $outPath"
