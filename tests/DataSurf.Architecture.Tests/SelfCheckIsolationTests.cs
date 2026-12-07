namespace DataSurf.Architecture.Tests;

/// <summary>
/// 自检程序集隔离守卫（对应 docs/code-layout.md §2.1）：依赖方向固定为
/// <c>DataSurf（宿主）→ DataSurf.Desktop.SelfChecks → DataSurf.Desktop</c>，
/// 生产层（Desktop / Core / Abstractions / Providers）不得反向引用自检程序集，
/// Desktop 目录树里也不得夹带名为 <c>SelfChecks</c> 的目录。
/// </summary>
public class SelfCheckIsolationTests
{
    private const string SelfChecksProject = "DataSurf.Desktop.SelfChecks";
    private const string SelfChecksNamespacePrefix = "DataSurf.Desktop.SelfChecks";

    [Fact]
    public void Desktop_生产层_不得引用_自检程序集()
    {
        var desktop = RequireProject("DataSurf.Desktop");
        var violations = new List<string>();

        foreach (var referenced in desktop.ProjectRefs)
        {
            if (string.Equals(referenced, SelfChecksProject, StringComparison.OrdinalIgnoreCase))
            {
                violations.Add($"Desktop 项目引用 {SelfChecksProject}：生产层不得依赖自检程序集。");
            }
        }

        foreach (var (ns, file) in RepositoryModel.ReadUsings(desktop))
        {
            if (ns.StartsWith(SelfChecksNamespacePrefix, StringComparison.Ordinal))
            {
                violations.Add($"Desktop 文件 {file} using {ns}：生产层不得引用自检程序集命名空间。");
            }
        }

        AssertGuard("Desktop 生产代码不得引用 DataSurf.Desktop.SelfChecks。", violations);
    }

    [Fact]
    public void Core_Abstractions_Providers_不得引用_自检程序集()
    {
        var scoped = RepositoryModel.Projects.Where(p =>
            p.Name is "DataSurf.Core" or "DataSurf.Abstractions" ||
            RepositoryModel.IsProvider(p.Name));
        var violations = new List<string>();

        foreach (var project in scoped)
        {
            foreach (var referenced in project.ProjectRefs)
            {
                if (string.Equals(referenced, SelfChecksProject, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{project.Name} 项目引用 {SelfChecksProject}：该层不得依赖自检程序集。");
                }
            }

            foreach (var (ns, file) in RepositoryModel.ReadUsings(project))
            {
                if (ns.StartsWith(SelfChecksNamespacePrefix, StringComparison.Ordinal))
                {
                    violations.Add($"{project.Name} 文件 {file} using {ns}：该层不得引用自检程序集命名空间。");
                }
            }
        }

        AssertGuard("Core / Abstractions / Providers 不得引用 DataSurf.Desktop.SelfChecks。", violations);
    }

    [Fact]
    public void Desktop_目录树_不得存在_SelfChecks_目录()
    {
        var desktopDir = Path.Combine(RepositoryModel.SrcDir, "DataSurf.Desktop");
        var violations = new List<string>();

        if (Directory.Exists(desktopDir))
        {
            foreach (var directory in Directory.EnumerateDirectories(desktopDir, "SelfChecks", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(RepositoryModel.RepoRoot, directory).Replace('\\', '/');
                if (!AllowedLegacySelfCheckDirs.Contains(relative))
                {
                    violations.Add(relative);
                }
            }
        }

        AssertGuard("src/DataSurf.Desktop 目录树里不得新增名为 SelfChecks 的目录；自检代码应落在独立程序集。", violations);
    }

    // #56 自检程序集外置时遗留的三处按区域自检目录，尚未迁入 DataSurf.Desktop.SelfChecks；
    // 属存量豁免，迁移完成后应从本清单移除。新代码不得在 Desktop 下新建 SelfChecks 目录。
    private static readonly HashSet<string> AllowedLegacySelfCheckDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "src/DataSurf.Desktop/Connections/SelfChecks",
        "src/DataSurf.Desktop/Grid/SelfChecks",
        "src/DataSurf.Desktop/Workspace/SelfChecks",
    };

    /// <summary>
    /// Release 发布产物不含自检程序集。默认跳过：全量本地测试不触发 publish；
    /// 置环境变量 <c>DS_RUN_PUBLISH_CHECK=1</c> 时执行 <c>tools/check-release-no-selfchecks.ps1</c>，
    /// CI 在 test 步骤之后以该开关跑一次。
    /// </summary>
    [Fact]
    public void Release_发布产物_不含自检程序集()
    {
        if (Environment.GetEnvironmentVariable("DS_RUN_PUBLISH_CHECK") != "1")
        {
            return;
        }

        var script = Path.Combine(RepositoryModel.RepoRoot, "tools", "check-release-no-selfchecks.ps1");
        var output = RunPowerShell(script);
        if (output.ExitCode != 0)
        {
            Assert.Fail($"Release 发布自检检查未通过（exit={output.ExitCode}）。\n{output.StdOut}");
        }
    }

    private static ProjectInfo RequireProject(string name) =>
        RepositoryModel.Projects.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"未找到项目 {name}，请确认 csproj 已纳入 src/。");

    private static void AssertGuard(string reason, IReadOnlyList<string> violations)
    {
        if (violations.Count > 0)
        {
            Assert.Fail($"{reason}\n违规清单：\n - {string.Join("\n - ", violations)}");
        }
    }

    private static (int ExitCode, string StdOut) RunPowerShell(string scriptPath)
    {
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "pwsh",
            ArgumentList = { "-NoProfile", "-NoLogo", "-File", scriptPath },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = System.Diagnostics.Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, stdout);
    }
}
