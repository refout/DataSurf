# THEME-EDITOR-WIRE 证据截图采集：支持按单场景调用，串行补拍。
# 用法：
#   全量：pwsh -File artifacts\theme-edit\capture-theme-edit.ps1
#   单场景：pwsh -File artifacts\theme-edit\capture-theme-edit.ps1 -Scene material-mica
#   伪本地化单帧：pwsh -File artifacts\theme-edit\capture-theme-edit.ps1 -Scene pseudo -Scale 150 -Theme light
#
# 场景清单（场景 → 开窗/状态 → 截图文件名）：
#   material-system        主窗，材质=跟随系统          material-system.png（浅色 100%）
#   material-solid         主窗，材质=纯色              material-solid.png
#   material-mica          主窗，材质=云母              material-mica.png
#   material-acrylic       主窗，材质=亚克力           material-acrylic.png
#   非默认口径：-Scale 150|200 → material-system-150.png / -200.png；-Theme dark → material-mica-dark-100.png
#   transient-confirm      确认框（亚克力/回退纯色）     transient-confirm.png
#   transient-prompt       输入框（亚克力/回退纯色）     transient-prompt.png
#   fallback-win10         设置页，模拟 Win10；-Choice system|solid|mica|acrylic
#                          material-fallback-win10-<choice>.png
#   fallback-linux         设置页，模拟 Linux          material-fallback-linux-<choice>.png
#   fallback-macos         设置页，模拟 macOS          material-fallback-macos-<choice>.png
#   fallback-rdp          设置页，模拟 RDP 会话        material-fallback-rdp-<choice>.png
#   fallback-hc            设置页，模拟高对比度          material-fallback-high-contrast-<choice>.png
#   fallback-transparency-off 设置页，模拟透明关闭     material-fallback-transparency-off-<choice>.png
#   editor-font-family    编辑器，改字体族前后对照      font-family-before.png / editor-font-family-after.png
#   editor-font-size      编辑器，改字号前后对照        font-size-before.png / editor-font-size-after.png
#   editor-line-height    编辑器，改行高前后对照         line-height-before.png / editor-line-height-after.png
#   editor-ligatures      编辑器，改连字前后对照         ligatures-before.png / editor-ligatures-after.png
#   editor-folding        编辑器，关折叠前后对照         folding-before.png / editor-folding-after.png
#   editor-smart-keys     编辑器，关智能键前后对照       smart-keys-before.png / editor-smart-keys-after.png
#   lang-switch           主窗，en-US → zh-CN 两帧      lang-en-main.png / lang-zh-main.png
#   pseudo                伪本地化，-Scale 100|150|200 -Theme light|dark  pseudo-<theme>-<scale>.png
#   scope                 作用范围断言（不强制截图）     scope-*.png（可选）
param(
    [string]$Scene = 'all',
    [ValidateRange(100, 200)][double]$Scale = 0,
    [string]$Theme = '',
    [string]$Choice = ''
)

$ErrorActionPreference = 'Stop'
$repo = 'C:\ds-wt-theme-edit'
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = Join-Path $repo 'artifacts\theme-edit'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

