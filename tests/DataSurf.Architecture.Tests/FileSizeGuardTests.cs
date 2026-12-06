namespace DataSurf.Architecture.Tests;

/// <summary>单文件规模守卫：单个 .cs 不得超过 1000 行（对应 docs/architecture-review.md §3.7）。</summary>
public class FileSizeGuardTests
{
    private const int MaxLines = 1000;

    [Fact]
    public void 单文件不得超过1000行()
    {
        var violations = new List<string>();

        foreach (var file in Directory.GetFiles(RepositoryModel.SrcDir, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(RepositoryModel.RepoRoot, file).Replace('\\', '/');

            // 机器生成产物（obj/、**/Generated/**、*.g.cs）不参与手写文件行数守卫。
            if (rel.Contains("/obj/") || rel.Contains("/Generated/") || rel.EndsWith(".g.cs"))
            {
                continue;
            }

            var lines = File.ReadAllLines(file).Length;
            if (lines > MaxLines)
            {
                violations.Add($"{rel}：{lines} 行（上限 {MaxLines}）");
            }
        }

        if (violations.Count > 0)
        {
            Assert.Fail($"存在超过 {MaxLines} 行的源文件。\n违规清单：\n - {string.Join("\n - ", violations)}");
        }
    }
}
