<#
.SYNOPSIS
    i18n 中英词条全量对账：resx / g.cs / 代码取串点六类维度核查。

.DESCRIPTION
    对账维度：
      1. en/zh 键集合差集（只 en / 只 zh）；
      2. 空值或空白值条目；
      3. resx 与 I18nResources.g.cs 不同步（双向）；
      4. 代码引用但 resx 缺失（文件:行 + key）；
      5. resx 有但代码从未引用（死键，列出但不删，待产品确认后清理）；
      6. 键名规范违例（中文 / 分隔符 / 空键 / 首尾空格等明确违例）。

    取串入口覆盖：Ui.T("…")、Ui.Menu("…")、LocalizationService.Instance.Get("…")、
    包装 Get("…")；目录/枚举映射、菜单定义、switch 分支里以字面量出现且命中 resx
    键的字符串一并视为已引用。生成产物 g.cs 不计入「代码引用」，避免死键被字典字面量兜底。
    测试目录里的缺失 key 多为回退桩或非本地化调用，单列、不阻断；IP/IP:端口字面量排除。
    动态拼接 key（如按枚举/类型运行时拼出的键）无法静态对账，不在本脚本判定范围。

    退出码：存在「代码引用缺失 resx」或「resx/g.cs 不同步」返回 1，否则 0；
    死键与规范提示不阻断。

.PARAMETER RepoPath
    仓库根目录，默认脚本上一级。

.PARAMETER Json
    输出机读 JSON。

.PARAMETER ReportPath
    把明细清单写入指定 markdown 文件。

.EXAMPLE
    pwsh tools/audit-i18n-keys.ps1
    pwsh tools/audit-i18n-keys.ps1 -Json
#>
param(
    [string]$RepoPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Json,
    [string]$ReportPath
)

$ErrorActionPreference = 'Stop'

$resourcesDir = Join-Path $RepoPath 'src/DataSurf.Core/Localization/Resources'
$enPath = Join-Path $resourcesDir 'ui.resx'
$zhPath = Join-Path $resourcesDir 'ui.zh-CN.resx'
$gPath = Join-Path $RepoPath 'src/DataSurf.Core/Localization/Generated/I18nResources.g.cs'

function Read-Resx([string]$path) {
    [xml]$xml = Get-Content -LiteralPath $path -Raw -Encoding UTF8
    $map = [ordered]@{}
    foreach ($data in $xml.root.data) {
        $map[$data.name] = [string]$data.value
    }
    return $map
}

function Get-GcsKeys([string]$gPath, [string]$dictName) {
    $text = [System.IO.File]::ReadAllText($gPath)
    $start = $text.IndexOf("IReadOnlyDictionary<string, string> $dictName")
    if ($start -lt 0) { return [System.Collections.Generic.HashSet[string]]::new() }
    $segment = $text.Substring($start)
    $set = [System.Collections.Generic.HashSet[string]]::new()
    $rx = [regex]'^\s*\["((?:[^"\\]|\\.)*)"\] ='
    foreach ($line in ($segment -split "`n")) {
        $m = $rx.Match($line)
        if ($m.Success) { [void]$set.Add($m.Groups[1].Value) }
    }
    return $set
}

$en = Read-Resx $enPath
$zh = Read-Resx $zhPath
$gEn = Get-GcsKeys $gPath 'EnUs'
$gZh = Get-GcsKeys $gPath 'ZhCn'

$enKeys = [System.Collections.Generic.HashSet[string]]::new()
foreach ($k in $en.Keys) { [void]$enKeys.Add($k) }
$zhKeys = [System.Collections.Generic.HashSet[string]]::new()
foreach ($k in $zh.Keys) { [void]$zhKeys.Add($k) }

# --- 代码取串字面量扫描 ---
$codeRefs = [System.Collections.Generic.List[object]]::new()
$codeKeys = [System.Collections.Generic.HashSet[string]]::new()
$csFiles = Get-ChildItem -Path $RepoPath -Recurse -Filter *.cs -File |
    Where-Object { $_.FullName -notmatch '\\bin\\|\\obj\\' }