function Invoke-Capture([hashtable]$cfg)
{
    $out = Join-Path $env:TEMP ("ds-te-" + [Guid]::NewGuid().ToString('N') + '.txt')
    $env:DS_UI_SHOT = Join-Path $dir 'smoke-main.png'
    $env:DS_UI_THEMEEDIT = '1'
    $env:DS_UI_THEMEEDIT_MODE = $cfg.Mode
    $env:DS_UI_THEMEEDIT_SHOT_DIR = $dir

    $choice = if ($cfg.Material) { $cfg.Material } elseif ($Choice) { $Choice } else { '' }
    if ($choice) { $env:DS_UI_THEMEEDIT_MATERIAL = $choice } else { Remove-Item Env:DS_UI_THEMEEDIT_MATERIAL -ErrorAction SilentlyContinue }
    if ($cfg.Force) { $env:DS_MATERIAL_FORCE = $cfg.Force } else { Remove-Item Env:DS_MATERIAL_FORCE -ErrorAction SilentlyContinue }
    if ($cfg.Transient) { $env:DS_UI_THEMEEDIT_TRANSIENT = $cfg.Transient } else { Remove-Item Env:DS_UI_THEMEEDIT_TRANSIENT -ErrorAction SilentlyContinue }
    if ($cfg.Editor) { $env:DS_UI_THEMEEDIT_EDITOR = $cfg.Editor } else { Remove-Item Env:DS_UI_THEMEEDIT_EDITOR -ErrorAction SilentlyContinue }
    $scale = if ($cfg.Scale) { $cfg.Scale } elseif ($Scale -gt 0) { "$Scale" } else { '' }
    $theme = if ($cfg.Theme) { $cfg.Theme } elseif ($Theme) { $Theme } else { '' }
    if ($scale) { $env:DS_UI_THEMEEDIT_SCALE = $scale } else { Remove-Item Env:DS_UI_THEMEEDIT_SCALE -ErrorAction SilentlyContinue }
    if ($theme) { $env:DS_UI_THEMEEDIT_THEME = $theme } else { Remove-Item Env:DS_UI_THEMEEDIT_THEME -ErrorAction SilentlyContinue }

    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 16
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }

    Get-Content $out -ErrorAction SilentlyContinue |
        Select-String 'SHOT=|THEMEEDIT|SCOPE|loaded=' |
        ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 场景 → 配置。
$scenes = [ordered]@{
    'material-system'           = @{ Mode = 'material'; Material = 'system' }
    'material-solid'            = @{ Mode = 'material'; Material = 'solid' }
    'material-mica'             = @{ Mode = 'material'; Material = 'mica' }
    'material-acrylic'          = @{ Mode = 'material'; Material = 'acrylic' }
    'transient-confirm'         = @{ Mode = 'transient'; Transient = 'confirm' }
    'transient-prompt'          = @{ Mode = 'transient'; Transient = 'prompt' }
    'fallback-win10'            = @{ Mode = 'material-fallback'; Force = 'win10' }
    'fallback-linux'            = @{ Mode = 'material-fallback'; Force = 'linux' }
    'fallback-macos'            = @{ Mode = 'material-fallback'; Force = 'macos' }
    'fallback-rdp'              = @{ Mode = 'material-fallback'; Force = 'rdp' }
    'fallback-hc'               = @{ Mode = 'material-fallback'; Force = 'high-contrast' }
    'fallback-transparency-off' = @{ Mode = 'material-fallback'; Force = 'transparency-off' }
    'editor-font-family'        = @{ Mode = 'editor'; Editor = 'font-family' }
    'editor-font-size'          = @{ Mode = 'editor'; Editor = 'font-size' }
    'editor-line-height'        = @{ Mode = 'editor'; Editor = 'line-height' }
    'editor-ligatures'          = @{ Mode = 'editor'; Editor = 'ligatures' }
    'editor-folding'            = @{ Mode = 'editor'; Editor = 'folding' }
    'editor-smart-keys'         = @{ Mode = 'editor'; Editor = 'smart-keys' }
    'lang-switch'               = @{ Mode = 'lang' }
    'pseudo'                    = @{ Mode = 'pseudo'; Scale = $(if ($Scale) { "$Scale" } else { '' }); Theme = $Theme }
    'scope'                     = @{ Mode = 'scope' }
}

if ($Scene -eq 'all')
{
    foreach ($entry in $scenes.GetEnumerator())
    {
        Write-Host ("==> " + $entry.Key)
        Invoke-Capture $entry.Value
    }
}
else
{
    if (-not $scenes.Contains($Scene))
    {
        throw ("未知场景：" + $Scene + "；可选：" + ($scenes.Keys -join ', '))
    }
    Write-Host ("==> " + $Scene)
    Invoke-Capture $scenes[$Scene]
}

Write-Host 'CAPTURE_DONE'
