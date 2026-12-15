# Makes the installer wizard pictures from Assets\Icons\BlueAceIcon.png:
#   installer\wizard-large-*.bmp  - tall banner on the welcome / finish pages (several DPI sizes)
#   installer\wizard-small-*.bmp  - small picture in the corner of the other pages
# Run (after tools\make-icon.ps1):  powershell -ExecutionPolicy Bypass -File tools\make-wizard-images.ps1
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$icon = [System.Drawing.Image]::FromFile((Join-Path $root 'Assets\Icons\BlueAceIcon.png'))
function C($hex, $a = 255) { $h = $hex.TrimStart('#'); [System.Drawing.Color]::FromArgb($a, [Convert]::ToInt32($h.Substring(0,2),16), [Convert]::ToInt32($h.Substring(2,2),16), [Convert]::ToInt32($h.Substring(4,2),16)) }

function NewCanvas($w, $h) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.TextRenderingHint = 'AntiAliasGridFit'
    return @($bmp, $g)
}

function Large($w, $h) {
    $bmp, $g = NewCanvas $w $h
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point 0, $h), (C '14246A'), (C '5AA2EC')
    $g.FillRectangle($grad, 0, 0, $w, $h)
    $cl = New-Object System.Drawing.SolidBrush (C 'FFFFFF' 70)
    foreach ($c in @(@(0.05,0.62,0.55,0.07), @(0.45,0.74,0.5,0.06), @(0.1,0.86,0.6,0.06), @(0.55,0.52,0.4,0.05))) { $g.FillEllipse($cl, $w * $c[0], $h * $c[1], $w * $c[2], $h * $c[3]) }
    $iw = [int]($w * 0.80); $ix = [int](($w - $iw) / 2); $iy = [int]($h * 0.10)
    $g.DrawImage($icon, $ix, $iy, $iw, $iw)
    $fnt = New-Object System.Drawing.Font 'Consolas', ([single]($w * 0.115)), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'
    $ty = $iy + $iw + $h * 0.035
    $sh = New-Object System.Drawing.SolidBrush (C '000000' 160)
    $g.DrawString('THE BLUE ACE', $fnt, $sh, [System.Drawing.RectangleF]::new(($w * 0.012), $ty + $w * 0.012, $w, $w * 0.2), $sf)
    $g.DrawString('THE BLUE ACE', $fnt, [System.Drawing.Brushes]::White, [System.Drawing.RectangleF]::new(0, $ty, $w, $w * 0.2), $sf)
    $f2 = New-Object System.Drawing.Font 'Segoe UI', ([single]($w * 0.07)), ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
    $g.DrawString('WilBrown Creative', $f2, (New-Object System.Drawing.SolidBrush (C 'DCE8FF')), [System.Drawing.RectangleF]::new(0, $h - $w * 0.17, $w, $w * 0.12), $sf)
    $g.Dispose(); return $bmp
}

function Small($w, $h) {
    $bmp, $g = NewCanvas $w $h
    $g.Clear([System.Drawing.Color]::White)
    $s = [Math]::Min($w, $h)
    $g.DrawImage($icon, [int](($w - $s) / 2), [int](($h - $s) / 2), $s, $s)
    $g.Dispose(); return $bmp
}

$out = Join-Path $root 'installer'
# sizes Inno Setup uses at 100% / 125% / 150% / 200% display scaling
foreach ($d in @(@(100,164,314), @(125,192,386), @(150,246,459), @(200,328,604))) { $b = Large $d[1] $d[2]; $b.Save((Join-Path $out ("wizard-large-{0}.bmp" -f $d[0])), [System.Drawing.Imaging.ImageFormat]::Bmp); $b.Dispose() }
foreach ($d in @(@(100,55,55), @(125,64,68), @(150,80,80), @(200,110,106))) { $b = Small $d[1] $d[2]; $b.Save((Join-Path $out ("wizard-small-{0}.bmp" -f $d[0])), [System.Drawing.Imaging.ImageFormat]::Bmp); $b.Dispose() }
$icon.Dispose()
"wizard images written"
