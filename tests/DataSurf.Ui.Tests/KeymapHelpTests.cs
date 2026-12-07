using System.Xml.Linq;
using DataSurf.Desktop.Shell.Settings.Models;
using DataSurf.Desktop.Shell.Windows;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 快捷键帮助窗与键位目录一致性：目录条目都能在资源里取到动作名 / 分组名；
/// 解析出的快捷键跟随方案默认与用户覆盖，帮助条目与真实绑定一致。
/// </summary>
public sealed class KeymapHelpTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    private static Dictionary<string, string> LoadResx(string relativePath)
    {
        var path = Path.Combine(RepoRoot, relativePath);
        var doc = XDocument.Load(path);
        return doc.Root!.Elements("data")
            .ToDictionary(element => (string)element.Attribute("name")!, element => (string)element.Element("value")!);
    }

    [Fact]
    public void EveryActionAndGroupKeyExistsInResources()
    {
        var en = LoadResx("src/DataSurf.Core/Localization/Resources/ui.resx");
        var zh = LoadResx("src/DataSurf.Core/Localization/Resources/ui.zh-CN.resx");

        var missing = new List<string>();
        foreach (var action in KeymapCatalog.Actions)
        {
            if (!en.ContainsKey(action.Title) || !zh.ContainsKey(action.Title))
            {
                missing.Add(action.Id + " title: " + action.Title);
            }

            if (!en.ContainsKey(action.Group) || !zh.ContainsKey(action.Group))
            {
                missing.Add(action.Id + " group: " + action.Group);
            }
        }

        Assert.True(missing.Count == 0, "目录动作 / 分组资源键缺失：" + string.Join("; ", missing));
    }

    [Fact]
    public void EveryActionHasNonEmptySchemeDefaults()
    {
        var missing = KeymapCatalog.Actions
            .Where(action => action.SchemeDefaults.Length == 0 || action.SchemeDefaults.Any(string.IsNullOrWhiteSpace))
            .Select(action => action.Id)
            .ToArray();

        Assert.True(missing.Length == 0, "方案默认快捷键为空：" + string.Join(", ", missing));
    }

    [Theory]
    [InlineData(KeymapCatalog.SchemeDefault, 0)]
    [InlineData(KeymapCatalog.SchemeIdea, 1)]
    [InlineData(KeymapCatalog.SchemeVscode, 2)]
    public void ResolveFallsBackToSchemeDefault(string scheme, int index)
    {
        var emptyOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var action in KeymapCatalog.Actions)
        {
            var expected = action.SchemeDefaults[Math.Clamp(index, 0, action.SchemeDefaults.Length - 1)];
            var actual = KeymapCatalog.Resolve(scheme, action.Id, emptyOverrides);
            Assert.Equal(KeymapCatalog.Normalize(expected), actual);
        }
    }

    [Fact]
    public void ResolvePrefersUserOverride()
    {
        var action = KeymapCatalog.Actions[0];
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [action.Id] = "Ctrl+Alt+X",
        };

        var resolved = KeymapCatalog.Resolve(KeymapCatalog.SchemeDefault, action.Id, overrides);
        Assert.Equal("Ctrl+Alt+X", resolved);
    }

    [Fact]
    public void HelpEntriesMatchCatalogCountAndGroups()
    {
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var entries = KeymapCatalog.Actions
            .Select(action => new KeymapHelpEntry(
                action.Title,
                KeymapCatalog.Resolve(KeymapCatalog.SchemeDefault, action.Id, overrides),
                action.Group))
            .ToArray();

        Assert.Equal(KeymapCatalog.Actions.Count, entries.Length);
        Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Shortcut)));

        var validGroups = KeymapCatalog.GroupOrder.ToHashSet(StringComparer.Ordinal);
        Assert.All(entries, entry => Assert.Contains(entry.Group, validGroups));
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
