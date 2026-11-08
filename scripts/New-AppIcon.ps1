param([string]$OutputDirectory = (Join-Path $PSScriptRoot '../src/CueBridge.Desktop/Assets'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$null = New-Item -ItemType Directory -Force -Path $OutputDirectory

# Deterministic raster counterpart of Assets/cuebridge.svg. Supersampling keeps
# the same mark crisp at Windows taskbar, title bar, and Explorer icon sizes.
function New-RoundedRectangle([single]$x, [single]$y, [single]$width, [single]$height, [single]$radius) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = $radius * 2
    $path.AddArc($x, $y, $diameter, $diameter, 180, 90)
    $path.AddArc($x + $width - $diameter, $y, $diameter, $diameter, 270, 90)
    $path.AddArc($x + $width - $diameter, $y + $height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($x, $y + $height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}
function New-IconPng([int]$size) {
    $canvas = [System.Drawing.Bitmap]::new($size * 4, $size * 4)
    $graphics = [System.Drawing.Graphics]::FromImage($canvas)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.ScaleTransform($size * 4 / 256.0, $size * 4 / 256.0)
    $background = New-RoundedRectangle 8 8 240 240 54
    $gradient = [System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Point]::new(8,8), [System.Drawing.Point]::new(248,248), [System.Drawing.ColorTranslator]::FromHtml('#5086FF'), [System.Drawing.ColorTranslator]::FromHtml('#2855D5'))
    $graphics.FillPath($gradient, $background)
    $screen = New-RoundedRectangle 54 52 148 136 20
    $white = [System.Drawing.Pen]::new([System.Drawing.Color]::White, 12)
    $graphics.DrawPath($white, $screen)
    $graphics.FillPolygon([System.Drawing.Brushes]::White, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(108,82), [System.Drawing.PointF]::new(153,112), [System.Drawing.PointF]::new(108,142)))
    $cue = [System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml('#A7F0EE'), 10)
    $cue.StartCap = 'Round'; $cue.EndCap = 'Round'
    $graphics.DrawLine($cue, 82,164,112,164)
    $graphics.DrawLine($cue, 132,164,174,164)
    $bitmap = [System.Drawing.Bitmap]::new($size, $size)
    $resizer = [System.Drawing.Graphics]::FromImage($bitmap)
    $resizer.InterpolationMode = 'HighQualityBicubic'
    $resizer.DrawImage($canvas, 0, 0, $size, $size)
    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $stream.Dispose(); $resizer.Dispose(); $bitmap.Dispose(); $cue.Dispose(); $white.Dispose()
    $screen.Dispose(); $gradient.Dispose(); $background.Dispose(); $graphics.Dispose(); $canvas.Dispose()
    return ,$bytes
}
[System.IO.File]::WriteAllBytes((Join-Path $OutputDirectory 'cuebridge.png'), (New-IconPng 512))
$sizes = @(16,20,24,32,40,48,64,128,256)
$images = @($sizes | ForEach-Object { ,(New-IconPng $_) })
$file = [System.IO.File]::Create((Join-Path $OutputDirectory 'cuebridge.ico'))
$writer = [System.IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
        $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($bytes in $images) { $writer.Write([byte[]]$bytes) }
} finally { $writer.Dispose(); $file.Dispose() }
