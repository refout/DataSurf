# 数据源对话框交互态取证采集脚本。
# 仅在自检环境变量门控下运行：DS_UI_DLG2=1；正常启动路径不读取本脚本、不调用钩子。
# 逐状态起真实 DataSurf.exe，走 RenderTargetBitmap 离屏栅格化（无头 xunit 不栅格化）。
$ErrorActionPreference = "Stop"
$env:PATH = "C:\Program Files\dotnet;C:\Program Files\Git\cmd;C:\Program Files\GitHub CLI;" + $env:PATH

$repoRoot = $PSScriptRoot | Split-Path -Parent | Split-Path -Parent
$exe = Join-Path $repoRoot "src\DataSurf\bin\Debug\net11.0\DataSurf.exe"
$outDir = Join-Path $PSScriptRoot "states"
New-Item -ItemType Directory -Force $outDir | Out-Null

# state: DS_UI_DLG2_STATE 令牌；page: DS_UI_DLG2_PAGE；file: 输出文件名。
$manifest = @(
  @{ State = "";                 Page = 0; File = "general-default.png" },
  @{ State = "focus:name";       Page = 0; File = "input-focus-name.png" },
  @{ State = "focus:provider";   Page = 0; File = "combobox-focus-provider.png" },
  @{ State = "hover:ok";         Page = 0; File = "button-hover-ok.png" },
  @{ State = "pressed:ok";       Page = 0; File = "button-pressed-ok.png" },
  @{ State = "hover:icon";       Page = 0; File = "toolbar-icon-hover.png" },
  @{ State = "hover:link";       Page = 0; File = "link-hover-comment.png" },
  @{ State = "hover:segmented";  Page = 0; File = "segmented-hover.png" },
  @{ State = "hover:icon";       Page = 4; File = "advanced-toolbar-hover.png" },
  @{ State = "";                 Page = 1; File = "options-default.png" },
  @{ State = "disabled-apply";   Page = 0; File = "button-disabled-apply.png" },
  @{ State = "disabled-transport";Page = 2; File = "transport-disabled.png" },
  @{ State = "selected-advanced";Page = 4; File = "advanced-row-selected.png" },
  @{ State = "";                 Page = 2; File = "sshssl-default.png" },
  @{ State = "";                 Page = 4; File = "advanced-default.png" },

  # 本轮修复取证（编号对应 docs/connect-dialog-interaction-states.md 与 parity-table §11）。
  @{ State = "hover:row";        Page = 0; File = "fixed-02-list-row-hover.png" },
  @{ State = "hover:rail-tool";  Page = 0; File = "fixed-04-toolbar-icon-hover.png" },
  @{ State = "hover:rail-entry"; Page = 0; File = "fixed-06-rail-icon-hover.png" },
  @{ State = "hover:link";       Page = 0; File = "fixed-13-link-hover.png" },
  @{ State = "hover:segmented";  Page = 0; File = "fixed-18-segmented-hover.png" },
  @{ State = "hover:url";        Page = 0; File = "fixed-19-url-expand-hover.png" },
  @{ State = "";                 Page = 1; File = "fixed-23-timeout-disabled.png" },
  @{ State = "options-editor";   Page = 1; File = "fixed-options-label-no-trim.png" },
  @{ State = "options-bottom";   Page = 1; File = "fixed-options-editor-scroll-bottom.png" }
)

function Invoke-Capture([string]$state, [string]$page, [string]$file)
{
  $shot = Join-Path $outDir $file
  $env:DS_UI_SHOT = "none"
  $env:DS_UI_DLG2 = "1"
  $env:DS_UI_DLG2_PAGE = $page
  $env:DS_UI_DLG2_STATE = $state
  $env:DS_UI_DLG2_SHOT = $shot
  $env:DS_UI_DLG2_SCALE = "1"
  $env:DS_THEME = "light"
  $env:DS_PROVIDER = "postgres"
  $env:DS_SCHEMAS = "public"

  Write-Host "CAPTURE state='$state' page=$page -> $file"
  $proc = Start-Process -FilePath $exe -PassThru -NoNewWindow -Wait -RedirectStandardOutput "$env:TEMP\dls2-out.txt" -RedirectStandardError "$env:TEMP\dls2-err.txt"
  $bytes = if (Test-Path $shot) { (Get-Item $shot).Length } else { 0 }
  Write-Host "  exit=$($proc.ExitCode) bytes=$bytes"
}

foreach ($row in $manifest)
{
  Invoke-Capture $row.State $row.Page $row.File
}
