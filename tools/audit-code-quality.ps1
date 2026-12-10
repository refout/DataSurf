<#
.SYNOPSIS
    DataSurf 代码质量只读体检：结构统计、禁忌写法、注释缺口与 partial 拆分分布。

.DESCRIPTION
    本脚本只读取源码，不修改任何 src/**、不调用 dotnet build、不触碰 git 状态。
    统计口径与 docs/code-layout.md、docs/comment-conventions.md、.editorconfig、
    Directory.Build.props 保持一致：
      - 新文件硬限 600 行；存量 >1000 必须拆；单类型 1500 行；
      - 单方法 60 行（Build* 放宽到 100）；分部数 >8 仅作为审计信号；
      - 目录直接包含 .cs 软上限 20；禁 Utils/Helpers/Common 兜底目录。
    启发式项（方法体行数、空 catch、注释掉的代码）按文件:行列出，供人工复核，
    不直接等同于编译器结论。

.PARAMETER RepoRoot
    仓库根目录，默认取脚本上级目录。

.PARAMETER OutFile
    可选：把汇总文本写入指定文件；不传则只输出到控制台。

.EXAMPLE
    pwsh tools/audit-code-quality.ps1
    pwsh tools/audit-code-quality.ps1 -OutFile C:\Temp\dsbuild-audit\audit-stats.txt
#>
[CmdletBinding()]
param(
    [string]$RepoRoot,
    [string]$OutFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $RepoRoot) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}

$srcDir = Join-Path $RepoRoot 'src'

# 生成物与机器生成文件不参与手写代码统计。
$script:GeneratedPattern = '\.(g\.cs|Designer\.cs)$|/(obj|bin)/|AssemblyAttributes\.cs$|GlobalUsings\.g\.cs$'

function Test-GeneratedFile([string]$relativePath) {
    return $relativePath -match $script:GeneratedPattern
}

# 自检/冒烟资产：O 线迁走前单列，不计入生产代码质量评价。
function Test-SelfCheckAsset([string]$relativePath) {
    return $relativePath -match '/(SelfChecks?|Smoke2?|SelfTest)/' -or
           $relativePath -match '(SelfCheck|SelfTest|Smoke|Capture)[^/]*\.cs$'
}

function Get-SourceFiles {
    param([string]$Root)
    if (-not (Test-Path $Root)) { return @() }
    Get-ChildItem $Root -Recurse -File -Filter '*.cs' |
        ForEach-Object {
            $rel = $_.FullName.Substring($RepoRoot.Length).Replace('\', '/')
            if (-not (Test-GeneratedFile $rel)) {
                [pscustomobject]@{
                    FullName = $_.FullName
                    Relative = $rel
                    Lines    = (Get-Content $_.FullName).Count
                    IsSelfCheck = (Test-SelfCheckAsset $rel)
                }
            }
        }
}

$files = @(Get-SourceFiles $srcDir)

# ---------------------------------------------------------------------------
# 1. 清单与规模分布
# ---------------------------------------------------------------------------
$production = @($files | Where-Object { -not $_.IsSelfCheck })
$assets     = @($files | Where-Object { $_.IsSelfCheck })

$bucketLe600   = @($production | Where-Object { $_.Lines -le 600 })
$bucket6011000 = @($production | Where-Object { $_.Lines -gt 600 -and $_.Lines -le 1000 })
$bucketOver1k  = @($production | Where-Object { $_.Lines -gt 1000 })

$report = New-Object System.Collections.Generic.List[string]
function Add-Line([string]$line = '') { $report.Add($line) }

Add-Line '== 1. 清单与文件规模分布（生产代码，不含自检/冒烟资产）=='
Add-Line ("源码 .cs 文件：{0}（生产 {1}，自检/冒烟资产 {2}）" -f $files.Count, $production.Count, $assets.Count)
Add-Line ("总行数：{0}" -f ($files | Measure-Object Lines -Sum).Sum)
Add-Line ("≤600 行：{0} 个；601–1000 行：{1} 个；>1000 行：{2} 个" -f $bucketLe600.Count, $bucket6011000.Count, $bucketOver1k.Count)
Add-Line ''
Add-Line '>1000 行（存量超限，必须拆）：'
foreach ($f in ($bucketOver1k | Sort-Object Lines -Descending)) {
    Add-Line ("  {0,5} 行  {1}" -f $f.Lines, $f.Relative)
}
Add-Line ''
Add-Line '601–1000 行（逼近新硬限 600）：'
foreach ($f in ($bucket6011000 | Sort-Object Lines -Descending)) {
    Add-Line ("  {0,5} 行  {1}" -f $f.Lines, $f.Relative)
}

# ---------------------------------------------------------------------------
# 2. 目录规模与命名守卫
# ---------------------------------------------------------------------------
Add-Line ''
Add-Line '== 2. 目录 .cs 计数（软上限 20）与兜底目录命名 =='
$dirs = $production | Group-Object { Split-Path $_.Relative -Parent }
$overLimit = @($dirs | Where-Object { $_.Count -gt 20 } | Sort-Object Count -Descending)
if ($overLimit.Count -eq 0) {
    Add-Line '无目录超过 20 个 .cs。'
} else {
    foreach ($d in $overLimit) { Add-Line ("  {0,3} 个  {1}" -f $d.Count, $d.Name) }
}
$forbidden = @()
Get-ChildItem $srcDir -Recurse -Directory | ForEach-Object {
    $name = $_.Name
    if ($name -in @('Utils', 'Helpers', 'Common')) {
        $forbidden += $_.FullName.Substring($RepoRoot.Length).Replace('\', '/')
    }
}
if ($forbidden.Count -eq 0) {
    Add-Line '未发现 Utils/Helpers/Common 兜底目录。'
} else {
    foreach ($f in $forbidden) { Add-Line ("  违规目录：{0}" -f $f) }
}

# ---------------------------------------------------------------------------
# 3. partial 拆分分布（按类型聚合）
# ---------------------------------------------------------------------------
Add-Line ''
Add-Line '== 3. partial 类型拆分 Top 10（按类型总行数）=='
$partialByType = @{}
foreach ($f in $production) {
    foreach ($line in Get-Content $f.FullName) {
        if ($line -match 'partial\s+(?:class|struct|record\s+class|record)\s+(\w+)') {
            $type = $Matches[1]
            if (-not $partialByType.ContainsKey($type)) {
                $partialByType[$type] = [pscustomobject]@{ Files = New-Object System.Collections.Generic.List[string]; Lines = 0 }
            }
            if (-not $partialByType[$type].Files.Contains($f.Relative)) {
                $partialByType[$type].Files.Add($f.Relative)
                $partialByType[$type].Lines += $f.Lines
            }
        }
    }
}
$partialRanked = $partialByType.GetEnumerator() |
    ForEach-Object { [pscustomobject]@{ Type = $_.Key; Files = $_.Value.Files.Count; Lines = $_.Value.Lines } } |
    Sort-Object Lines -Descending
foreach ($p in ($partialRanked | Select-Object -First 10)) {
    $flag = if ($p.Files -gt 8) { '  [分部数>8 审计信号]' } else { '' }
    Add-Line ("  {0,-28} 文件 {1,2}  总行数 {2,5}{3}" -f $p.Type, $p.Files, $p.Lines, $flag)
}
$multiPartials = @($partialRanked | Where-Object { $_.Files -gt 1 })
Add-Line ("多分部类型合计：{0} 个；其中分部数 >8：{1} 个" -f $multiPartials.Count, @($multiPartials | Where-Object Files -gt 8).Count)

# ---------------------------------------------------------------------------
# 4. 方法体行数启发式统计
# ---------------------------------------------------------------------------
Add-Line ''
Add-Line '== 4. 方法体行数分布（启发式；Build* 放宽到 100 行）=='
$methodLe60 = 0; $method61100 = 0; $methodOver100 = 0
$longMethods = New-Object System.Collections.Generic.List[object]

function Get-MethodBodyLines {
    param([string[]]$Lines, [int]$SignatureIndex)
    $braceIndex = -1
    for ($j = $SignatureIndex; $j -lt $Lines.Count; $j++) {
        if ($Lines[$j] -match '\{') { $braceIndex = $j; break }
        if ($Lines[$j] -match ';\s*$') { return $null }
    }
    if ($braceIndex -lt 0) { return $null }
    $depth = 0; $started = $false
    for ($k = $braceIndex; $k -lt $Lines.Count; $k++) {
        $depth += ([regex]::Matches($Lines[$k], '\{')).Count
        $depth -= ([regex]::Matches($Lines[$k], '\}')).Count
        if ($started -and $depth -le 0) { return ($k - $braceIndex + 1) }
        $started = $true
    }
    return $null
}

$methodSignature = [regex]'^\s*(?:\[[^\]]*\]\s*)*(?:public|private|internal|protected|static|async|sealed|override|virtual|new|partial|readonly|unsafe|extern)\b.*\b(\w+)\s*\([^;]*\)\s*(?::[^\{]*)?\s*$'

foreach ($f in $production) {
    $lines = Get-Content $f.FullName
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $m = $methodSignature.Match($lines[$i])
        if (-not $m.Success) { continue }
        $body = Get-MethodBodyLines -Lines $lines -SignatureIndex $i
        if ($null -eq $body) { continue }
        $name = $m.Groups[1].Value
        $isBuild = $name -like 'Build*'
        $limit = if ($isBuild) { 100 } else { 60 }
        if ($body -le 60) { $methodLe60++ }
        elseif ($body -le $limit) { $method61100++ }
        else {
            $methodOver100++
            $longMethods.Add([pscustomobject]@{ File = $f.Relative; Line = $i + 1; Name = $name; Body = $body; Build = $isBuild })
        }
        $i = $i + [Math]::Max(0, ($body ?? 1) - 1)
    }
}
Add-Line ("≤60 行：{0}；61–100 行：{1}；>100 行：{2}" -f $methodLe60, $method61100, $methodOver100)
Add-Line '>100 行方法（启发式，需人工复核）：'
foreach ($m in ($longMethods | Sort-Object Body -Descending | Select-Object -First 20)) {
    Add-Line ("  {0,4} 行  {1}:{2}  {3}" -f $m.Body, $m.File, $m.Line, $m.Name)
}

# ---------------------------------------------------------------------------
# 5. 禁忌写法扫描
# ---------------------------------------------------------------------------
Add-Line ''
Add-Line '== 5. 禁忌写法与抑制项扫描 =='

$idiomPatterns = [ordered]@{
    'async void'                    = 'async\s+void\s'
    '阻塞等待 .Wait()'              = '\.Wait\(\)'
    '阻塞等待 GetAwaiter().GetResult()' = 'GetAwaiter\(\)\.GetResult\(\)'
    'Task.Run'                      = 'Task\.Run'
    'ConfigureAwait'                = 'ConfigureAwait'
    '#pragma warning disable'        = '#pragma\s+warning\s+disable'
    'SuppressMessage'                = 'SuppressMessage'
    '反射 MakeGenericType'           = 'MakeGenericType'
    '反射 Activator.CreateInstance'  = 'Activator\.CreateInstance'
    '反射 Type.GetType'              = 'Type\.GetType'
    '反射 Assembly.Load'             = 'Assembly\.Load'
    'dynamic 关键字'                = '\bdynamic\b'
}

$idiomHits = @{}
foreach ($key in $idiomPatterns.Keys) { $idiomHits[$key] = New-Object System.Collections.Generic.List[object] }

foreach ($f in $files) {
    $lineNo = 0
    foreach ($line in Get-Content $f.FullName) {
        $lineNo++
        foreach ($key in $idiomPatterns.Keys) {
            if ($line -match $idiomPatterns[$key]) {
                $idiomHits[$key].Add([pscustomobject]@{ File = $f.Relative; Line = $lineNo; Text = $line.Trim() })
            }
        }
    }
}
foreach ($key in $idiomPatterns.Keys) {
    Add-Line ("  {0,-34} {1,3} 处" -f $key, $idiomHits[$key].Count)
}

# .Result 单独列：区分 Task.Result 阻塞与同名属性访问，需人工分诊。
$resultHits = New-Object System.Collections.Generic.List[object]
foreach ($f in $files) {
    $lineNo = 0
    foreach ($line in Get-Content $f.FullName) {
        $lineNo++
        if ($line -match '\.Result\b') {
            $resultHits.Add([pscustomobject]@{ File = $f.Relative; Line = $lineNo; Text = $line.Trim() })
        }
    }
}
Add-Line ("  .Result 原始命中（含属性访问，需分诊）：{0} 处" -f $resultHits.Count)

# 空 catch：catch 块内仅注释或空白。
$emptyCatch = New-Object System.Collections.Generic.List[object]
foreach ($f in $production) {
    $lines = Get-Content $f.FullName
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match 'catch\s*(?:\([^)]*\))?\s*\{') {
            $body = New-Object System.Collections.Generic.List[string]
            $depth = 1; $k = $i + 1
            while ($k -lt $lines.Count -and $depth -gt 0) {
                $depth += ([regex]::Matches($lines[$k], '\{')).Count
                $depth -= ([regex]::Matches($lines[$k], '\}')).Count
                if ($depth -gt 0) { $body.Add($lines[$k]) }
                $k++
            }
            $meaningful = @($body | Where-Object { $_.Trim() -and $_.Trim() -notmatch '^//' })
            if ($meaningful.Count -eq 0) {
                $emptyCatch.Add([pscustomobject]@{ File = $f.Relative; Line = $i + 1 })
            }
        }
    }
}
Add-Line ("  空 catch（仅注释/空白）：{0} 处" -f $emptyCatch.Count)
foreach ($e in $emptyCatch) { Add-Line ("    {0}:{1}" -f $e.File, $e.Line) }

# 空引用压制符 !（排除 !=、!==、注释内出现）。
$nullForgiving = 0
foreach ($f in $files) {
    foreach ($line in Get-Content $f.FullName) {
        $code = ($line -split '//')[0]
        $nullForgiving += ([regex]::Matches($code, '(?<![=!])!(?![=])')).Count
    }
}
Add-Line ("  空引用压制符 ! 估计次数：{0}" -f $nullForgiving)

# ---------------------------------------------------------------------------
# 6. 注释缺口与流水账
# ---------------------------------------------------------------------------
Add-Line ''
Add-Line '== 6. 注释清单与装饰横幅 =='
$todoHits = New-Object System.Collections.Generic.List[object]
$banners  = New-Object System.Collections.Generic.List[object]
$commentedCode = New-Object System.Collections.Generic.List[object]
foreach ($f in $files) {
    $lineNo = 0
    foreach ($line in Get-Content $f.FullName) {
        $lineNo++
        if ($line -cmatch '\b(TODO|FIXME|HACK)\b') {
            $todoHits.Add([pscustomobject]@{ File = $f.Relative; Line = $lineNo; Text = $line.Trim() })
        }
        if ($line -match '^\s*//\s*(-{3,}|={3,}|\*{3,}|#{3,})') {
            $banners.Add([pscustomobject]@{ File = $f.Relative; Line = $lineNo })
        }
        # 被注释掉的代码：// 后紧跟代码关键字并以 ; 或 { 结尾。
        if ($line -match '^\s*//\s*(using|var|return|if|for|foreach|while|switch|public|private|internal|await|try|catch)\b.*[;{]\s*$') {
            $commentedCode.Add([pscustomobject]@{ File = $f.Relative; Line = $lineNo })
        }
    }
}
Add-Line ("  TODO/FIXME/HACK/XXX：{0} 处" -f $todoHits.Count)
Add-Line ("  装饰横幅（---/===/***/###）：{0} 处" -f $banners.Count)
Add-Line ("  疑似注释掉的代码块：{0} 处" -f $commentedCode.Count)
foreach ($b in ($banners | Select-Object -First 20)) { Add-Line ("    {0}:{1}" -f $b.File, $b.Line) }

# ForTest 测试钩子统计。
$forTest = 0
foreach ($f in $production) {
    foreach ($line in Get-Content $f.FullName) {
        if ($line -match 'ForTest\b') { $forTest++ }
    }
}
Add-Line ("  生产代码中 ForTest 钩子出现行数：{0}" -f $forTest)

# ---------------------------------------------------------------------------
# 输出
# ---------------------------------------------------------------------------
$text = ($report -join "`r`n")
Write-Output $text
if ($OutFile) {
    $outDir = Split-Path -Parent $OutFile
    if ($outDir -and -not (Test-Path $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
    [System.IO.File]::WriteAllText($OutFile, $text + "`r`n", [System.Text.UTF8Encoding]::new($false))
}
