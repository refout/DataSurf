namespace DataSurf.Architecture.Tests;

/// <summary>
/// ARC-0 依赖方向守卫（对应 docs/architecture-review.md §3.5）：
/// Abstractions 不依赖 Avalonia/Providers；Providers 不依赖 Desktop；Core 不依赖 Providers；
/// 除组合根外下层项目不得引用 Desktop。
/// </summary>
public class DependencyDirectionTests
{
    private static readonly IReadOnlyList<ProjectInfo> Projects = RepositoryModel.Projects;

    [Fact]
    public void Abstractions_不得依赖_Avalonia_框架_与_Providers_驱动()
    {
        var abs = RequireProject("DataSurf.Abstractions");
        var violations = new List<string>();

        foreach (var package in abs.PackageRefs)
        {
            if (package.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add($"包引用 {package}：Abstractions 不得依赖 UI 框架");
            }
        }

        foreach (var project in abs.ProjectRefs)
        {
            if (RepositoryModel.IsProvider(project))
            {
                violations.Add($"项目引用 {project}：Abstractions 不得依赖驱动提供程序");
            }
        }

        foreach (var (ns, file) in RepositoryModel.ReadUsings(abs))
        {
            if (ns.StartsWith("Avalonia.", StringComparison.Ordinal) ||
                ns.StartsWith("DataSurf.Providers.", StringComparison.Ordinal))
            {
                violations.Add($"文件 {file} using {ns}");
            }
        }

        AssertGuard(
            "Abstractions 层只允许放契约、方言元数据与结果类型，不得引用 UI 框架或驱动提供程序。",
            violations);
    }

    [Fact]
    public void Providers_驱动层_不得引用_Desktop()
    {
        var violations = new List<string>();

        foreach (var project in Projects.Where(p => RepositoryModel.IsProvider(p.Name)))
        {
            foreach (var referenced in project.ProjectRefs)
            {
                if (string.Equals(referenced, "DataSurf.Desktop", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{project.Name} 项目引用 DataSurf.Desktop");
                }
            }

            foreach (var (ns, file) in RepositoryModel.ReadUsings(project))
            {
                if (ns.StartsWith("DataSurf.Desktop.", StringComparison.Ordinal))
                {
                    violations.Add($"{project.Name} 文件 {file} using {ns}");
                }
            }
        }

        AssertGuard("驱动提供程序层不得反向依赖桌面 UI 层。", violations);
    }

    [Fact]
    public void Core_核心层_不得引用_Providers_驱动()
    {
        var core = RequireProject("DataSurf.Core");
        var violations = new List<string>();

        foreach (var referenced in core.ProjectRefs)
        {
            if (RepositoryModel.IsProvider(referenced))
            {
                violations.Add($"项目引用 {referenced}：Core 不得出现单库驱动依赖");
            }
        }

        foreach (var (ns, file) in RepositoryModel.ReadUsings(core))
        {
            if (ns.StartsWith("DataSurf.Providers.", StringComparison.Ordinal))
            {
                violations.Add($"文件 {file} using {ns}");
            }
        }

        AssertGuard("Core 层方言差异必须走能力描述对象/策略接口，不得直接引用驱动提供程序。", violations);
    }

    [Fact]
    public void 除组合根外_下层项目_不得引用_Desktop()
    {
        // DataSurf 可执行项目是组合根，允许引用 Desktop；Desktop 自身除外。
        // DataSurf.Desktop.SelfChecks 是自检专用外壳，依赖方向为 宿主 → SelfChecks → Desktop，
        // 允许它引用 Desktop；其余下层库仍不得反向依赖桌面 UI 层。
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DataSurf",
            "DataSurf.Desktop",
            "DataSurf.Desktop.SelfChecks",
        };
        var violations = new List<string>();

        foreach (var project in Projects.Where(p => !allowed.Contains(p.Name)))
        {
            foreach (var referenced in project.ProjectRefs)
            {
                if (string.Equals(referenced, "DataSurf.Desktop", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{project.Name} 项目引用 DataSurf.Desktop");
                }
            }

            foreach (var (ns, file) in RepositoryModel.ReadUsings(project))
            {
                if (ns.StartsWith("DataSurf.Desktop.", StringComparison.Ordinal))
                {
                    violations.Add($"{project.Name} 文件 {file} using {ns}");
                }
            }
        }

        AssertGuard("桌面 UI 层只能被组合根引用，下层库不得反向依赖。", violations);
    }

    private static ProjectInfo RequireProject(string name) =>
        Projects.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"未找到项目 {name}，请确认 csproj 已纳入 src/。");

    private static void AssertGuard(string reason, IReadOnlyList<string> violations)
    {
        if (violations.Count > 0)
        {
            Assert.Fail($"{reason}\n违规清单：\n - {string.Join("\n - ", violations)}");
        }
    }
}
