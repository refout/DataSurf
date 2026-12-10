<#
.SYNOPSIS
    DataSurf SMOKE2 全链路回归：清产物 → 构建 → 起桌面进程跑 DS_UI_SMOKE2 → 解析断言输出。

.DESCRIPTION
    - 构建前清理 src/probe/tests 下的 bin/obj；
    - Start-Process 重定向 stdout/stderr 到文件（禁止管道读子进程输出）；
    - 桌面进程不自退：超时后显式 Kill；
    - 解析 SMOKE2 行，打印 SMOKE2 total=N pass=M fail=K；fail>0 以非零码退出。
    - 起进程前先做 TCP 连通预检：目标地址端口不可达时明确 SKIP（退出码 5），
      不计入 pass/fail，单独统计；不伪造通过结果。
    - -AllProviders 按 postgres / mysql / sqlserver / sqlite / redis 各跑一遍，每库独立子目录。
      35 步序列是表/网格/事务用例，无 Redis 步骤；Redis 由 probe/RedisProbe 单独取证。
    - RedisProbe 走中央包管理（CPM）兼容形态：包引用不写 Version，版本由 Directory.Packages.props 提供；
      普通 dotnet restore / run / publish 即可，调用不带任何 ManagePackageVersionsCentrally 开关。

.PARAMETER Provider
    探针数据源：postgres（默认）、mysql、sqlserver、sqlite、redis。

.PARAMETER ConnectionString
    探针连接串；缺省走内置探针（SQLite 用临时文件库；Redis 走 -RedisAddr/-RedisPort/-RedisPassword 口径）。

.PARAMETER Configuration
    构建配置，默认 Debug。

.PARAMETER OutDir
    截图与 smoke2-result.txt 产物目录；缺省 artifacts/ui-smoke2/<yyyyMMdd-HHmm>。

.PARAMETER TimeoutSeconds
    覆盖默认超时（秒）。

.PARAMETER RedisAddr
    Redis 主机；缺省取环境变量 REDIS_ADDR（可带 host:port），再缺省 10.0.0.10。

.PARAMETER RedisPort
    Redis 端口；缺省取环境变量 REDIS_PORT，再缺省 63791。

.PARAMETER RedisPassword
    Redis 口令；缺省取环境变量 REDIS_PASSWORD，再缺省空（无口令）。

.PARAMETER AllProviders
    全部内置 SQL/文件 provider 各跑一遍；忽略 -Provider/-ConnectionString，使用内置默认探针口径。

.NOTES
    退出码 6：本机未安装 PowerShell 7（pwsh），脚本无法自举启动。
#>
[CmdletBinding()]
param(
    [string]$Provider = "postgres",
    [string]$ConnectionString = "",
    [string]$Configuration = "Debug",
    [string]$OutDir = "",
    [int]$TimeoutSeconds = 0,
    [string]$RedisAddr = "",
    [int]$RedisPort = 0,
    [string]$RedisPassword = "",
    [switch]$AllProviders
)

# --- PowerShell 7 自举 -------------------------------------------------------
# Windows PowerShell 5.1 读取无 BOM 脚本时按 ANSI 解码，中文串会损坏；
# 且 5.1 解析器不接受命令位置 "..." + $var 这类拼接。检测到 5.1 及以下时，
# 用 pwsh 7 重新拉起本脚本，绑定参数与子进程退出码原样透传；本机缺 pwsh 时退出码 6。
if ($PSVersionTable.PSVersion.Major -lt 7) {
    $pwshExe = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -eq $pwshExe) {
        Write-Host "[bootstrap] PowerShell 7 (pwsh) was not found on PATH; this script requires pwsh 7. Exit code 6."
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
    $OutDir = Join-Path $repoRoot (Join-Path "artifacts" (Join-Path "ui-smoke2" $stamp))
}

# 1. 清 bin/obj（门禁要求 build 前清理）。
$cleanRoots = @(
    (Join-Path $repoRoot "src"),
    (Join-Path $repoRoot "probe"),
    (Join-Path $repoRoot "tests")
)
foreach ($root in $cleanRoots) {
    if (Test-Path $root) {
        Get-ChildItem $root -Recurse -Directory -Include bin,obj -ErrorAction SilentlyContinue |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# 2. 构建。
Write-Host "[ui-smoke2] dotnet build $solution ($Configuration)"
dotnet build $solution -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ui-smoke2] BUILD FAILED exit=$LASTEXITCODE"
    exit 3
}

