using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DataSurf.Architecture.Tests;

/// <summary>单个 src 项目的静态扫描结果：项目/包引用、源码文件与 using 清单。</summary>
internal sealed record ProjectInfo(
    string Name,
    string RelativeDir,
    IReadOnlyList<string> ProjectRefs,
    IReadOnlyList<string> PackageRefs,
    IReadOnlyList<string> SourceFiles,
    IReadOnlyList<(string Namespace, string File)> Usings);

/// <summary>
/// 仓库静态模型：从测试程序集位置向上定位仓库根，扫描 <c>src/**/*.csproj</c> 与源码文件。
/// 不加载程序集、不引用被测工程，避免引入重量依赖（等效于 NetArchTest 的源码/工程级断言）。
/// 工程根扫描一次后缓存 using 清单，多个守卫用例直接复用，避免重复读盘、重复构造正则。
/// </summary>
internal static class RepositoryModel
{
    private static readonly Regex UsingRegex = new(
        @"^\s*using\s+(?:static\s+)?(?:[A-Za-z_][A-Za-z0-9_.]*\s*=\s*)?([A-Za-z_][A-Za-z0-9_.]*)",
        RegexOptions.Compiled);

    static RepositoryModel()
    {
        RepoRoot = FindRepoRoot();
        SrcDir = Path.Combine(RepoRoot, "src");
        TestsDir = Path.Combine(RepoRoot, "tests");
        Projects = LoadProjects();
    }

    public static string RepoRoot { get; }

    public static string SrcDir { get; }

    public static string TestsDir { get; }

    public static IReadOnlyList<ProjectInfo> Projects { get; }

    /// <summary>判断项目名是否属于驱动提供程序层（<c>DataSurf.Providers.*</c>）。</summary>
    public static bool IsProvider(string projectName) =>
        projectName.StartsWith("DataSurf.Providers.", StringComparison.OrdinalIgnoreCase);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                Directory.Exists(Path.Combine(dir.FullName, "tests")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("未找到仓库根目录（需同时包含 src/ 与 tests/）。");
    }

    private static IReadOnlyList<ProjectInfo> LoadProjects()
    {
        var result = new List<ProjectInfo>();
        var csprojs = Directory.GetFiles(SrcDir, "*.csproj", SearchOption.AllDirectories);
        foreach (string csproj in csprojs)
        {
            var doc = XDocument.Load(csproj);
            var projectRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "ProjectReference")
                .Select(e => Path.GetFileNameWithoutExtension((string)e.Attribute("Include")!))
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var packageRefs = doc.Descendants()
                .Where(e => e.Name.LocalName == "PackageReference")
                .Select(e => (string)e.Attribute("Include")!)
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var dir = Path.GetDirectoryName(csproj)!;
            // bin/obj 里是编译器生成的 .cs（AssemblyInfo、resx 代码生成等），不是源码；
            // 扫进来会让每个用例把生成物也读一遍，Desktop 项目单次耗时从秒级涨到分钟级。
            var sourceFiles = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file, dir))
                .ToArray();
            var usings = ReadUsings(sourceFiles);
            result.Add(new ProjectInfo(
                Path.GetFileNameWithoutExtension(csproj),
                Path.GetRelativePath(SrcDir, dir).Replace('\\', '/'),
                projectRefs,
                packageRefs,
                sourceFiles,
                usings));
        }

        return result;
    }

    /// <summary>返回项目源码里出现的全部 using 命名空间（含 static/alias 形式）。</summary>
    public static IReadOnlyList<(string Namespace, string File)> ReadUsings(ProjectInfo project) => project.Usings;

    /// <summary>提取指定源码文件里出现的全部 using 命名空间（含 static/alias 形式）。</summary>
    private static IReadOnlyList<(string Namespace, string File)> ReadUsings(IReadOnlyList<string> sourceFiles)
    {
        var usings = new List<(string Namespace, string File)>();
        foreach (string file in sourceFiles)
        {
            foreach (string line in File.ReadAllLines(file))
            {
                Match match = UsingRegex.Match(line);
                if (match.Success)
                {
                    usings.Add((match.Groups[1].Value, Path.GetRelativePath(RepoRoot, file).Replace('\\', '/')));
                }
            }
        }

        return usings;
    }

    private static bool IsBuildOutput(string file, string projectDir)
    {
        var relative = Path.GetRelativePath(projectDir, file).Replace('\\', '/');
        return relative.StartsWith("bin/", StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith("obj/", StringComparison.OrdinalIgnoreCase)
            || relative.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || relative.Contains("/obj/", StringComparison.OrdinalIgnoreCase);
    }
}
