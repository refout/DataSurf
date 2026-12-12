<#
.SYNOPSIS
    DataSurf 性能基线采集：启动 / 连接 / 树加载 / 网格渲染 / 大表滚动，每项 N 轮取中位数与 P95。

.DESCRIPTION
    - 统一采集口径：Release 构建（-p:EnableSelfChecks=true），DS_DATASURF_DATA_ROOT 指向 %TEMP%，
      每项 -Runs 轮，记录原始样本 CSV、逐轮日志与汇总中位数 / P95。
    - 阶段：
      startup  冷启动：进程启动 → 主窗 Opened（复用 DS_PERF_COLDSTART 钩子）。
      connect  Provider/CLI 层连接：OpenAsync + PingAsync，postgres / mysql / sqlserver 各一轮。
      tree     PG 探针库对象树加载完成（强制重抓模型 → 展开分组 → 对象枚举稳定）。
      grid     结果集渲染：120 行 jsonb（event）+ 1000 行 series；分别记 sql / ui / render 耗时。
      scroll   1000 行网格滚到底再回顶，计帧平均 / P50 / P95；截图走 RenderTargetBitmap 离屏渲染。
    - 测量等进程自退，不提前强杀；离屏渲染一律 capture=offscreen-rtb（本机屏幕 DC 不可用）。
    - 本脚本不写 -p:ManagePackageVersionsCentrally=false。

.PARAMETER Runs
    每项测量轮数，默认 5。

.PARAMETER Only
    选取阶段，逗号分隔：startup,connect,tree,grid,scroll；默认全选。

.PARAMETER OutDir
    产物目录，默认 artifacts/perf-baseline。

.PARAMETER Configuration
    构建配置，默认 Release。

.PARAMETER SkipBuild
    跳过构建，直接用已有产物。

.EXAMPLE
    pwsh tools/measure-performance.ps1 -Runs 5
    pwsh tools/measure-performance.ps1 -Only connect,grid -Runs 5
#>
param(
    [int]$Runs = 5,
    [string[]]$Only = @("startup", "connect", "tree", "grid", "scroll"),
    [string]$OutDir = "",
    [string]$Configuration = "Release",
    [switch]$SkipBuild
)

# --- PowerShell 7 自举：5.1 下用 pwsh 7 重新拉起本脚本，参数与退出码原样透传。 ---
if ($PSVersionTable.PSVersion.Major -lt 7) {
    $pwshExe = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -eq $pwshExe) {
        Write-Host "[measure-performance] 需要 pwsh 7，未在 PATH 找到。Exit code 6."
        exit 6
    }

    $bootstrapArgs = @()
    foreach ($paramName in $PSBoundParameters.Keys) {
        $paramValue = $PSBoundParameters[$paramName]
        if ($paramValue -is [System.Management.Automation.SwitchParameter]) {
            if ($paramValue.IsPresent) { $bootstrapArgs += "-$paramName" }
        }
        else {
            $bootstrapArgs += "-$paramName"
            $bootstrapArgs += $paramValue
        }
    }

    & $pwshExe.Source -NoProfile -File $PSCommandPath @bootstrapArgs
    exit $LASTEXITCODE
}

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot "DataSurf.slnx"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $stamp = Get-Date -Format "yyyyMMdd-HHmm"
    $OutDir = Join-Path $repoRoot (Join-Path "artifacts" (Join-Path "perf-baseline" $stamp))
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# 环境隔离：测量数据与偏好全部落到 %TEMP%，不读写本机真实 %APPDATA%\DataSurf。
$env:DS_DATASURF_DATA_ROOT = $env:TEMP

$exe = Join-Path $repoRoot "src/DataSurf/bin/$Configuration/net11.0/DataSurf.exe"
$desktopTimeoutMs = 240000
$cliTimeoutMs = 60000

function Get-ProbeConnection([string]$provider) {
    switch ($provider.ToLowerInvariant()) {
        "mysql" {
            return "Server=10.0.0.10;Port=33306;Database=datasurf_probe;User ID=root;Password=88888888;SslMode=None;AllowPublicKeyRetrieval=true;Connection Timeout=15"
        }
        "sqlserver" {
            return "Server=10.0.0.10,31433;Database=datasurf_probe;User ID=sa;Password=DataSurf2026x;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15"
        }
        default {
            return "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
        }
    }
}

$sampleRows = [System.Collections.Generic.List[object]]::new()

function Add-Sample([string]$stage, [string]$variant, [string]$metric, [int]$run, [double]$ms, [string]$capture) {
    $sampleRows.Add([pscustomobject]@{
        Stage   = $stage
        Variant = $variant
        Metric  = $metric
        Run     = $run
        Ms      = [Math]::Round($ms, 1)
        Capture = $capture
    }) | Out-Null
}

function Get-Percentile([double[]]$values, [int]$percentile) {
    if ($values.Count -eq 0) { return 0.0 }
    $ordered = $values | Sort-Object
    $index = [Math]::Ceiling($percentile / 100.0 * $ordered.Count) - 1
    $index = [Math]::Clamp($index, 0, $ordered.Count - 1)
    return $ordered[$index]
}

function Invoke-Desktop([string]$runDir, [hashtable]$extraEnv) {
    New-Item -ItemType Directory -Force -Path $runDir | Out-Null
    $env:DS_DATASURF_DATA_ROOT = $env:TEMP
    $env:DS_UI_SHOT = Join-Path $runDir "final-shell.png"
    foreach ($key in $extraEnv.Keys) {
        Set-Item ("env:" + $key) $extraEnv[$key]
    }

    $stdout = Join-Path $runDir "desktop-stdout.log"
    $stderr = Join-Path $runDir "desktop-stderr.log"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru -WindowStyle Hidden

    if (-not $proc.WaitForExit($desktopTimeoutMs)) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        throw "desktop 进程超时未自退，pid=$($proc.Id)"
    }

    return $stdout
}

