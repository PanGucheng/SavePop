Add-Type -AssemblyName System.Drawing

function Add-RoundedRectPath([System.Drawing.Drawing2D.GraphicsPath]$path, [float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $d = [Math]::Min($r * 2.0, [Math]::Min($w, $h))
    if ($d -le 0.5) {
        $path.AddRectangle([System.Drawing.RectangleF]::new($x, $y, $w, $h))
        return
    }
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    # Small margin so the badge looks full and crisp in taskbar tray & File Explorer
    $pad = if ($size -le 24) { [float]0.5 } else { [float][Math]::Round($size * 0.04) }
    $w = [float]($size - 2.0 * $pad)
    $r = [float]($w * 0.24)

    $bgPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    Add-RoundedRectPath $bgPath $pad $pad $w $w $r

    $p1 = [System.Drawing.PointF]::new($pad, $pad)
    $p2 = [System.Drawing.PointF]::new($pad + $w, $pad + $w)
    $c1 = [System.Drawing.Color]::FromArgb(255, 37, 99, 235)   # #2563EB
    $c2 = [System.Drawing.Color]::FromArgb(255, 29, 78, 216)   # #1D4ED8
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($p1, $p2, $c1, $c2)
    $g.FillPath($brush, $bgPath)

    # Pixel-snapped crisp stroke & copy-sheets geometry with generous breathing margin inside the blue badge
    $stroke = switch ($size) {
        16 { [float]1.35 }
        20 { [float]1.6 }
        24 { [float]1.85 }
        32 { [float]2.3 }
        40 { [float]2.8 }
        default { [float][Math]::Max(1.8, $size * 0.066) }
    }

    # Snap coordinates to clean pixel centers at small sizes to prevent gray blur
    function Snap([double]$v) {
        if ($size -le 40) { return [float]([Math]::Round($v * 2.0) / 2.0) }
        return [float]$v
    }

    # Front sheet (lower-left) with ~26-27% outer margin
    $fx = Snap ($pad + $w * 0.27)
    $fy = Snap ($pad + $w * 0.39)
    $fw = Snap ($w * 0.35)
    $fh = Snap ($w * 0.36)
    $fr = [float][Math]::Max(1.0, $w * 0.075)

    # Back sheet L-arm (upper-right, clean non-overlapping corner) with ~26-27% outer margin
    $bx1 = Snap ($pad + $w * 0.39)
    $by1 = Snap ($pad + $w * 0.26)
    $bx2 = Snap ($pad + $w * 0.73)
    $by2 = Snap ($pad + $w * 0.62)
    $br  = [float][Math]::Max(1.0, $w * 0.075)

    $penBack = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(225, 255, 255, 255), $stroke)
    $penBack.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $penBack.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $penBack.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $backPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bd = [Math]::Min($br * 2.0, [Math]::Min($bx2 - $bx1, $by2 - $by1))
    $backPath.AddLine($bx1, $by1, $bx2 - $br, $by1)
    $backPath.AddArc($bx2 - $bd, $by1, $bd, $bd, 270, 90)
    $backPath.AddLine($bx2, $by1 + $br, $bx2, $by2)
    $g.DrawPath($penBack, $backPath)

    $penFront = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $stroke)
    $penFront.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $frontPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    Add-RoundedRectPath $frontPath $fx $fy $fw $fh $fr
    $g.DrawPath($penFront, $frontPath)

    $frontPath.Dispose()
    $backPath.Dispose()
    $penFront.Dispose()
    $penBack.Dispose()
    $brush.Dispose()
    $bgPath.Dispose()
    $g.Dispose()
    return $bmp
}

# Full Windows 11 multi-DPI icon set (covers 100%, 125%, 150%, 175%, 200% taskbar/tray & Explorer views)
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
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
Write-Output ("Generated sharp 9-size icon: {0} ({1} bytes)" -f $outPath, (Get-Item $outPath).Length)
