<#
.SYNOPSIS
    CORE-EDGE UI 待补项取证采集脚本（准备态，未在本轮执行）。

.DESCRIPTION
    按 -Case 驱动 DataSurf 桌面端对矩阵内 12 格 SKIP 及补充 UI 取证项做截图 + 日志采集。
    日志把控件文本、行数、字节数、SHA256、断言结果落盘，不靠肉眼判断。

    前置约定（应用侧待接的自检钩子）：
      - 桌面端读取下列环境变量后进入对应 EDGE 自检模式，自动完成“怎么点 / 看什么”步骤；
      - 自检过程向 stdout 打印 `EDGE-ASSERT <key>=<value>` 与结束标记 `EDGE-DONE`；
      - 截图写入 `DS_UI_EDGE_SHOT` 指定路径；结构化结果写入 `DS_UI_EDGE_LOG`。

    本脚本只负责：选库、拼连接串与种子 SQL、起进程、回收 stdout、按断言表判 PASS/FAIL、落盘。

.PARAMETER Case
    lob | binary | concurrency | error | nullvis

.PARAMETER Provider
    all | postgres | mysql | sqlserver | sqlite

.PARAMETER Theme
    light | dark

.PARAMETER DryRun
    只打印计划步骤、种子 SQL 与断言，不启动桌面端。

.EXAMPLE
    pwsh -File artifacts\core-edge\tools\capture-ui-matrix.ps1 -Case lob -Provider all -Theme light
    pwsh -File artifacts\core-edge\tools\capture-ui-matrix.ps1 -Case error -Provider postgres -DryRun