$exe = Join-Path $repoRoot "src/DataSurf/bin/$Configuration/net11.0/DataSurf.exe"
if (-not (Test-Path $exe)) {
    Write-Host "[ui-smoke2] EXE NOT FOUND: $exe"
    exit 4
}

function Get-DefaultConnection([string]$provider) {
    switch ($provider) {
        "mysql" {
            return "Server=10.0.0.10;Port=33306;Database=datasurf_probe;User ID=root;Password=88888888;SslMode=None;AllowPublicKeyRetrieval=true;Connection Timeout=15"
        }
        "sqlserver" {
            return "Server=10.0.0.10,31433;Database=datasurf_probe;User ID=sa;Password=DataSurf2026x;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=15"
        }
        "sqlite" {
            $tmp = Join-Path $env:TEMP ("ds-smoke2-" + [Guid]::NewGuid().ToString("N").Substring(0, 8) + ".db")
            return "Data Source=$tmp"
        }
        "redis" {
            return (Get-RedisCaliber).Connection
        }
        default {
            return "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"
        }
    }
}

# 解析 Redis 连接口径：参数 > 环境变量 > 脚本内默认值（10.0.0.10:63791，无口令）。
# 连接串格式取自 ConnectDialog 真实构造逻辑：host:port[,password=<pwd>]，
# 对应 StackExchange.Redis ConfigurationOptions.Parse 接受的写法，不臆造格式。
function Get-RedisCaliber {
    $addrSource = $RedisAddr
    if ([string]::IsNullOrWhiteSpace($addrSource)) {
        $addrSource = $env:REDIS_ADDR
    }

    $hostName = "10.0.0.10"
    $combinedPort = 0
    if (-not [string]::IsNullOrWhiteSpace($addrSource)) {
        $colon = $addrSource.LastIndexOf(':')
        if ($colon -ge 0) {
            $hostName = $addrSource.Substring(0, $colon).Trim()
            $portText = $addrSource.Substring($colon + 1).Trim()
            if (-not [int]::TryParse($portText, [ref]$combinedPort) -or $combinedPort -le 0) {
                $combinedPort = 0
            }
        }
        else {
            $hostName = $addrSource.Trim()
        }
    }

    $port = $combinedPort
    if ($RedisPort -gt 0) {
        $port = $RedisPort
    }
    elseif ($port -le 0) {
        $envPort = $env:REDIS_PORT
        $envParsed = 0
        if (-not [string]::IsNullOrWhiteSpace($envPort) -and [int]::TryParse($envPort, [ref]$envParsed) -and $envParsed -gt 0) {
            $port = $envParsed
        }
        else {
            $port = 63791
        }
    }

    $password = $RedisPassword
    if ([string]::IsNullOrWhiteSpace($password)) {
        $password = $env:REDIS_PASSWORD
    }
    if ($null -eq $password) {
        $password = ""
    }

    $connection = $hostName + ":" + $port
    if (-not [string]::IsNullOrWhiteSpace($password)) {
        $connection += ",password=" + $password.Trim()
    }

    return [pscustomobject]@{
        Host = $hostName
        Port = $port
        Password = $password
        Connection = $connection
    }
}

