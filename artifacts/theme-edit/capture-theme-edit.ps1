# THEME-EDITOR-WIRE 证据截图采集：材质四档 + 回退矩阵、临时小窗作用范围、编辑器前后对照、语言热刷新、伪本地化矩阵。
# 用法：在仓库根目录执行 `pwsh -File artifacts\theme-edit\capture-theme-edit.ps1`
$ErrorActionPreference = 'Stop'
$repo = 'C:\ds-wt-theme-edit'
$exe = Join-Path $repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
$dir = Join-Path $repo 'artifacts\theme-edit'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

function Invoke-Capture([string]$mode, [string]$material, [string]$force)
{
    $out = Join-Path $env:TEMP ("ds-te-" + [Guid]::NewGuid().ToString('N') + '.txt')
    $env:DS_UI_SHOT = Join-Path $dir 'smoke-main.png'
    $env:DS_UI_THEMEEDIT = '1'
    $env:DS_UI_THEMEEDIT_MODE = $mode
    $env:DS_UI_THEMEEDIT_SHOT_DIR = $dir
    if ($material)
    {
        $env:DS_UI_THEMEEDIT_MATERIAL = $material
    }
    else
    {
        Remove-Item Env:DS_UI_THEMEEDIT_MATERIAL -ErrorAction SilentlyContinue
    }

    if ($force)
    {
        $env:DS_MATERIAL_FORCE = $force
    }
    else
    {
        Remove-Item Env:DS_MATERIAL_FORCE -ErrorAction SilentlyContinue
    }

    $p = Start-Process -FilePath $exe -RedirectStandardOutput $out -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 16
    if (-not $p.HasExited)
    {
        Stop-Process -Id $p.Id -Force
    }

    Get-Content $out -ErrorAction SilentlyContinue |
        Select-String 'SHOT=|THEMEEDIT|loaded=' |
        ForEach-Object { Write-Host $_.Line }
    Remove-Item $out -ErrorAction SilentlyContinue
}

# 材质四档（同一主窗同一内容）：跟随系统 / 纯色 / 云母 / 亚克力。
Invoke-Capture 'material' 'system' ''
Invoke-Capture 'material' 'solid' ''
Invoke-Capture 'material' 'mica' ''
Invoke-Capture 'material' 'acrylic' ''

# 临时小窗作用范围：确认框 / 输入框走亚克力。
Invoke-Capture 'transient' '' ''

# 回退矩阵场景：Win10 / Linux / macOS / RDP / 高对比度 / 系统透明关闭，设置页内联显示原因码。
Invoke-Capture 'material-fallback' '' 'win10'
Invoke-Capture 'material-fallback' '' 'linux'
Invoke-Capture 'material-fallback' '' 'macos'
Invoke-Capture 'material-fallback' '' 'rdp'
Invoke-Capture 'material-fallback' '' 'high-contrast'
Invoke-Capture 'material-fallback' '' 'transparency-off'

# 编辑器逐项改前/改后。
Invoke-Capture 'editor' '' ''

# 语言热刷新：en-US 一帧，zh-CN 一帧。
Invoke-Capture 'lang' '' ''

# 伪本地化矩阵：100/150/200% × 浅/深。
Invoke-Capture 'pseudo' '' ''

Write-Host 'CAPTURE_DONE'
