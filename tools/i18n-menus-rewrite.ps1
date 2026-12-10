<# 把 ShellWindow.Menus.cs 里能在 zh-CN 资源中精确命中的中文菜单字面量改走 Ui.T / Ui.Menu。
   未命中的字面量保留原样并打印，供人工补键。仅处理菜单装配位置，不动动作回调里的状态提示。#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
)

$ErrorActionPreference = 'Stop'
[xml]$zh = Get-Content -LiteralPath (Join-Path $RepoPath 'src/DataSurf.Core/Localization/Resources/ui.zh-CN.resx') -Raw -Encoding UTF8
$zhByValue = @{}
foreach ($d in $zh.root.data) { $zhByValue[[string]$d.value] = [string]$d.name }

$file = Join-Path $RepoPath 'src/DataSurf.Desktop/Shell/ShellWindow.Menus.cs'
$lines = [System.IO.File]::ReadAllLines($file)
$cjk = [regex]'[一-鿿]'
$unmatched = New-Object System.Collections.Generic.List[string]

function Resolve-Literal([string]$raw, [string]$line)
{
    if (-not $script:zhByValue.ContainsKey($raw)) { return $null }
    return $script:zhByValue[$raw]
}

$patterns = @(
    @{ Re = 'Item\("(?<h>[^"]*)"'; Kind = 'Item' },
    @{ Re = 'CheckItem\("(?<h>[^"]*)"'; Kind = 'CheckItem' },
    @{ Re = 'Header = "(?<h>[^"]*)"'; Kind = 'Header' },
    @{ Re = 'ToolTip\.SetTip\(button, "(?<h>[^"]*)"\)'; Kind = 'Tip' },
    @{ Re = 'AutomationProperties\.SetName\(button, "(?<h>[^"]*)"\)'; Kind = 'Tip' }
)

for ($i = 0; $i -lt $lines.Count; $i++)
{
    $line = $lines[$i]
    foreach ($p in $patterns)
    {
        $m = [regex]::Match($line, $p.Re)
        if (-not $m.Success) { continue }
        $head = $m.Groups['h'].Value
        if (-not $cjk.IsMatch($head)) { continue }

        $hotkey = $null
        $keyText = $head
        if ($head.Contains('\t'))
        {
            $parts = $head -split '\\t', 2
            $keyText = $parts[0]
            $hotkey = $parts[1]
        }

        $key = Resolve-Literal $keyText $line
        if (-not $key)
        {
            $unmatched.Add("$($i + 1): $head")
            continue
        }

        $replacement = if ($hotkey)
        {
            'Ui.Menu("{0}", "{1}")' -f $key, $hotkey
        }
        else
        {
            'Ui.T("{0}")' -f $key
        }

        $old = '"' + $head + '"'
        $line = $line.Replace($old, $replacement)
    }

    # Group("中文", 首参在下一行的情况：本行直接出现 Group("中文"
    $gm = [regex]::Match($line, 'Group\("(?<h>[^"]*)"')
    if ($gm.Success)
    {
        $head = $gm.Groups['h'].Value
        if ($cjk.IsMatch($head) -and $zhByValue.ContainsKey($head))
        {
            $line = $line.Replace('"' + $head + '"', ('Ui.T("{0}")' -f $zhByValue[$head]))
        }
        elseif ($cjk.IsMatch($head))
        {
            $unmatched.Add("$($i + 1): Group $head")
        }
    }

    $lines[$i] = $line
}

[System.IO.File]::WriteAllLines($file, $lines, [System.Text.UTF8Encoding]::new($false))
Write-Output ("UNMATCHED=" + $unmatched.Count)
foreach ($u in $unmatched) { Write-Output $u }