# 从既有 provider 连接串里解析 TCP 目标（host, port）；SQLite 是本地文件，无 TCP 目标返回 $null。
function Get-TcpEndpoint([string]$provider, [string]$connection) {
    switch ($provider.ToLowerInvariant()) {
        "redis" {
            $head = $connection
            $comma = $connection.IndexOf(',')
            if ($comma -ge 0) {
                $head = $connection.Substring(0, $comma)
            }
            $hostName = ""
            $port = 0
            $colon = $head.LastIndexOf(':')
            if ($colon -ge 0) {
                $hostName = $head.Substring(0, $colon).Trim()
                [int]::TryParse($head.Substring($colon + 1).Trim(), [ref]$port) | Out-Null
            }
            else {
                $hostName = $head.Trim()
            }

            if ([string]::IsNullOrWhiteSpace($hostName) -or $port -le 0) {
                $caliber = Get-RedisCaliber
                $hostName = $caliber.Host
                $port = $caliber.Port
            }
            return [pscustomobject]@{ Host = $hostName; Port = $port }
        }
        "postgres" {
            $hostName = ""
            $port = 5432
            foreach ($part in $connection.Split(';', [System.StringSplitOptions]::RemoveEmptyEntries)) {
                $kv = $part.Split('=', 2)
                if ($kv.Length -ne 2) { continue }
                if ($kv[0].Trim().Equals("Host", [System.StringComparison]::OrdinalIgnoreCase)) {
                    $hostName = $kv[1].Trim()
                }
                elseif ($kv[0].Trim().Equals("Port", [System.StringComparison]::OrdinalIgnoreCase)) {
                    [int]::TryParse($kv[1].Trim(), [ref]$port) | Out-Null
                }
            }
            return [pscustomobject]@{ Host = $hostName; Port = $port }
        }
        "mysql" {
            $hostName = ""
            $port = 3306
            foreach ($part in $connection.Split(';', [System.StringSplitOptions]::RemoveEmptyEntries)) {
                $kv = $part.Split('=', 2)
                if ($kv.Length -ne 2) { continue }
                if ($kv[0].Trim().Equals("Server", [System.StringComparison]::OrdinalIgnoreCase)) {
                    $hostName = $kv[1].Trim()
                }
                elseif ($kv[0].Trim().Equals("Port", [System.StringComparison]::OrdinalIgnoreCase)) {
                    [int]::TryParse($kv[1].Trim(), [ref]$port) | Out-Null
                }
            }
            return [pscustomobject]@{ Host = $hostName; Port = $port }
        }
        "sqlserver" {
            $serverPart = ""
            foreach ($part in $connection.Split(';', [System.StringSplitOptions]::RemoveEmptyEntries)) {
                $kv = $part.Split('=', 2)
                if ($kv.Length -eq 2 -and $kv[0].Trim().Equals("Server", [System.StringComparison]::OrdinalIgnoreCase)) {
                    $serverPart = $kv[1].Trim()
                }
            }
            $hostName = ""
            $port = 1433
            $comma = $serverPart.IndexOf(',')
            if ($comma -ge 0) {
                $hostName = $serverPart.Substring(0, $comma).Trim()
                [int]::TryParse($serverPart.Substring($comma + 1).Trim(), [ref]$port) | Out-Null
            }
            else {
                $hostName = $serverPart.Trim()
            }
            return [pscustomobject]@{ Host = $hostName; Port = $port }
        }
        default {
            return $null
        }
    }
}

# TCP 连通预检：3s 超时，连不上返回 $false；由调用方判 SKIP，不在这里伪造通过。
function Test-TcpReachable([string]$hostName, [int]$port) {
    if ([string]::IsNullOrWhiteSpace($hostName) -or $port -le 0) {
        return $false
    }

    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $async = $client.BeginConnect($hostName, $port, $null, $null)
        if (-not $async.AsyncWaitHandle.WaitOne(3000, $false)) {
            return $false
        }
        $client.EndConnect($async)
        return $true
    }
    catch {
        return $false
    }
    finally {
        $client.Close()
    }
}

