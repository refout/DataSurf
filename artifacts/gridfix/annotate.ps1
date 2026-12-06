# 筛选浮层边距标注图：扩大画布，面板贴入左上留白，间距与基线标在空白处。
Add-Type -AssemblyName System.Drawing

$src = "C:\ds-wt-gridfix\artifacts\ui-gridfix\filter-dark-100.png"
$dst = "C:\ds-wt-gridfix\artifacts\ui-gridfix\filter-dark-100-annotated.png"
$srcBmp = [System.Drawing.Bitmap]::FromFile($src)

$canvas = New-Object System.Drawing.Bitmap 600, 320
$g = [System.Drawing.Graphics]::FromImage($canvas)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 25, 26, 28))
$g.FillRectangle($bg, 0, 0, 600, 320)
$g.DrawImage($srcBmp, 20, 20)

$red = [System.Drawing.Color]::FromArgb(255, 255, 82, 82)
$redBrush = New-Object System.Drawing.SolidBrush($red)
$yellowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 224, 102))
$pen = New-Object System.Drawing.Pen($red, 1)
$dash = New-Object System.Drawing.Pen($red, 1)
$dash.DashStyle = [System.Drawing.Drawing2D.DashStyle]::Dash
$font = New-Object System.Drawing.Font("Consolas", 9, [System.Drawing.FontStyle]::Bold)

function V-Arrow($x, $y1, $y2) {
    $g.DrawLine($pen, $x, $y1, $x, $y2)
    $g.FillPolygon($redBrush, @([System.Drawing.Point]::new($x, $y1), [System.Drawing.Point]::new($x - 3, $y1 + 5), [System.Drawing.Point]::new($x + 3, $y1 + 5)))
    $g.FillPolygon($redBrush, @([System.Drawing.Point]::new($x, $y2), [System.Drawing.Point]::new($x - 3, $y2 - 5), [System.Drawing.Point]::new($x + 3, $y2 - 5)))
}
function H-Arrow($x1, $x2, $y) {
    $g.DrawLine($pen, $x1, $y, $x2, $y)
    $g.FillPolygon($redBrush, @([System.Drawing.Point]::new($x1, $y), [System.Drawing.Point]::new($x1 + 5, $y - 3), [System.Drawing.Point]::new($x1 + 5, $y + 3)))
    $g.FillPolygon($redBrush, @([System.Drawing.Point]::new($x2, $y), [System.Drawing.Point]::new($x2 - 5, $y - 3), [System.Drawing.Point]::new($x2 - 5, $y + 3)))
}

# 面板内坐标 +20 偏移。
# 左外边距 12（面板左侧横向箭头）
H-Arrow 20 32 44
$g.DrawString("Padding 12", $font, $yellowBrush, 2, 60)

# 纵向间距 8
V-Arrow 50 46 57
$g.DrawString("8", $font, $yellowBrush, 56, 47)
V-Arrow 50 88 97
$g.DrawString("8", $font, $yellowBrush, 56, 89)
V-Arrow 50 245 257
$g.DrawString("8", $font, $yellowBrush, 56, 246)

# 列表项行高 28（左侧）
V-Arrow 14 124 152
$g.DrawString("行高 28", $font, $yellowBrush, 2, 112)

# 底部按钮高 28（右侧）
V-Arrow 452 257 284
$g.DrawString("按钮高 28", $font, $yellowBrush, 458, 264)

# 按钮分组间距 8
H-Arrow 184 292 270
$g.DrawString("8", $font, $yellowBrush, 232, 258)

# 左对齐基线
$g.DrawLine($dash, 32, 38, 32, 286)
$g.DrawString("左对齐基线 x=12（面板内）", $font, $yellowBrush, 20, 300)

$canvas.Save($dst, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$srcBmp.Dispose()
$canvas.Dispose()
Write-Host "ANNOTATED=$dst"
