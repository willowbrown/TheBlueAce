# Draws the game icon (a top-down blue biplane on a sky tile) and writes:
#   Assets\Icons\BlueAceIcon.png   - 512x512, used by Unity as the application icon (embedded in the exe)
#   installer\TheBlueAce.ico       - multi-size icon for the installer / uninstaller
# Run:  powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
function C($hex, $a = 255) { $h = $hex.TrimStart('#'); [System.Drawing.Color]::FromArgb($a, [Convert]::ToInt32($h.Substring(0,2),16), [Convert]::ToInt32($h.Substring(2,2),16), [Convert]::ToInt32($h.Substring(4,2),16)) }

function RoundRect($x, $y, $w, $h, $r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}

function DrawPlane($g, $dx, $dy, $shadow) {
    function Col($hex) { if ($shadow) { C '000000' 70 } else { C $hex } }
    function Fill($path, $hex) { $b = New-Object System.Drawing.SolidBrush (Col $hex); $g.FillPath($b, $path); $b.Dispose() }
    function Edge($path) { if (-not $shadow) { $pen = New-Object System.Drawing.Pen (C '14246A'), 7; $pen.LineJoin = 'Round'; $g.DrawPath($pen, $path); $pen.Dispose() } }
    # tail plane and fin
    $t = RoundRect (176 + $dx) (388 + $dy) 160 34 14; Fill $t 'F2F4FA'; Edge $t
    # lower and upper wings
    $w1 = RoundRect (46 + $dx) (268 + $dy) 420 62 26; Fill $w1 'E9EDF7'; Edge $w1
    $w2 = RoundRect (66 + $dx) (190 + $dy) 380 62 26; Fill $w2 'FFFFFF'; Edge $w2
    # struts
    if (-not $shadow) { $pen = New-Object System.Drawing.Pen (C '14246A'), 7; foreach ($x in 140, 372) { $g.DrawLine($pen, $x, 252, $x, 268) }; $pen.Dispose() }
    # fuselage
    $f = New-Object System.Drawing.Drawing2D.GraphicsPath
    $f.AddEllipse(222 + $dx, 96 + $dy, 68, 346); Fill $f '2A56C6'; Edge $f
    if (-not $shadow) { $s = New-Object System.Drawing.SolidBrush (C '5C93F5'); $g.FillEllipse($s, 244, 130, 24, 230); $s.Dispose() }
    # cockpit
    if (-not $shadow) { $b = New-Object System.Drawing.SolidBrush (C 'F5D76E'); $g.FillEllipse($b, 238, 238, 36, 44); $b.Dispose() }
    # propeller and spinner
    $pr = RoundRect (176 + $dx) (86 + $dy) 160 18 9; Fill $pr '2B2F3A'
    if (-not $shadow) { $b = New-Object System.Drawing.SolidBrush (C 'F2C230'); $g.FillEllipse($b, 238, 84, 36, 36); $b.Dispose() }
    # wing roundels (red / white / blue)
    if (-not $shadow) {
        foreach ($cx in 112, 400) {
            foreach ($ring in @(@(27, 'D8262C'), @(18, 'FFFFFF'), @(9, '2A56C6'))) {
                $r = $ring[0]; $b = New-Object System.Drawing.SolidBrush (C $ring[1]); $g.FillEllipse($b, $cx - $r, 299 - $r, 2 * $r, 2 * $r); $b.Dispose()
            }
        }
    }
}

function MakeIcon($size) {
    $S = 512
    $bmp = New-Object System.Drawing.Bitmap $S, $S, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.InterpolationMode = 'HighQualityBicubic'
    $tile = RoundRect 8 8 496 496 104
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 8), (New-Object System.Drawing.Point 0, 504), (C '2B62C9'), (C '8FCBF7')
    $g.FillPath($grad, $tile)
    $pen = New-Object System.Drawing.Pen (C '0F1E5C'), 8; $g.DrawPath($pen, $tile)
    # a few clouds
    $cl = New-Object System.Drawing.SolidBrush (C 'FFFFFF' 90)
    foreach ($c in @(@(40,380,150,60), @(330,70,140,54), @(380,400,110,46), @(30,70,110,44))) { $g.FillEllipse($cl, $c[0], $c[1], $c[2], $c[3]) }
    $g.SetClip($tile)
    DrawPlane $g 14 20 $true
    DrawPlane $g 0 0 $false
    $g.ResetClip(); $g.Dispose()
    if ($size -eq $S) { return $bmp }
    $out = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g2 = [System.Drawing.Graphics]::FromImage($out)
    $g2.InterpolationMode = 'HighQualityBicubic'; $g2.SmoothingMode = 'HighQuality'; $g2.PixelOffsetMode = 'HighQuality'
    $g2.DrawImage($bmp, 0, 0, $size, $size); $g2.Dispose(); $bmp.Dispose()
    return $out
}

function PngBytes($bmp) { $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $ms.ToArray() }

New-Item -ItemType Directory -Force (Join-Path $root 'Assets\Icons') | Out-Null
$big = MakeIcon 512
$big.Save((Join-Path $root 'Assets\Icons\BlueAceIcon.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()

# multi-size .ico with PNG-compressed frames
$sizes = 16, 24, 32, 48, 64, 128, 256
$frames = New-Object System.Collections.ArrayList
foreach ($s in $sizes) { $b = MakeIcon $s; [void]$frames.Add([byte[]](PngBytes $b)); $b.Dispose() }
$ms = New-Object System.IO.MemoryStream; $bw = New-Object System.IO.BinaryWriter $ms
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$frames[$i].Length); $bw.Write([uint32]$offset)
    $offset += $frames[$i].Length
}
foreach ($f in $frames) { $bw.Write($f) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $root 'installer\TheBlueAce.ico'), $ms.ToArray())
"icon written"
