Add-Type -AssemblyName System.Drawing

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = [single](2 * $r)
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-LogoBitmap([int]$size) {
    $bmp = [System.Drawing.Bitmap]::new($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [single]($size / 512.0)
    $pad = [single](26 * $s)
    $tileW = [single]($size - 2 * $pad)
    $tile = New-RoundedPath $pad $pad $tileW $tileW ([single](118 * $s))

    $bgRect = [System.Drawing.RectangleF]::new($pad, $pad, $tileW, $tileW)
    $bg = [System.Drawing.Drawing2D.LinearGradientBrush]::new($bgRect,
        [System.Drawing.Color]::FromArgb(255, 24, 24, 24),
        [System.Drawing.Color]::FromArgb(255, 4, 4, 4), [single]90)
    $g.FillPath($bg, $tile)

    $rimRect = [System.Drawing.RectangleF]::new($pad, $pad, $tileW, $tileW)
    $rimBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($rimRect,
        [System.Drawing.Color]::FromArgb(255, 45, 212, 191),
        [System.Drawing.Color]::FromArgb(255, 59, 130, 246), [single]45)
    $rimPen = [System.Drawing.Pen]::new($rimBrush, [single](8 * $s))
    $rimPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($rimPen, $tile)

    $inner = New-RoundedPath ([single]($pad + 17 * $s)) ([single]($pad + 17 * $s)) ([single]($tileW - 34 * $s)) ([single]($tileW - 34 * $s)) ([single](98 * $s))
    $innerPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(20, 255, 255, 255), [single](2 * $s))
    $g.DrawPath($innerPen, $inner)

    $glowRect = [System.Drawing.RectangleF]::new([single](78 * $s), [single](74 * $s), [single](356 * $s), [single](356 * $s))
    $glowBrush = [System.Drawing.Drawing2D.PathGradientBrush]::new($tile)
    $glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(28, 45, 212, 191)
    $glowBrush.SurroundColors = [System.Drawing.Color[]]@([System.Drawing.Color]::FromArgb(0, 45, 212, 191))

    $shield = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $pts = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new([single](256 * $s), [single](112 * $s)),
        [System.Drawing.PointF]::new([single](388 * $s), [single](166 * $s)),
        [System.Drawing.PointF]::new([single](370 * $s), [single](334 * $s)),
        [System.Drawing.PointF]::new([single](256 * $s), [single](428 * $s)),
        [System.Drawing.PointF]::new([single](142 * $s), [single](334 * $s)),
        [System.Drawing.PointF]::new([single](124 * $s), [single](166 * $s))
    )
    $shield.AddPolygon($pts)
    $shadowPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(90, 0, 0, 0), [single](3 * $s))
    $g.DrawPath($shadowPen, $shield)
    $white = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 248, 250, 252))
    $g.FillPath($white, $shield)

    $checkRect = [System.Drawing.RectangleF]::new([single](170 * $s), [single](188 * $s), [single](190 * $s), [single](160 * $s))
    $checkBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($checkRect,
        [System.Drawing.Color]::FromArgb(255, 13, 148, 136),
        [System.Drawing.Color]::FromArgb(255, 37, 99, 235), [single]45)
    $checkPen = [System.Drawing.Pen]::new($checkBrush, [single](30 * $s))
    $checkPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $checkPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $checkPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $checkPts = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new([single](184 * $s), [single](265 * $s)),
        [System.Drawing.PointF]::new([single](234 * $s), [single](316 * $s)),
        [System.Drawing.PointF]::new([single](338 * $s), [single](204 * $s))
    )
    $g.DrawLines($checkPen, $checkPts)

    $sx = [single](404 * $s); $sy = [single](112 * $s); $sr = [single](24 * $s); $ir = [single](6 * $s)
    $spark = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $sparkPts = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new($sx, $sy - $sr),
        [System.Drawing.PointF]::new($sx + $ir, $sy - $ir),
        [System.Drawing.PointF]::new($sx + $sr, $sy),
        [System.Drawing.PointF]::new($sx + $ir, $sy + $ir),
        [System.Drawing.PointF]::new($sx, $sy + $sr),
        [System.Drawing.PointF]::new($sx - $ir, $sy + $ir),
        [System.Drawing.PointF]::new($sx - $sr, $sy),
        [System.Drawing.PointF]::new($sx - $ir, $sy - $ir)
    )
    $spark.AddPolygon($sparkPts)
    $sparkBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 94, 234, 212))
    $g.FillPath($sparkBrush, $spark)

    $g.Dispose()
    return $bmp
}

$projectRoot = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $projectRoot 'src\JingJie.App\Assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$big = New-LogoBitmap 512
$pngPath = Join-Path $outDir 'logo.png'
$big.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($sz in $sizes) {
    $b = New-LogoBitmap $sz
    $ms = [System.IO.MemoryStream]::new()
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += ,@($sz, $ms.ToArray())
    $b.Dispose()
    $ms.Dispose()
}

$icoPath = Join-Path $outDir 'app.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = [System.IO.BinaryWriter]::new($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $sz = [int]$f[0]; $data = [byte[]]$f[1]; $dim = 0
    if ($sz -lt 256) { $dim = $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim)
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($f in $frames) { $bw.Write([byte[]]$f[1]) }
$bw.Flush(); $bw.Close(); $fs.Close()
Get-Item -LiteralPath $pngPath, $icoPath | Select-Object Name, Length