$callRx = [regex]'Ui\.(?:T|Menu)\(\s*"((?:[^"\\]|\\.)*)"|\.Get\(\s*"((?:[^"\\]|\\.)*)"'
$allStrRx = [regex]'"((?:[^"\\]|\\.)*)"'
$ipRx = [regex]'^\d{1,3}(\.\d{1,3}){3}(:\d+)?$'
foreach ($file in $csFiles) {
    $rel = $file.FullName.Substring($RepoPath.Length + 1) -replace '\\', '/'
    $isTest = $rel.StartsWith('tests/')
    $isGenerated = $rel -like '*Localization/Generated/*'
    $lines = [System.IO.File]::ReadAllLines($file.FullName)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        foreach ($m in $callRx.Matches($lines[$i])) {
            $key = if ($m.Groups[1].Success) { $m.Groups[1].Value } else { $m.Groups[2].Value }
            if ([string]::IsNullOrWhiteSpace($key)) { continue }
            # 排除 IP/IP:端口等非本地化字面量（KnownHosts.Get(ip, port) 等误抓）。
            if ($ipRx.IsMatch($key)) { continue }
            $codeRefs.Add([pscustomobject]@{ File = $rel; Line = $i + 1; Key = $key; IsTest = $isTest })
            if ($enKeys.Contains($key)) { [void]$codeKeys.Add($key) }
        }
        # 目录/枚举映射、菜单定义、switch 分支里以字面量出现且命中 resx 键的，一并视为已引用；
        # 生成产物 g.cs 不计入「代码引用」，避免死键判定被字典字面量兜底。
        if (-not $isGenerated) {
            foreach ($m in $allStrRx.Matches($lines[$i])) {
                $k = $m.Groups[1].Value
                if ($enKeys.Contains($k)) { [void]$codeKeys.Add($k) }
            }
        }
    }
}

# --- 1. en/zh 差集 ---
$onlyEn = $enKeys.Where({ -not $zhKeys.Contains($_) }) | Sort-Object
$onlyZh = $zhKeys.Where({ -not $enKeys.Contains($_) }) | Sort-Object

# --- 2. 空值 / 空白值 ---
$emptyValues = [System.Collections.Generic.List[object]]::new()
foreach ($key in $enKeys) {
    if ([string]::IsNullOrWhiteSpace($en[$key])) {
        $emptyValues.Add([pscustomobject]@{ Key = $key; Side = 'en'; Value = $en[$key] })
    }
}
foreach ($key in $zhKeys) {
    if ([string]::IsNullOrWhiteSpace($zh[$key])) {
        $emptyValues.Add([pscustomobject]@{ Key = $key; Side = 'zh'; Value = $zh[$key] })
    }
}

# --- 3. resx / g.cs 不同步（双向）---
$enResxMissingG = $enKeys.Where({ -not $gEn.Contains($_) }) | Sort-Object
$enGMissingResx = $gEn.Where({ -not $enKeys.Contains($_) }) | Sort-Object
$zhResxMissingG = $zhKeys.Where({ -not $gZh.Contains($_) }) | Sort-Object
$zhGMissingResx = $gZh.Where({ -not $zhKeys.Contains($_) }) | Sort-Object

# --- 4. 代码引用但 resx 缺失 ---
# 测试目录里的缺失 key 多为回退桩或非本地化调用，单列、不阻断；其余为阻断项。
$missingRefs = $codeRefs.Where({ -not $_.IsTest -and -not $enKeys.Contains($_.Key) }) |
    Sort-Object File, Line, Key
$testRefMissing = $codeRefs.Where({ $_.IsTest -and -not $enKeys.Contains($_.Key) }) |
    Sort-Object File, Line, Key
$codeMissingResx = $missingRefs.Key | Sort-Object -Unique

# --- 5. 死键：resx 有但代码未引用 ---
$deadKeys = $enKeys.Where({ -not $codeKeys.Contains($_) }) | Sort-Object

# --- 6. 键名规范违例 ---
$namingIssues = [System.Collections.Generic.List[object]]::new()
foreach ($key in $enKeys) {
    $problems = [System.Collections.Generic.List[string]]::new()
    if ([string]::IsNullOrWhiteSpace($key)) { $problems.Add('空键名') }
    if ($key -ne $key.Trim()) { $problems.Add('首尾含空格') }
    if ($key -match '[一-鿿]') { $problems.Add('键名含中文') }
    if ($key -match '[.:;]') { $problems.Add('键名含 . : ; 分隔符') }
    if ($problems.Count -gt 0) {
        $namingIssues.Add([pscustomobject]@{ Key = $key; Problems = ($problems -join '；') })
    }
}

$summary = [pscustomobject]@{
    EnCount            = $enKeys.Count
    ZhCount            = $zhKeys.Count
    CodeRefCount       = $codeRefs.Count
    CodeUniqueKeyCount = $codeKeys.Count
    OnlyEn             = $onlyEn.Count
    OnlyZh             = $onlyZh.Count
    EmptyValues        = $emptyValues.Count
    EnResxMissingG     = $enResxMissingG.Count
    EnGMissingResx     = $enGMissingResx.Count
    ZhResxMissingG    = $zhResxMissingG.Count
    ZhGMissingResx     = $zhGMissingResx.Count
    CodeMissingResx    = $codeMissingResx.Count
    TestRefMissing     = $testRefMissing.Count
    DeadKeys           = $deadKeys.Count
    NamingIssues       = $namingIssues.Count
}