function Invoke-CliPerf([string]$provider, [string]$conn, [string]$logPath) {
    $env:DS_DATASURF_DATA_ROOT = $env:TEMP
    $output = & $exe cli perf --provider $provider --conn $conn 2>&1
    $output | Out-File -FilePath $logPath -Encoding UTF8
    $connectMs = 0.0
    foreach ($line in $output) {
        if ($line -match 'connect_ms=([0-9.]+)') {
            $connectMs = [double]$Matches[1]
        }
    }

    return $connectMs
}

# 1. 构建（门禁要求 Release 0 错 0 警）。
if (-not $SkipBuild) {
    Write-Host "[measure-performance] dotnet build $solution ($Configuration)"
    dotnet build $solution -c $Configuration -p:EnableSelfChecks=true --nologo
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[measure-performance] BUILD FAILED exit=$LASTEXITCODE"
        exit 3
    }
}

if (-not (Test-Path $exe)) {
    Write-Host "[measure-performance] EXE NOT FOUND: $exe"
    exit 4
}

# 2. 逐项采集。
for ($run = 1; $run -le $Runs; $run++) {
    $runDir = Join-Path $OutDir ("run-" + $run)
    New-Item -ItemType Directory -Force -Path $runDir | Out-Null

    if ($Only -contains "startup") {
        Write-Host "[measure-performance] run=$run startup"
        $stdout = Invoke-Desktop $runDir @{ DS_PERF_COLDSTART = "1" }
        $coldMs = 0.0
        foreach ($line in Get-Content $stdout) {
            if ($line -match 'cold_start_ms=([0-9.]+)') {
                $coldMs = [double]$Matches[1]
            }
        }

        Add-Sample "startup" "desktop" "cold_start_ms" $run $coldMs "none"
    }

    if ($Only -contains "connect") {
        foreach ($provider in @("postgres", "mysql", "sqlserver")) {
            Write-Host "[measure-performance] run=$run connect $provider"
            $conn = Get-ProbeConnection $provider
            $logPath = Join-Path $runDir ("connect-" + $provider + ".log")
            $connectMs = Invoke-CliPerf $provider $conn $logPath
            Add-Sample "connect" $provider "connect_ms" $run $connectMs "cli-provider-layer"
        }
    }

    if ($Only -contains "tree" -or $Only -contains "grid" -or $Only -contains "scroll") {
        Write-Host "[measure-performance] run=$run tree/grid/scroll"
        $pgConn = Get-ProbeConnection "postgres"
        $stdout = Invoke-Desktop $runDir @{
            DS_UI_PERF   = "1"
            DS_PERF_OUT  = $runDir
            DS_THEME     = "light"
            DS_PROVIDER  = "postgres"
            DS_CONN      = $pgConn
            DS_SMOKE_PG  = $pgConn
        }

        foreach ($line in Get-Content $stdout) {
            if ($line -match 'stage=tree tree_ms=([0-9.]+)') {
                Add-Sample "tree" "postgres" "tree_ms" $run ([double]$Matches[1]) "none"
            }
            elseif ($line -match 'stage=grid variant=(\S+) rows=\d+ expect=\d+ sql_ms=([0-9.]+) ui_ms=([0-9.]+) render_ms=([0-9.]+)') {
                $variant = $Matches[1]
                Add-Sample "grid" $variant "sql_ms" $run ([double]$Matches[2]) "none"
                Add-Sample "grid" $variant "ui_ms" $run ([double]$Matches[3]) "none"
                Add-Sample "grid" $variant "render_ms" $run ([double]$Matches[4]) "none"
            }
            elseif ($line -match 'stage=scroll rows=\d+ frame_avg_ms=([0-9.]+) frame_p50_ms=([0-9.]+) frame_p95_ms=([0-9.]+)') {
                Add-Sample "scroll" "series" "frame_avg_ms" $run ([double]$Matches[1]) "offscreen-rtb"
                Add-Sample "scroll" "series" "frame_p50_ms" $run ([double]$Matches[2]) "offscreen-rtb"
                Add-Sample "scroll" "series" "frame_p95_ms" $run ([double]$Matches[3]) "offscreen-rtb"
            }
        }
    }
}

# 3. 原始样本落盘。
$sampleCsv = Join-Path $OutDir "perf-baseline-samples.csv"
$sampleRows | Export-Csv -Path $sampleCsv -NoTypeInformation -Encoding UTF8

# 4. 汇总中位数 / P95。
$summaryRows = foreach ($group in $sampleRows | Group-Object Stage, Variant, Metric) {
    $values = $group.Group | ForEach-Object { $_.Ms }
    [pscustomobject]@{
        Stage   = ($group.Group[0].Stage)
        Variant = ($group.Group[0].Variant)
        Metric  = ($group.Group[0].Metric)
        N       = $group.Count
        Median  = [Math]::Round((Get-Percentile $values 50), 1)
        P95     = [Math]::Round((Get-Percentile $values 95), 1)
        Capture = ($group.Group[0].Capture)
    }
}

$summaryCsv = Join-Path $OutDir "perf-baseline-summary.csv"
$summaryRows | Export-Csv -Path $summaryCsv -NoTypeInformation -Encoding UTF8

Write-Host "[measure-performance] 样本: $sampleCsv"
Write-Host "[measure-performance] 汇总: $summaryCsv"
$summaryRows | Format-Table -AutoSize
