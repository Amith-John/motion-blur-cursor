# Draws the Blurr icons: lavender tile, white rounded pointer, faint blur swept down-left.
#   assets\Blurr.ico     Windows exe icon (16-256 px)
#   macos\AppIcon.png    1024x1024 macOS app icon (824 px tile on the macOS icon grid)
#   docs\icon.png        512x512 website icon
# Usage: powershell -ExecutionPolicy Bypass -File .\make-icons.ps1
Add-Type -AssemblyName System.Drawing
$root = $PSScriptRoot

function Draw-Pointer($g, [float]$x, [float]$y, [float]$s, [Drawing.Color]$c) {
  $u = @(@(0.10, 0.06), @(0.30, 0.94), @(0.46, 0.60), @(0.94, 0.52))
  $pts = [Drawing.PointF[]]($u | ForEach-Object { New-Object Drawing.PointF ($x + $_[0] * $s), ($y + $_[1] * $s) })
  $br = New-Object Drawing.SolidBrush $c
  $pen = New-Object Drawing.Pen $c, ($s * 0.13); $pen.LineJoin = 'Round'
  $g.FillPolygon($br, $pts); $g.DrawPolygon($pen, $pts)
  $br.Dispose(); $pen.Dispose()
}
function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
  $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = 2 * $r
  $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
  $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
  $p.CloseFigure(); $p
}
# Tile at ($x,$y) with side $S
function Draw-Icon($g, [float]$x, [float]$y, [float]$S) {
  $g.SmoothingMode = 'AntiAlias'
  $tile = RoundRect $x $y $S $S ($S * 0.227)
  $grad = New-Object Drawing.Drawing2D.LinearGradientBrush ((New-Object Drawing.PointF $x, $y), (New-Object Drawing.PointF ($x + $S), ($y + $S)), [Drawing.Color]::FromArgb(196, 202, 250), [Drawing.Color]::FromArgb(140, 150, 236))
  $g.FillPath($grad, $tile)
  $ps = $S * 0.52; $px = $x + $S * 0.5 - $ps * 0.47; $py = $y + $S * 0.5 - $ps * 0.49
  if ($S -ge 40) {
    $st = $g.Save(); $g.SetClip($tile)
    $n = 80; $amax = 3.0; $len = 1.15; $slope = 0.58
    for ($i = $n; $i -ge 1; $i--) {
      $f = $i / $n; $v = $amax * (1 - $f) + 1; $a = [int][Math]::Floor($v); if (($v - $a) -gt (($i * 0.618) % 1)) { $a++ }
      Draw-Pointer $g ($px - $len * $ps * $f) ($py + $len * $slope * $ps * $f) $ps ([Drawing.Color]::FromArgb($a, 255, 255, 255))
    }
    $g.Restore($st)
  }
  Draw-Pointer $g $px $py $ps ([Drawing.Color]::White)
  $grad.Dispose(); $tile.Dispose()
}
function New-Canvas([int]$size) {
  $b = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::Transparent)
  return @($b, $g)
}

# macOS: 824 px tile centred in 1024 canvas
$b, $g = New-Canvas 1024; Draw-Icon $g 100 100 824; $b.Save((Join-Path $root 'macos\AppIcon.png')); $g.Dispose(); $b.Dispose()
# Website
$b, $g = New-Canvas 512; Draw-Icon $g 8 8 496; $b.Save((Join-Path $root 'docs\icon.png')); $g.Dispose(); $b.Dispose()

# Windows .ico with PNG-compressed entries
New-Item -ItemType Directory -Force (Join-Path $root 'assets') | Out-Null
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
  $b, $g = New-Canvas $s; $m = [Math]::Max(0.5, $s * 0.02); Draw-Icon $g $m $m ($s - 2 * $m)
  $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $b.Dispose()
  , $ms.ToArray()
}
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $s = $sizes[$i]; $d = if ($s -ge 256) { 0 } else { $s }
  $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
  $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
  $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
[IO.File]::WriteAllBytes((Join-Path $root 'assets\Blurr.ico'), $out.ToArray())
"Icons written: assets\Blurr.ico, macos\AppIcon.png, docs\icon.png"