if ($ReportPath) {
    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add('# i18n 键对账明细（audit-i18n-keys.ps1）')
    $lines.Add('')
    $lines.Add("en=$($summary.EnCount)  zh=$($summary.ZhCount)  代码引用 $($summary.CodeRefCount) 处 / $($summary.CodeUniqueKeyCount) 个唯一键。")
    $lines.Add('')

    function Add-Section($title, $items, $render) {
        $lines.Add("## $title")
        if (-not $items -or $items.Count -eq 0) { $lines.Add('（无）'); $lines.Add(''); return }
        foreach ($it in $items) { $lines.Add((& $render $it)) }
        $lines.Add('')
    }

    Add-Section "只在 en（$($onlyEn.Count)）" $onlyEn { param($k) "- $k" }
    Add-Section "只在 zh（$($onlyZh.Count)）" $onlyZh { param($k) "- $k" }
    Add-Section "空值 / 空白值（$($emptyValues.Count)）" $emptyValues { param($x) "- [$($x.Side)] $($x.Key) = [$($x.Value)]" }
    Add-Section "en resx 有而 g.cs 无（$($enResxMissingG.Count)）" $enResxMissingG { param($k) "- $k" }
    Add-Section "en g.cs 有而 resx 无（$($enGMissingResx.Count)）" $enGMissingResx { param($k) "- $k" }
    Add-Section "zh resx 有而 g.cs 无（$($zhResxMissingG.Count)）" $zhResxMissingG { param($k) "- $k" }
    Add-Section "zh g.cs 有而 resx 无（$($zhGMissingResx.Count)）" $zhGMissingResx { param($k) "- $k" }
    Add-Section "代码引用但 resx 缺失（$($missingRefs.Count)）" $missingRefs { param($x) "- $($x.File):$($x.Line) $($x.Key)" }
    Add-Section "测试目录缺失 key（$($testRefMissing.Count)，回退桩/非本地化调用，不阻断）" $testRefMissing { param($x) "- $($x.File):$($x.Line) $($x.Key)" }
    Add-Section "死键：resx 有代码未引用（$($deadKeys.Count)，不删，待产品确认）" $deadKeys { param($k) "- $k" }
    Add-Section "键名规范违例（$($namingIssues.Count)）" $namingIssues { param($x) "- $($x.Key) — $($x.Problems)" }

    [System.IO.File]::WriteAllLines($ReportPath, $lines, [System.Text.UTF8Encoding]::new($false))
}

if ($Json) {
    $payload = [pscustomobject]@{
        Summary = $summary
        OnlyEn = $onlyEn
        OnlyZh = $onlyZh
        EmptyValues = $emptyValues
        EnResxMissingG = $enResxMissingG
        EnGMissingResx = $enGMissingResx
        ZhResxMissingG = $zhResxMissingG
        ZhGMissingResx = $zhGMissingResx
        CodeMissingResx = $codeMissingResx
        MissingRefs = $missingRefs
        TestRefMissing = $testRefMissing
        DeadKeys = $deadKeys
        NamingIssues = $namingIssues
    }
    $payload | ConvertTo-Json -Depth 6
} else {
    Write-Host "i18n 对账：en=$($summary.EnCount) zh=$($summary.ZhCount) 代码引用 $($summary.CodeRefCount) 处 / $($summary.CodeUniqueKeyCount) 键"
    Write-Host "  只 en=$($summary.OnlyEn)  只 zh=$($summary.OnlyZh)  空值=$($summary.EmptyValues)"
    Write-Host "  resx/g.cs 不同步：en 缺 g=$($summary.EnResxMissingG) g 缺 resx=$($summary.EnGMissingResx)；zh 缺 g=$($summary.ZhResxMissingG) g 缺 resx=$($summary.ZhGMissingResx)"
    Write-Host "  代码引用缺失 resx=$($summary.CodeMissingResx)（测试桩 $($summary.TestRefMissing)）  死键=$($summary.DeadKeys)  规范违例=$($summary.NamingIssues)"
    if ($ReportPath) { Write-Host "明细已写入：$ReportPath" }
}

# 阻断条件：代码引用缺失 resx，或 resx/g.cs 不同步。
$blocking = $codeMissingResx.Count + $enResxMissingG.Count + $enGMissingResx.Count + $zhResxMissingG.Count + $zhGMissingResx.Count
if ($blocking -gt 0) { exit 1 } else { exit 0 }