# Redis 专用探针：dotnet run probe/RedisProbe（Release，CPM 兼容，无额外还原开关），
# 环境口径 REDIS_ADDR/REDIS_PASSWORD 由脚本按解析结果注入；RESULT=connected 且无 PROBE FAIL 才算通过。
function Invoke-RedisProbeRun([string]$runConnection, [string]$runOutDir, [int]$runTimeout) {
    $caliber = Get-RedisCaliber
    $targetConn = $runConnection
    if ([string]::IsNullOrWhiteSpace($targetConn)) {
        $targetConn = $caliber.Connection
    }

    $stdoutLog = Join-Path $runOutDir "redis-probe-stdout.log"
    $stderrLog = Join-Path $runOutDir "redis-probe-stderr.log"
    foreach ($log in @($stdoutLog, $stderrLog)) {
        if (Test-Path $log) {
            Remove-Item $log -Force
        }
    }

    $env:REDIS_ADDR = $caliber.Host + ":" + $caliber.Port
    if ([string]::IsNullOrWhiteSpace($caliber.Password)) {
        Remove-Item Env:REDIS_PASSWORD -ErrorAction SilentlyContinue
    }
    else {
        $env:REDIS_PASSWORD = $caliber.Password
    }
    $env:REDIS_EXPECT = "1"
    $env:REDIS_ADMIN = "1"

    $probeProject = Join-Path $repoRoot "probe\RedisProbe\RedisProbe.csproj"
    Write-Host ("[ui-smoke2:redis] Redis 口径：host=" + $caliber.Host + " port=" + $caliber.Port + " password=" + $caliber.Password)
    Write-Host ("[ui-smoke2:redis] dotnet run --project " + $probeProject + " -c Release")

    $argList = @(
        "run",
        "--project", $probeProject,
        "-c", "Release",
        "--nologo"
    )
    $proc = Start-Process -FilePath "dotnet" -ArgumentList $argList -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru -NoNewWindow

    $timedOut = $false
    if (-not $proc.WaitForExit($runTimeout * 1000)) {
        $timedOut = $true
        Write-Host "[ui-smoke2:redis] TIMEOUT, killing process pid=$($proc.Id)"
        try {
            Stop-Process -Id $proc.Id -Force -ErrorAction Stop
        }
        catch {
            Write-Host "[ui-smoke2:redis] kill failed: $($_.Exception.Message)"
        }
    }

    if (-not $proc.HasExited) {
        $proc.WaitForExit(3000) | Out-Null
    }

    $probeLines = @()
    if (Test-Path $stdoutLog) {
        $probeLines = Select-String -Path $stdoutLog -Pattern '^' | ForEach-Object { $_.Line }
    }

    Write-Host ""
    Write-Host "[ui-smoke2:redis] probe output:"
    foreach ($line in $probeLines) {
        Write-Host "  $line"
    }

    $resultLine = $probeLines | Where-Object { $_ -match '^RESULT=' } | Select-Object -Last 1
    $probeFail = @($probeLines | Where-Object { $_ -match 'PROBE .* FAIL' }).Count

    if ($null -eq $resultLine) {
        Write-Host "[ui-smoke2:redis] RESULT line missing (probe did not complete)"
        return 2
    }
    if ($resultLine -notmatch 'RESULT=connected') {
        return 1
    }
    if ($probeFail -gt 0) {
        return 1
    }
    if ($timedOut) {
        Write-Host "[ui-smoke2:redis] completed after timeout kill"
    }
    return 0
}

