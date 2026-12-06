# 生成边距标注示意图 margin-annotation.png（刻度：4/8/12/16；按钮 32；图标 16；图标-文字 8）。
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$dir = Join-Path $repo 'artifacts\ui-datasource'
$out = Join-Path $dir 'margin-annotation.png'

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap -ArgumentList 920, 600
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$bg = [System.Drawing.Color]::FromArgb(25, 26, 28)
$g.Clear($bg)

$penWindow = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 225, 230), 2)
$penGuide = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(90, 120, 200), 1)
$penAccent = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(53, 116, 240), 2)
$brushText = [System.Drawing.Brushes]::White
$brushMuted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(154, 158, 166))
$fontTitle = New-Object System.Drawing.Font('Microsoft YaHei', 14, [System.Drawing.FontStyle]::Bold)
$fontLabel = New-Object System.Drawing.Font('Microsoft YaHei', 10)
$fontSmall = New-Object System.Drawing.Font('Microsoft YaHei', 9)

# 外窗
$window = New-Object System.Drawing.Rectangle(60, 50, 800, 500)
$g.DrawRectangle($penWindow, $window)
$g.DrawString('窗口 760×520（逻辑）', $fontLabel, $brushMuted, 72, 58)

# 内容区（页边距 16）
$content = New-Object System.Drawing.Rectangle(76, 66, 768, 468)
$g.DrawRectangle($penGuide, $content)

# 16 页边距标注（顶部）
$g.DrawLine($penAccent, 60, 36, 76, 36)
$g.DrawString('页边距 16', $fontSmall, $brushText, 78, 28)

# 标签行 + 输入框行（标签-控件 4）
$g.DrawString('标签', $fontLabel, $brushText, 96, 100)
$box = New-Object System.Drawing.Rectangle(96, 118, 360, 32)
$g.DrawRectangle($penAccent, $box)
$g.DrawString('输入框 高 32', $fontSmall, $brushMuted, 104, 126)
$g.DrawString('标签-控件 4', $fontSmall, $brushText, 470, 124)

# 分组间距 8
$g.DrawString('分组内字段 间距 8', $fontSmall, $brushText, 96, 170)

# 分节间距 12
$g.DrawLine($penGuide, 96, 190, 760, 190)
$g.DrawString('节间距 12', $fontSmall, $brushText, 470, 184)

# 按钮 32
$btn = New-Object System.Drawing.Rectangle(96, 220, 120, 32)
$g.DrawRectangle($penAccent, $btn)
$g.DrawString('按钮 高 32', $fontSmall, $brushText, 104, 228)

# 图标 16 + 间隙 8
$icon = New-Object System.Drawing.Rectangle(260, 222, 16, 16)
$g.FillRectangle([System.Drawing.Brushes]::Gray, $icon)
$g.DrawString('图标 16', $fontSmall, $brushText, 286, 222)
$g.DrawString('图标-文字 8', $fontSmall, $brushMuted, 360, 222)

# 双列间距 12
$box2 = New-Object System.Drawing.Rectangle(96, 290, 340, 32)
$g.DrawRectangle($penGuide, $box2)
$box3 = New-Object System.Drawing.Rectangle(448, 290, 300, 32)
$g.DrawRectangle($penGuide, $box3)
$g.DrawString('双列间距 12', $fontSmall, $brushText, 96, 330)

# 分隔线上下 8
$g.DrawLine($penGuide, 96, 380, 760, 380)
$g.DrawString('分隔线上下 8', $fontSmall, $brushText, 96, 392)

$g.DrawString('间距刻度仅取 4 / 8 / 12 / 16 / 24；纯图标按钮点击区 ≥28×28', $fontTitle, $brushText, 96, 470)

$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Write-Host "ANNOTATION=$out"
