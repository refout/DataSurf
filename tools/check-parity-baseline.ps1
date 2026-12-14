<#
.SYNOPSIS
    §6.8 代码属性基线本地守卫：源码常量 / 显式赋值与文档登记值对齐检查。

.DESCRIPTION
    只覆盖 §6.8 中能在源码里 grep 到的常量或显式赋值；无头实测 / 主题默认项不在
    本脚本范围（实测值见 ui-parity-plan.md §5）。

    检查项分两类：
      - Tokens.cs 命名常量：正则解析 `public const double <Name> = <value>;`；
      - 分部文件显式赋值：在指定文件内用正则捕获数值，期望值须出现在实读集合中。

    每项比对源码实读值与文档回改后的期望值；不一致列入差异清单。
    退出码：0 表示无差异，1 表示存在差异。

    已接 CI 阻断：workflow `docs-guards` job 跑 `pwsh tools/check-parity-baseline.ps1`，
    退出码 1 即判失败；口径与验证记录见 `docs/ci-doc-guards.md`。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON（Summary + Checks 数组），供 CI 复用。

.EXAMPLE
    pwsh tools/check-parity-baseline.ps1
    pwsh tools/check-parity-baseline.ps1 -Json
#>

[CmdletBinding()]
param(
    [string]$RepoPath,
    [switch]$Json
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $RepoPath) {
    $RepoPath = (Split-Path -Parent $PSScriptRoot)
}

function Read-Text([string]$relative) {
    $full = Join-Path $RepoPath $relative
    if (-not (Test-Path -LiteralPath $full)) {
        throw "源码文件不存在：$relative"
    }
    return [System.IO.File]::ReadAllText($full)
}

function Get-TokenConstant([string]$source, [string]$name) {
    $pattern = 'public\s+const\s+double\s+' + [regex]::Escape($name) + '\s*=\s*([0-9.]+)\s*;'
    $m = [regex]::Match($source, $pattern)
    if (-not $m.Success) { return $null }
    return [double]$m.Groups[1].Value
}

# 捕获源码文本中所有匹配数值，返回 double 数组。
function Get-Numbers([string]$source, [string]$pattern) {
    $list = New-Object System.Collections.Generic.List[double]
    foreach ($m in [regex]::Matches($source, $pattern)) {
        $list.Add([double]$m.Groups[1].Value)
    }
    return $list.ToArray()
}

$tokensSource = Read-Text 'src/DataSurf.Desktop/Shell/Chrome/Tokens.cs'

$checks = New-Object System.Collections.Generic.List[object]

function Add-Check([string]$id, [string]$label, [double]$expected, [double[]]$actual, [string]$sourceRef) {
    $ok = $null -ne $actual -and ($actual -contains $expected)
    $checks.Add([pscustomobject]@{
        Id = $id
        Label = $label
        Expected = $expected
        Actual = if ($null -eq $actual) { $null } else { $actual }
        Pass = $ok
        Source = $sourceRef
    })
}

# ---- Tokens 命名常量 ----
$tokenExpectations = @(
    @('IconSize', 16),
    @('ButtonHeight', 28),
    @('ButtonIconSquare', 28),
    @('IconTextGap', 4),
    @('GroupGap', 8),
    @('PanelInset', 12),
    @('SectionGap', 16),
    @('BlockGap', 24)
)
foreach ($t in $tokenExpectations) {
    $name = $t[0]
    $expected = [double]$t[1]
    $actual = Get-TokenConstant $tokensSource $name
    Add-Check "Token.$name" "Tokens.$name" $expected @($actual) 'Tokens.cs'
}

# ---- 分部文件显式赋值 ----
$pageTabStrip = Read-Text 'src/DataSurf.Desktop/Connections/Profiles/PageTabStrip.cs'
Add-Check 'Pager.MinHeight' '分页条按钮 MinHeight' 32 `
    (Get-Numbers $pageTabStrip 'MinHeight\s*=\s*([0-9.]+)') 'PageTabStrip.cs:43'
Add-Check 'Pager.IconSize' '分页条图标尺寸' 16 `
    (Get-Numbers $pageTabStrip 'Icons\.View\([^,]+,\s*([0-9.]+)') 'PageTabStrip.cs:34'
Add-Check 'Pager.IconTextGap' '分页条图标-文字间距' 8 `
    (Get-Numbers $pageTabStrip 'Spacing\s*=\s*([0-9.]+),\s*VerticalAlignment = VerticalAlignment\.Center,\s*Children = \{ icon, label \}') 'PageTabStrip.cs:48'

$list = Read-Text 'src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.List.cs'
Add-Check 'List.EntryButtonHeight' '左栏入口按钮 Height' 32 `
    (Get-Numbers $list 'Height = ([0-9.]+)') 'ConnectDialog.List.cs:61-62'
Add-Check 'List.ToolButtonHeight' '左栏工具按钮 Height' 28 `
    (Get-Numbers $list 'Height = ([0-9.]+)') 'ConnectDialog.List.cs:152'
Add-Check 'List.ToolbarSpacing' '工具栏间距 Spacing' 4 `
    (Get-Numbers $list 'Orientation = Orientation\.Horizontal,\s*Spacing = ([0-9.]+)') 'ConnectDialog.List.cs:84'
