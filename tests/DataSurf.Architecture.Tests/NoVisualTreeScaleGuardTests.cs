namespace DataSurf.Architecture.Tests;

/// <summary>
/// 守卫：网格与外壳目录禁止用 RenderTransform / ScaleTransform / LayoutTransform 缩放整棵视觉树；
/// IDE 缩放只能走「基值 × 系数」重排版（UiScale.Apply）。
/// </summary>
public sealed class NoVisualTreeScaleGuardTests
{
    private static readonly string[] GuardedRelativeDirs =
    {
        "DataSurf.Desktop/Grid",
        "DataSurf.Desktop/Shell",
    };

    private static readonly string[] ForbiddenTokens =
    {
        "RenderTransform",
        "ScaleTransform",
        "LayoutTransform",
    };

    [Fact]
    public void GridAndShellDoNotScaleVisualTreeWithTransforms()
    {
        var violations = new List<string>();
        foreach (var relative in GuardedRelativeDirs)
        {
            var dir = Path.Combine(RepositoryModel.SrcDir, relative);
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (var file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllLines(file);
                for (var index = 0; index < lines.Length; index++)
                {
                    foreach (var token in ForbiddenTokens)
                    {
                        if (lines[index].Contains(token, StringComparison.Ordinal))
                        {
                            violations.Add(
                                $"{Path.GetRelativePath(RepositoryModel.RepoRoot, file)}:{index + 1} {token}");
                        }
                    }
                }
            }
        }

        Assert.Empty(violations);
    }
}