function Invoke-Smoke2Run([string]$runProvider, [string]$runConnection, [string]$runOutDir, [int]$runTimeout) {
    New-Item -ItemType Directory -Force -Path $runOutDir | Out-Null

    # 连通预检：TCP 探一次目标地址端口；不可达明确 SKIP（退出码 5），不启动桌面进程、不计通过。
    $endpoint = Get-TcpEndpoint $runProvider $runConnection
    if ($null -ne $endpoint -and -not (Test-TcpReachable $endpoint.Host $endpoint.Port)) {
        $skipLine = "[ui-smoke2:" + $runProvider + "] SKIP: 阻塞：目标地址 " + $endpoint.Host + ":" + $endpoint.Port + " 不可达"
        Write-Host ""
        Write-Host $skipLine
        Write-Host "[ui-smoke2:$runProvider] 连接口径：provider=$runProvider conn=$runConnection"
        if ($runProvider.Equals("redis", [System.StringComparison]::OrdinalIgnoreCase)) {
            $caliber = Get-RedisCaliber
            Write-Host "[ui-smoke2:$runProvider] Redis 口径：host=$($caliber.Host) port=$($caliber.Port) password=$($caliber.Password)"
        }

        $skipRecord = Join-Path $runOutDir "smoke2-skip.txt"
        Set-Content -Path $skipRecord -Encoding UTF8 -Value @(
            $skipLine,
            "provider=" + $runProvider,
            "conn=" + $runConnection,
            "endpoint=" + $endpoint.Host + ":" + $endpoint.Port
        )
        return 5
    }

    # Redis 不走桌面 35 步序列，改由 probe/RedisProbe 取证（连接/PING/SET-GET/SCAN/订阅发布）。
    if ($runProvider.Equals("redis", [System.StringComparison]::OrdinalIgnoreCase)) {
        return Invoke-RedisProbeRun $runConnection $runOutDir $runTimeout
    }

    $stdoutLog = Join-Path $runOutDir "desktop-stdout.log"
    $stderrLog = Join-Path $runOutDir "desktop-stderr.log"
    foreach ($log in @($stdoutLog, $stderrLog)) {
        if (Test-Path $log) {
            Remove-Item $log -Force
        }
    }

    # 环境隔离：冒烟只认 DS_PROVIDER/DS_CONN 这条临时连接。本机残留的已保存数据源若进结构树，
    # 展开旧连接会把当前活动会话顶替成别的 provider，后续限定名查询在错会话上报 3F000。
    # 运行前备份并清空保存连接，进程退出后原样恢复，不改动本机真实数据源。
    $storeDir = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData)) "DataSurf"
    $connPath = Join-Path $storeDir "connections.json"
    $connBak = Join-Path $runOutDir "connections.bak.json"
    $hadBackup = Test-Path $connPath
    if ($hadBackup) {
        Copy-Item $connPath $connBak -Force
    }

    Set-Content -Path $connPath -Value '{"connections":[]}' -Encoding UTF8

    $env:DS_UI_SHOT = Join-Path $runOutDir "final-shell.png"
    $env:DS_UI_SMOKE2 = "1"
    $env:DS_UI_SMOKE2_OUT = $runOutDir
    $env:DS_PROVIDER = $runProvider
    $env:DS_CONN = $runConnection

    Write-Host "[ui-smoke2] start $exe provider=$runProvider timeout=${runTimeout}s out=$runOutDir"
    $proc = Start-Process -FilePath $exe -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog `
        -PassThru -WindowStyle Hidden

    $timedOut = $false
    if (-not $proc.WaitForExit($runTimeout * 1000)) {
        $timedOut = $true
        Write-Host "[ui-smoke2] TIMEOUT, killing process tree pid=$($proc.Id)"
        try {
            Stop-Process -Id $proc.Id -Force -ErrorAction Stop
        }
        catch {
            Write-Host "[ui-smoke2] kill failed: $($_.Exception.Message)"
        }
    }

    if (-not $proc.HasExited) {
        $proc.WaitForExit(3000) | Out-Null
    }

    # 还原本机真实保存的数据源。
    if ($hadBackup) {
        Copy-Item $connBak $connPath -Force
    }
    else {
        Remove-Item $connPath -Force -ErrorAction SilentlyContinue
    }

    $stepLines = @()
    $totalLine = $null
    if (Test-Path $stdoutLog) {
        $stepLines = Select-String -Path $stdoutLog -Pattern '^SMOKE2 step=' | ForEach-Object { $_.Line }
        $totalMatch = Select-String -Path $stdoutLog -Pattern '^SMOKE2 total=' | Select-Object -Last 1
        if ($totalMatch) {
            $totalLine = $totalMatch.Line
        }
    }

    Write-Host ""
    Write-Host "[ui-smoke2:$runProvider] steps:"
    foreach ($line in $stepLines) {
        Write-Host "  $line"
    }
    if ($totalLine) {
        Write-Host "[ui-smoke2:$runProvider] $totalLine"
    }
    else {
        Write-Host "[ui-smoke2:$runProvider] SMOKE2 total line missing (runner did not complete)"
    }

    if (-not $totalLine) {
        return 2
    }

    $fail = 0
    if ($totalLine -match 'fail=(\d+)') {
        $fail = [int]$Matches[1]
    }
    if ($fail -gt 0) {
        return 1
    }

    if ($timedOut) {
        Write-Host "[ui-smoke2:$runProvider] completed after timeout kill"
    }
    return 0
}

if ($AllProviders) {
    $providers = @("postgres", "mysql", "sqlserver", "sqlite", "redis")
    $pass = 0
    $fail = 0
    $skip = 0
    foreach ($p in $providers) {
        $pConn = Get-DefaultConnection $p
        $pOut = Join-Path $OutDir $p
        $pTimeout = if ($p -eq "postgres") { 90 } else { 150 }
        if ($TimeoutSeconds -gt 0) {
            $pTimeout = $TimeoutSeconds
        }

        $code = Invoke-Smoke2Run $p $pConn $pOut $pTimeout
        switch ($code) {
            0 { $pass++ }
            5 { $skip++ }
            default { $fail++ }
        }
    }

    # SKIP 不计入 pass/fail，单独统计；有真失败才判红，纯阻塞只回退 SKIP 码 5。
    $ran = $pass + $fail
    Write-Host ""
    Write-Host "[ui-smoke2] providers summary: run=$ran pass=$pass fail=$fail skip=$skip"
    if ($fail -gt 0) {
        exit 1
    }
    if ($skip -gt 0) {
        exit 5
    }
    exit 0
}

$resolvedConn = $ConnectionString
if ([string]::IsNullOrWhiteSpace($resolvedConn)) {
    $resolvedConn = Get-DefaultConnection $Provider
}

$runTimeout = $TimeoutSeconds
if ($runTimeout -le 0) {
    $runTimeout = if ($Provider -eq "postgres") { 90 } else { 150 }
}

$code = Invoke-Smoke2Run $Provider $resolvedConn $OutDir $runTimeout
exit $code
