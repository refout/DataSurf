namespace DataSurf.Architecture.Tests;

/// <summary>目录命名守卫：禁止新增 <c>Utils / Helpers / Common</c> 这类兜底目录（对应 §3 判定口径）。</summary>
public class NamingGuardTests
{
    private static readonly string[] ForbiddenNames = ["Utils", "Helpers", "Common"];

    [Fact]
    public void 禁止新增_Utils_Helpers_Common_目录()
    {
        var roots = new[] { RepositoryModel.SrcDir, RepositoryModel.TestsDir };
        var hits = new List<string>();

        foreach (var root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var dir in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
            {
                if (ForbiddenNames.Contains(Path.GetFileName(dir), StringComparer.OrdinalIgnoreCase))
                {
                    hits.Add(Path.GetRelativePath(RepositoryModel.RepoRoot, dir).Replace('\\', '/'));
                }
            }
        }

        if (hits.Count > 0)
        {
            Assert.Fail(
                $"禁止使用 Utils/Helpers/Common 兜底目录，请按功能/领域归位。\n违规清单：\n - {string.Join("\n - ", hits)}");
        }
    }
}
