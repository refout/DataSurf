<#
.SYNOPSIS
    校验一次提交或工作区 diff 是否只改注释：非注释变更行数必须为 0，否则非零退出。

.DESCRIPTION
    用于「只补注释 / 只改文档」类提交的自检：diff 里新增的行若非空、非注释，
    脚本以退出码 1 失败；全部为注释或空白时退出码 0。

    注释判定：行首 `//`、`///`、`/*`、`*`、`*/`，以及块注释内部的行。
    空白行不计入变更。

.PARAMETER Ref
    与指定提交（sha / 分支 / tag）比较工作区差异；不传则看未暂存改动。

.PARAMETER Staged
    看已暂存（staged）改动；与 `-Ref` 互斥。

.PARAMETER Json
    输出机读 JSON（汇总 + 非注释新增行清单）。

.EXAMPLE
    pwsh tools/verify-comment-only-diff.ps1 -Ref 7fc7a35
    pwsh tools/verify-comment-only-diff.ps1 -Staged
    pwsh tools/verify-comment-only-diff.ps1
#>
param(
    [string]$Ref,
    [switch]$Staged,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'

if ($Ref -and $Staged) {
    Write-Error '-Ref 与 -Staged 互斥，只能传一种。'
    exit 2
}

$diffArgs = if ($Ref) {
    @('diff', $Ref, '--unified=0')
}
elseif ($Staged) {
    @('diff', '--staged', '--unified=0')
}
else {
    @('diff', '--unified=0')
}

$diffLines = & git @diffArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "git diff 退出码 $LASTEXITCODE"
    exit 2
}

$nonComment = New-Object System.Collections.Generic.List[object]
$currentFile = $null
$inBlock = $false

foreach ($line in $diffLines) {
    if ($line.StartsWith('diff ')) { continue }
    if ($line.StartsWith('+++ ')) { $currentFile = ($line.Substring(4).Trim() -replace '^(a|b)/', ''); continue }
    if ($line.StartsWith('--- ')) { continue }
    if ($line.StartsWith('@@')) { continue }
    if (-not $line.StartsWith('+')) { continue }

    $content = $line.Substring(1)
    $trimmed = $content.Trim()
    if ([string]::IsNullOrWhiteSpace($content)) { continue }

    $isComment = $inBlock -or $trimmed.StartsWith('//') -or $trimmed.StartsWith('///') -or
        $trimmed.StartsWith('/*') -or $trimmed.StartsWith('*') -or $trimmed.StartsWith('*/')

    # 简化的块注释状态跟踪：同行出现 /* 进入块，出现 */ 退出块。
    if ($content -match '/\*') { $inBlock = $true }
    if ($content -match '\*/') { $inBlock = $false }

    if (-not $isComment) {
        $nonComment.Add([pscustomobject]@{ File = $currentFile; Text = $trimmed })
    }
}

$ok = $nonComment.Count -eq 0

if ($Json) {
    [pscustomobject]@{
        Ok = $ok
        NonCommentAddedLines = $nonComment.Count
        Details = $nonComment
    } | ConvertTo-Json -Depth 6
}
else {
    if ($ok) {
        Write-Output 'OK：diff 只含注释与空白变更。'
    }
    else {
        Write-Output "FAIL：发现 $($nonComment.Count) 行非注释变更："
        foreach ($item in $nonComment) {
            Write-Output ("  {0}: {1}" -f $item.File, $item.Text)
        }
    }
}

if (-not $ok) { exit 1 }
