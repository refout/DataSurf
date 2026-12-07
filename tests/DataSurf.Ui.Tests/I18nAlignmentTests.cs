using System.Xml.Linq;

namespace DataSurf.Ui.Tests;

/// <summary>
/// i18n 资源对齐与硬编码扫描：en-US / zh-CN 键集合严格一致；代码里 <c>Ui.T</c> / <c>Ui.Menu</c>
/// 引用的键都在资源中；本批已接线的对话框文件内不残留面向用户的中文硬编码字面量。
/// </summary>
public sealed class I18nAlignmentTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    private static readonly string[] WiredDialogFiles =
    [
        "src/DataSurf.Desktop/Shell/Windows/InfoWindow.cs",
        "src/DataSurf.Desktop/Shell/Windows/ConfirmWindow.cs",
        "src/DataSurf.Desktop/Shell/Windows/PromptWindow.cs",
        "src/DataSurf.Desktop/Shell/Windows/ApprovalWindow.cs",
        "src/DataSurf.Desktop/Shell/Windows/ActionsWindow.cs",
        "src/DataSurf.Desktop/Shell/Windows/DiagnosticsWindow.cs",
        "src/DataSurf.Desktop/Shell/Windows/ProblemsListView.cs",
        "src/DataSurf.Desktop/Shell/Windows/StatusWindow.cs",
        "src/DataSurf.Desktop/Workspace/AuditPanel.cs",
        "src/DataSurf.Desktop/Workspace/Bookmarks/BookmarksListView.cs",
        "src/DataSurf.Desktop/Workspace/Bookmarks/BookmarkTypeManagerPanel.cs",
        "src/DataSurf.Desktop/Workspace/Changeset/ChangesetPanel.cs",
        "src/DataSurf.Desktop/Workspace/History/DataSourceHistoryPanel.cs",
        "src/DataSurf.Desktop/Workspace/Favorites/FavoritesModel.cs",
        "src/DataSurf.Desktop/Workspace/Favorites/FavoritesToolWindow.cs",
        "src/DataSurf.Desktop/Workspace/History/FileHistoryWindow.cs",
        "src/DataSurf.Desktop/Workspace/History/HistoryPanel.cs",
        "src/DataSurf.Desktop/Workspace/History/LocalHistoryWindow.cs",
        "src/DataSurf.Desktop/Workspace/Bookmarks/MnemonicBookmarkWindow.cs",
        "src/DataSurf.Desktop/Workspace/Search/OccurrenceListWindow.cs",
        "src/DataSurf.Desktop/Workspace/ProjectView/ProjectViewPanel.cs",
        "src/DataSurf.Desktop/Workspace/Switcher/SwitcherOverlay.cs",
        "src/DataSurf.Desktop/Workspace/Search/UsageResultModel.cs",
        "src/DataSurf.Desktop/Workspace/Search/UsageResultsPanel.cs",
        "src/DataSurf.Desktop/Workspace/Search/UsageTree.cs",
        "src/DataSurf.Desktop/Shell/Windows/KeymapHelpWindow.cs",
    ];

    private static Dictionary<string, string> LoadResx(string relativePath)
    {
        var path = Path.Combine(RepoRoot, relativePath);
        var doc = XDocument.Load(path);
        return doc.Root!.Elements("data")
            .ToDictionary(element => (string)element.Attribute("name")!, element => (string)element.Element("value")!);
    }

    [Fact]
    public void EnAndZhKeySetsAreAligned()
    {
        var en = LoadResx("src/DataSurf.Core/Localization/Resources/ui.resx");
        var zh = LoadResx("src/DataSurf.Core/Localization/Resources/ui.zh-CN.resx");

        var missingInZh = en.Keys.Except(zh.Keys).ToArray();
        var missingInEn = zh.Keys.Except(en.Keys).ToArray();

        Assert.True(missingInZh.Length == 0, "en-US 缺少 zh-CN 翻译：" + string.Join(", ", missingInZh));
        Assert.True(missingInEn.Length == 0, "zh-CN 存在 en-US 未定义的键：" + string.Join(", ", missingInEn));
    }

    [Fact]
    public void EveryReferencedKeyExistsInResources()
    {
        var en = LoadResx("src/DataSurf.Core/Localization/Resources/ui.resx");
        var desktop = Path.Combine(RepoRoot, "src/DataSurf.Desktop");
        var missing = new List<string>();

        foreach (var file in Directory.EnumerateFiles(desktop, "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (System.Text.RegularExpressions.Match match in
                System.Text.RegularExpressions.Regex.Matches(text, @"Ui\.(?:T|Menu)\(""([^""]+)"""))
            {
                var key = match.Groups[1].Value;
                if (!en.ContainsKey(key))
                {
                    missing.Add($"{Path.GetRelativePath(RepoRoot, file)}: {key}");
                }
            }
        }

        Assert.True(missing.Count == 0, "引用了资源中不存在的键：" + string.Join("; ", missing));
    }

    [Fact]
    public void EnUsValuesContainNoChinese()
    {
        var en = LoadResx("src/DataSurf.Core/Localization/Resources/ui.resx");
        var cjk = new System.Text.RegularExpressions.Regex("[一-鿿]");
        var leftovers = en.Where(pair => cjk.IsMatch(pair.Value)).Select(pair => pair.Key).ToArray();

        Assert.True(leftovers.Length == 0, "en-US 资源值残留中文：" + string.Join(", ", leftovers));
    }

    [Fact]
    public void WiredDialogsHaveNoHardcodedCjk()
    {
        var cjk = new System.Text.RegularExpressions.Regex("[一-鿿]");
        var literals = new System.Text.RegularExpressions.Regex("\"([^\"]*(?:\\\\.[^\"]*)*)\"");
        var leftovers = new List<string>();

        foreach (var relative in WiredDialogFiles)
        {
            var path = Path.Combine(RepoRoot, relative);
            foreach (var line in File.ReadAllLines(path))
            {
                var trimmed = line.TrimStart();
                if (trimmed.StartsWith("//") || trimmed.StartsWith("///"))
                {
                    continue;
                }

                foreach (System.Text.RegularExpressions.Match match in literals.Matches(line))
                {
                    var value = match.Groups[1].Value;
                    if (cjk.IsMatch(value))
                    {
                        leftovers.Add($"{relative}: {value}");
                    }
                }
            }
        }

        Assert.True(leftovers.Count == 0, "已接线对话框仍有硬编码中文：" + string.Join("; ", leftovers));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src/DataSurf.Core/Localization/Resources/ui.resx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("找不到仓库根目录（ui.resx）");
    }
}
