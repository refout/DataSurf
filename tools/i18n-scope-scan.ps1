<# 扫描本批范围内 .cs 文件里含中文的双引号字面量，对照 zh-CN 资源值，输出已覆盖 / 未覆盖清单。#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
)

$ErrorActionPreference = 'Stop'
[xml]$zh = Get-Content -LiteralPath (Join-Path $RepoPath 'src/DataSurf.Core/Localization/Resources/ui.zh-CN.resx') -Raw -Encoding UTF8
$zhByValue = @{}
foreach ($d in $zh.root.data) { $zhByValue[[string]$d.value] = [string]$d.name }

$scopeDirs = @(
    'src/DataSurf.Desktop/Shell',
    'src/DataSurf.Desktop/Workspace'
)
$exclude = @('SelfCheck', 'I18nSelfCheck')
$lit = [regex]'"([^"]*(?:\\.[^"]*)*)"'
$cjk = [regex]'[一-鿿]'

$matched = @{}
$unmatched = @{}
foreach ($dir in $scopeDirs) {
    $full = Join-Path $RepoPath $dir
    if (-not (Test-Path $full)) { continue }
    foreach ($file in Get-ChildItem $full -Recurse -File -Filter *.cs) {
        if ($exclude | Where-Object { $file.Name.Contains($_) }) { continue }
        foreach ($line in [System.IO.File]::ReadAllLines($file.FullName)) {
            if ($line.TrimStart().StartsWith('//') -or $line.TrimStart().StartsWith('///')) { continue }
            foreach ($m in $lit.Matches($line)) {
                $text = $m.Groups[1].Value
                if (-not $cjk.IsMatch($text)) { continue }
                $key = $null
                if ($zhByValue.ContainsKey($text)) { $key = $zhByValue[$text] }
                elseif ($text -match '^([^\t]+)\t') {
                    $head = $Matches[1]
                    if ($zhByValue.ContainsKey($head)) { $key = $zhByValue[$head] }
                }
                $rel = $file.FullName.Replace($RepoPath, '').TrimStart('\')
                if ($key) {
                    if (-not $matched.ContainsKey($key)) { $matched[$key] = New-Object System.Collections.Generic.List[string] }
                    $matched[$key].Add("$rel :: $text")
                }
                else {
                    if (-not $unmatched.ContainsKey($text)) { $unmatched[$text] = New-Object System.Collections.Generic.List[string] }
                    $unmatched[$text].Add("$rel")
                }
            }
        }
    }
}

Write-Output "=== MATCHED KEYS: $($matched.Count) ==="
Write-Output "=== UNMATCHED LITERALS: $($unmatched.Count) ==="
foreach ($kv in $unmatched.GetEnumerator() | Sort-Object Name) {
    Write-Output ("[{0}]  {1}" -f $kv.Key, ($kv.Value -join '; '))
}
