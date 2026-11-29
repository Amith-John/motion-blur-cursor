# Draws the 1024x1024 app icon (AppIcon.png): dark rounded square, white cursor with a motion-blur smear.
param([string]$Out = (Join-Path $PSScriptRoot 'AppIcon.png'))
Add-Type -AssemblyName System.Drawing
$S = 1024
$bmp = New-Object Drawing.Bitmap $S, $S, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.Clear([Drawing.Color]::Transparent)

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $p.AddArc($x, $y, 2*$r, 2*$r, 180, 90); $p.AddArc($x+$w-2*$r, $y, 2*$r, 2*$r, 270, 90)
  $p.AddArc($x+$w-2*$r, $y+$h-2*$r, 2*$r, 2*$r, 0, 90); $p.AddArc($x, $y+$h-2*$r, 2*$r, 2*$r, 90, 90)
  $p.CloseFigure(); return $p
}

# macOS icon grid: 824px tile centred in 1024 with ~185px corner radius
$tile = New-RoundRect 100 100 824 824 185
$bg = New-Object Drawing.Drawing2D.LinearGradientBrush ((New-Object Drawing.Point 100, 100), (New-Object Drawing.Point 924, 924), [Drawing.Color]::FromArgb(255, 38, 44, 64), [Drawing.Color]::FromArgb(255, 12, 14, 22))
$g.FillPath($bg, $tile)
# subtle top highlight
$g.SetClip($tile)
$hlRect = New-Object Drawing.RectangleF 100, 99, 824, 422
$hl = New-Object Drawing.Drawing2D.LinearGradientBrush $hlRect, ([Drawing.Color]::FromArgb(36, 255, 255, 255)), ([Drawing.Color]::FromArgb(0, 255, 255, 255)), 90
$g.FillRectangle($hl, 100, 100, 824, 420)

# Classic arrow cursor (tip at 0,0), unit coordinates
$arrow = @( @(0,0), @(0,17), @(4,13.2), @(7,20), @(9.8,18.8), @(6.9,12.2), @(12,12.2) )
function Get-ArrowPoints([float]$ox, [float]$oy, [float]$sc) {
  $pts = foreach ($a in $arrow) { New-Object Drawing.PointF ($ox + $a[0]*$sc), ($oy + $a[1]*$sc) }
  return [Drawing.PointF[]]$pts
}
$sc = 24.0
$tipX = 470; $tipY = 300
# Motion smear: copies trailing down-left (cursor moving up-right), fading out
$n = 120
for ($i = $n; $i -ge 1; $i--) {
  $f = $i / $n
  $ox = $tipX - 240*$f; $oy = $tipY + 140*$f
  $alpha = [int](7 * (1 - $f) + 1)
  $br = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb($alpha, 255, 255, 255))
  $g.FillPolygon($br, (Get-ArrowPoints $ox $oy $sc)); $br.Dispose()
}
# Main cursor: soft shadow, black outline, white fill
$shadow = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(90, 0, 0, 0))
$g.FillPolygon($shadow, (Get-ArrowPoints ($tipX+10) ($tipY+16) $sc))
$pts = Get-ArrowPoints $tipX $tipY $sc
$pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(255, 10, 10, 14)), 26
$pen.LineJoin = 'Round'
$g.DrawPolygon($pen, $pts)
$g.FillPolygon([Drawing.Brushes]::White, $pts)

$g.ResetClip()
$bmp.Save($Out, [Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"saved $Out"