Add-Check 'List.RowMarginTop' '列表行 Margin 上值' 24 `
    (Get-Numbers $list 'Margin = new Thickness\(([0-9.]+), 2, 8, 2\)') 'ConnectDialog.List.cs:305'
Add-Check 'List.BadgeGap' '徽标间距 Spacing' 8 `
    (Get-Numbers $list 'Orientation = Orientation\.Horizontal,\s*Spacing = ([0-9.]+),\s*VerticalAlignment = VerticalAlignment\.Center,\s*Children = \{ \},') 'ConnectDialog.List.cs:271'

$settings = Read-Text 'src/DataSurf.Desktop/Shell/Settings/SettingsWindow.cs'
Add-Check 'Settings.FooterButtonHeight' '设置窗底部按钮 Height' 32 `
    (Get-Numbers $settings 'MinWidth = 88,\s*Height = ([0-9.]+)') 'SettingsWindow.cs:148-150'
Add-Check 'Settings.FooterMargin' '底部按钮组 Margin 上值' 16 `
    (Get-Numbers $settings 'Margin = new Thickness\(0, ([0-9.]+), 0, 0\)') 'SettingsWindow.cs:180'

$hostSrc = Read-Text 'src/DataSurf.Desktop/Shell/Settings/SettingsWindowHost.cs'
Add-Check 'Host.CardPadding' '卡片 Padding 四边值' 16 `
    (Get-Numbers $hostSrc 'Padding = new Thickness\(([0-9.]+)\)') 'SettingsWindowHost.cs:197'
Add-Check 'Host.FieldHostSpacing' 'fieldHost Spacing' 12 `
    (Get-Numbers $hostSrc 'Orientation = Orientation\.Horizontal,\s*Spacing = ([0-9.]+)') 'SettingsWindowHost.cs:256'
Add-Check 'Host.LabelWidth' '标签列宽' 176 `
    (Get-Numbers $hostSrc 'Width = ([0-9.]+),\s*VerticalAlignment = VerticalAlignment\.Center') 'SettingsWindowHost.cs:232'

$dialog = Read-Text 'src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.cs'
Add-Check 'Dialog.Width' '弹窗窗口 Width' 996 `
    (Get-Numbers $dialog 'Width = ([0-9.]+)') 'ConnectDialog.cs:152'
Add-Check 'Dialog.Height' '弹窗窗口 Height' 639 `
    (Get-Numbers $dialog 'Height = ([0-9.]+)') 'ConnectDialog.cs:153'

$form = Read-Text 'src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.Form.cs'
Add-Check 'Form.GroupSpacing' '分组内控件 Spacing' 8 `
    (Get-Numbers $form 'var panel = new StackPanel \{ Spacing = ([0-9.]+) \}') 'ConnectDialog.Form.cs:120'
Add-Check 'Form.PageMargin' '分页内容 Margin 四边值' 16 `
    (Get-Numbers $form 'Margin = new Thickness\(([0-9.]+)\)') 'ConnectDialog.Form.cs:37'
Add-Check 'Form.DividerMarginY' '分隔线 Margin 上下值' 8 `
    (Get-Numbers $form 'Margin = new Thickness\(0, ([0-9.]+)\)') 'ConnectDialog.Form.cs:106'

$schemas = Read-Text 'src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.Schemas.cs'
Add-Check 'Schema.ToolButtonHeight' 'schema 工具栏按钮 Height' 28 `
    (Get-Numbers $schemas 'MinWidth = 32,\s*Height = ([0-9.]+)') 'ConnectDialog.Schemas.cs:196-197'

$test = Read-Text 'src/DataSurf.Desktop/Connections/Dialog/ConnectDialog.TestConnection.cs'
Add-Check 'Test.ResultLabelWidth' '测试结果标签列宽' 44 `
    (Get-Numbers $test 'Width = ([0-9.]+),\s*FontSize = 12') 'ConnectDialog.TestConnection.cs:174-175'

# ---- 汇总 ----
$failed = @($checks | Where-Object { -not $_.Pass })
$summary = [pscustomobject]@{
    Total = $checks.Count
    Passed = ($checks | Where-Object { $_.Pass }).Count
    Failed = $failed.Count
    Timestamp = (Get-Date).ToString('s')
}

if ($Json) {
    [pscustomobject]@{ Summary = $summary; Checks = $checks } | ConvertTo-Json -Depth 5
} else {
    Write-Host ("§6.8 基线守卫：{0} 项，通过 {1}，差异 {2}" -f $summary.Total, $summary.Passed, $summary.Failed)
    foreach ($c in $checks) {
        $mark = if ($c.Pass) { 'PASS' } else { 'FAIL' }
        $actual = if ($null -eq $c.Actual) { '<未取到>' } else { ($c.Actual -join ',') }
        Write-Host ("  [{0}] {1}：期望 {2}，源码实读 {3}（{4}）" -f $mark, $c.Label, $c.Expected, $actual, $c.Source)
    }
    if ($failed.Count -gt 0) {
        Write-Host ""
        Write-Host "差异清单："
        foreach ($f in $failed) {
            $actual = if ($null -eq $f.Actual) { '<未取到>' } else { ($f.Actual -join ',') }
            Write-Host ("  - {0}：期望 {1}，源码实读 {2}（{3}）" -f $f.Label, $f.Expected, $actual, $f.Source)
        }
    }
}

if ($failed.Count -gt 0) { exit 1 }
exit 0