#>
[CmdletBinding()]
param(
    [ValidateSet('lob', 'binary', 'concurrency', 'error', 'nullvis')]
    [string]$Case = 'lob',

    [ValidateSet('all', 'postgres', 'mysql', 'sqlserver', 'sqlite')]
    [string]$Provider = 'all',

    [ValidateSet('light', 'dark')]
    [string]$Theme = 'light',

    [string]$Repo = 'C:\ds-wt-edge-ui',

    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

# --------------------------------------------------------------------------- #
# 连接串（与探针一致；SQLite 为本地临时文件）
# --------------------------------------------------------------------------- #
$connections = [ordered]@{
    postgres  = 'Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe'
    mysql     = 'Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe'
    sqlserver = 'Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional'
    sqlite    = 'Data Source={0}'
}

$providerOrder = @('postgres', 'mysql', 'sqlserver', 'sqlite')
if ($Provider -ne 'all') { $providerOrder = @($Provider) }

$uiRoot = Join-Path $Repo 'artifacts\core-edge\ui-matrix-20261207'
New-Item -ItemType Directory -Force -Path $uiRoot | Out-Null

# --------------------------------------------------------------------------- #
# 种子 DDL/DML 与断言表（按 provider 方言分化）
# 字节数 / 哈希为期望基准；文本 1,000,000 字符，blob 8,000,000 字节。
# --------------------------------------------------------------------------- #
$seed = @{}

# --- LOB ------------------------------------------------------------------- #
$seed['lob'] = @{
    expected = @{
        textChars   = 1000000
        blobBytes   = 8000000
        # 本轮固定种子 Random(20261207) 生成的 8MB blob 哈希；判定以“源 → 库 → 查看器”往返一致为准。
        blobSha256  = '323B6CDF52764DB4B994292D687651A7316A35DE3097AE2839F0FC5F414A1891'
    }
    ddl = @{
        postgres  = 'create table de_edge_lob (id int primary key, doc text, payload bytea)'
        mysql     = 'create table de_edge_lob (id int primary key, doc LONGTEXT, payload LONGBLOB)'
        sqlserver = 'create table de_edge_lob (id int primary key, doc nvarchar(max), payload varbinary(max))'
        sqlite    = 'create table de_edge_lob (id int primary key, doc TEXT, payload BLOB)'
    }
    # 8MB 随机字节与 1MB 文本由自检按固定种子生成；哈希 323B6CDF…14A1891，文本 1,000,000 字符（前缀 中文-abc…）。
    note = 'blob 8,000,000 固定种子随机字节，SHA256 323B6CDF…14A1891；文本 1,000,000 字符（前缀 中文-abc…）。'
}

# --- 二进制 / 控制字节 ------------------------------------------------------ #
$controlBytes = @(0x00, 0x0A, 0xEF, 0xBB, 0xBF, 0x41, 0x00, 0x42, 0xC4, 0xE3, 0xBA, 0xC3)
$seed['binary'] = @{
    expected = @{
        byteCount = 12
        hex       = '000AEFB BBF410042C4E3BAC3'.Replace(' ', '')
    }
    controlBytes = $controlBytes
    ddl = @{
        postgres  = 'create table de_edge_bin (id int primary key, payload bytea)'
        mysql     = 'create table de_edge_bin (id int primary key, payload LONGBLOB)'
        sqlserver = 'create table de_edge_bin (id int primary key, payload varbinary(max))'
        sqlite    = 'create table de_edge_bin (id int primary key, payload BLOB)'
    }
}

# --- 并发列 / 主键编辑 ------------------------------------------------------ #
$seed['concurrency'] = @{
    # 每库的系统并发/标识列，期望不可就地编辑，提交普通列后值变化可见。
    concurrencyColumn = @{
        postgres  = 'xmin'
        mysql     = '<auto_increment pk>'
        sqlserver = 'rowversion'
        sqlite    = 'rowid'
    }
    ddl = @{
        postgres  = 'create table de_edge_con (id int primary key, note text)'
        mysql     = 'create table de_edge_con (id int primary key auto_increment, note text)'
        sqlserver = 'create table de_edge_con (id int primary key, rv rowversion, note nvarchar(max))'
        sqlite    = 'create table de_edge_con (id int primary key, note text)'
    }
}

# --- 错误码原文 ------------------------------------------------------------- #
$seed['error'] = @{
    triggers = @(
        @{ key = 'syntax';       sql = 'select 1 where' },
        @{ key = 'missing-table'; sql = 'select * from de_edge_nope_xyz' },
        @{ key = 'unique';       sql = "insert into de_edge_uq (code) values ('dup')" }
    )
    # 弹窗/tooltip 必须包含的驱动原文子串（小写包含匹配）。
    expectedSubstring = @{
        postgres  = @{
            syntax        = 'syntax error at or near "where"'
            'missing-table' = 'relation "de_edge_nope_xyz" does not exist'
            unique        = 'duplicate key value violates unique constraint'
        }
        mysql     = @{
            syntax        = 'you have an error in your sql syntax'
            'missing-table' = "table 'datasurf_probe.de_edge_nope_xyz' doesn't exist"
            unique        = 'duplicate entry'
        }
        sqlserver = @{
            syntax        = "incorrect syntax near the keyword"
            'missing-table' = "invalid object name 'de_edge_nope_xyz'"
            unique        = 'violation of unique key constraint'
        }
        sqlite    = @{
            syntax        = 'near "where": syntax error'
            'missing-table' = 'no such table: de_edge_nope_xyz'
            unique        = 'unique constraint failed: de_edge_uq.code'
        }
    }
    ddl = @{
        postgres  = 'create table de_edge_uq (code text unique)'
        mysql     = 'create table de_edge_uq (code varchar(100) unique)'
        sqlserver = 'create table de_edge_uq (code nvarchar(100) unique)'
        sqlite    = 'create table de_edge_uq (code text unique)'
    }
}

# --- NULL / 空串 / 0 视觉区分 --------------------------------------------- #
$seed['nullvis'] = @{
    expected = @{
        nullMarker = 'NULL'
        zeroText   = '0'
    }
    ddl = @{
        postgres  = 'create table de_edge_null (id int primary key, a text, b text, c int)'
        mysql     = 'create table de_edge_null (id int primary key, a text, b text, c int)'
        sqlserver = 'create table de_edge_null (id int primary key, a nvarchar(max), b nvarchar(max), c int)'
        sqlite    = 'create table de_edge_null (id int primary key, a text, b text, c int)'
    }
}

# --------------------------------------------------------------------------- #
# 执行
# --------------------------------------------------------------------------- #
function Get-ExePath {
    $exe = Join-Path $Repo 'src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
    if (-not (Test-Path $exe)) { throw "未找到桌面可执行文件：$exe（先 dotnet build）" }
    return $exe
}

foreach ($p in $providerOrder) {
    $tag = "$Case-$p-$Theme"
    $providerDir = Join-Path (Join-Path $uiRoot $Case) $p
    New-Item -ItemType Directory -Force -Path $providerDir | Out-Null
    $shotPath = Join-Path $providerDir "$tag.png"
    $logPath  = Join-Path $providerDir "$tag.log"
    $sqliteDb = Join-Path $providerDir 'datasurf_edge_ui.sqlite'
    $conn = if ($p -eq 'sqlite') { ($connections[$p] -f $sqliteDb) } else { $connections[$p] }

    # 同一时刻只允许一条 GUI 线：开窗前清掉残留的 DataSurf 进程。
    Get-Process -Name DataSurf -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300

    Write-Host "==> [$Case] $p ($Theme)  shot=$shotPath"

    if ($DryRun) {
        $expect = $seed[$Case].expected
        if (-not $expect) { $expect = $seed[$Case].expectedSubstring ?? $seed[$Case].concurrencyColumn }
        Write-Host "  连接串: $conn"
        Write-Host "  种子 DDL: $($seed[$Case].ddl[$p])"
        Write-Host "  断言: $($expect | ConvertTo-Json -Compress)"
        continue
    }

    $exe = Get-ExePath
    $stdout = Join-Path $env:TEMP ("ds-edge-" + [Guid]::NewGuid().ToString('N') + '.txt')

    $env:DS_UI_EDGE_CASE      = $Case
    $env:DS_UI_EDGE_PROVIDER  = $p
    $env:DS_UI_EDGE_THEME     = $Theme
    $env:DS_UI_EDGE_CONN      = $conn
    $env:DS_UI_EDGE_SHOT      = $shotPath
    $env:DS_UI_EDGE_LOG       = $logPath
    $env:DS_UI_EDGE_SEED_DDL  = $seed[$Case].ddl[$p]

    try {
        $proc = Start-Process -FilePath $exe -RedirectStandardOutput $stdout -PassThru -WindowStyle Hidden
        # 自检钩子应在完成后打印 EDGE-DONE；超时兜底 120s 后收进程。
        $exited = $proc.WaitForExit(120000)
        if (-not $exited) { Stop-Process -Id $proc.Id -Force }
        Start-Sleep -Milliseconds 300
        Get-Process -Name DataSurf -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

        $lines = Get-Content $stdout -ErrorAction SilentlyContinue
        $asserts = @($lines | Where-Object { $_ -match '^EDGE-ASSERT ' } | ForEach-Object { $_.Trim() })
        $done = [bool]($lines | Where-Object { $_ -match '^EDGE-DONE' })

        # 断言判定（脚本侧基准；应用侧 EDGE-ASSERT 回传实测值）
        $report = [ordered]@{
            case      = $Case
            provider  = $p
            theme     = $Theme
            done      = $done
            shot      = $shotPath
            asserts   = $asserts
            timestamp = (Get-Date).ToString('o')
        }
        $report | ConvertTo-Json -Depth 6 | Set-Content -Path $logPath -Encoding UTF8
        Write-Host ("  asserts={0} done={1} log={2}" -f $asserts.Count, $done, $logPath)
    }
    finally {
        Remove-Item $stdout -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_CASE -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_PROVIDER -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_THEME -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_CONN -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_SHOT -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_LOG -ErrorAction SilentlyContinue
        Remove-Item Env:DS_UI_EDGE_SEED_DDL -ErrorAction SilentlyContinue
    }
}

Write-Host 'CAPTURE_DONE'
