using DataSurf.Core.Schema;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace;

/// <summary>用法结果树节点：分组头或单条命中叶子。</summary>
internal sealed class UsageTreeNode
{
    public UsageTreeNode(
        string label,
        string key,
        string kindLabel,
        UsageHit? hit,
        IReadOnlyList<UsageTreeNode> children)
    {
        Label = label;
        Key = key;
        KindLabel = kindLabel;
        Hit = hit;
        Children = children;
        HitCount = children.Count == 0
            ? (hit is null ? 0 : 1)
            : children.Sum(static child => child.HitCount);
    }

    /// <summary>节点展示标签。</summary>
    public string Label { get; }

    /// <summary>节点稳定键（排除 / 包含 / 移除按键记账）。</summary>
    public string Key { get; }

    /// <summary>对象类型标签（表 / 视图 / 例程等）。</summary>
    public string KindLabel { get; }

    /// <summary>叶子命中；分组头为 <see langword="null"/>。</summary>
    public UsageHit? Hit { get; }

    public IReadOnlyList<UsageTreeNode> Children { get; }

    public int HitCount { get; }

    public bool IsLeaf => Hit is not null;
}

/// <summary>按分组口径把扁平命中列表组装成多级结果树。</summary>
internal static class UsageTreeBuilder
{
    /// <summary>按 <paramref name="mode"/> 构建结果树。</summary>
    public static IReadOnlyList<UsageTreeNode> Build(IReadOnlyList<UsageHit> hits, UsageGroupingMode mode)
    {
        var levels = GroupingLevels(mode);
        return BuildLevel(hits, levels, 0);
    }

    /// <summary>整棵树的最大层级数（叶子计 1 层）。</summary>
    public static int Depth(IReadOnlyList<UsageTreeNode> nodes)
    {
        if (nodes.Count == 0)
        {
            return 0;
        }

        return nodes.Max(static node => node.Children.Count == 0 ? 1 : Depth(node.Children) + 1);
    }

    private static IReadOnlyList<UsageTreeNode> BuildLevel(
        IReadOnlyList<UsageHit> hits,
        IReadOnlyList<Func<UsageHit, (string Key, string Label)>> levels,
        int depth)
    {
        if (depth >= levels.Count)
        {
            return hits
                .Select(static hit => new UsageTreeNode(
                    hit.LineText,
                    UsageResultModel.HitKey(hit),
                    string.Empty,
                    hit,
                    Array.Empty<UsageTreeNode>()))
                .ToArray();
        }

        var selector = levels[depth];
        return hits
            .GroupBy(hit => selector(hit).Key, StringComparer.Ordinal)
            .Select(group =>
            {
                var first = group.First();
                var (_, label) = selector(first);
                var children = BuildLevel(group.ToArray(), levels, depth + 1);
                return new UsageTreeNode(
                    label,
                    group.Key,
                    UsageResultModel.KindLabel(first.ObjectKind),
                    null,
                    children);
            })
            .OrderBy(static node => node.Label, StringComparer.Ordinal)
            .ToArray();
    }

    private static IReadOnlyList<Func<UsageHit, (string Key, string Label)>> GroupingLevels(UsageGroupingMode mode)
    {
        return mode switch
        {
            UsageGroupingMode.Directory => new Func<UsageHit, (string, string)>[] { BySchema, ByObject },
            UsageGroupingMode.DirectoryStructure => new Func<UsageHit, (string, string)>[] { BySchema, ByObjectPath },
            UsageGroupingMode.FileStructure => new Func<UsageHit, (string, string)>[] { ByObject, ByAccess },
            UsageGroupingMode.Module => new Func<UsageHit, (string, string)>[] { ByKind, ByObject },
            UsageGroupingMode.Scope => new Func<UsageHit, (string, string)>[] { ByScope, ByObject },
            UsageGroupingMode.UsageType => new Func<UsageHit, (string, string)>[] { ByUsageType, ByObject },
            UsageGroupingMode.ShortFilePath => new Func<UsageHit, (string, string)>[] { ByShortObject },
            // FlattenModules：不建任何中间模块层，叶子直接挂在根下。
            UsageGroupingMode.FlattenModules => Array.Empty<Func<UsageHit, (string, string)>>(),
            _ => new Func<UsageHit, (string, string)>[] { ByObject },
        };
    }

    private static (string Key, string Label) BySchema(UsageHit hit) =>
        ("schema:" + hit.ObjectSchema, hit.ObjectSchema);

    private static (string Key, string Label) ByObject(UsageHit hit) =>
        ("obj:" + Qualified(hit), Qualified(hit));

    private static (string Key, string Label) ByObjectPath(UsageHit hit) =>
        ("obj:" + Qualified(hit), hit.ObjectSchema + "/" + hit.ObjectName);

    private static (string Key, string Label) ByShortObject(UsageHit hit) =>
        ("obj:" + Qualified(hit), hit.ObjectName);

    private static (string Key, string Label) ByKind(UsageHit hit) =>
        ("kind:" + hit.ObjectKind, UsageResultModel.KindLabel(hit.ObjectKind));

    private static (string Key, string Label) ByAccess(UsageHit hit) =>
        ("access:" + hit.Access, AccessLabel(hit.Access));

    private static (string Key, string Label) ByScope(UsageHit hit) =>
        hit.ReferenceKind.Equals("catalog", StringComparison.Ordinal)
            ? ("scope:catalog", Ui.T("Scope Catalog"))
            : ("scope:definition", Ui.T("Scope Definition"));

    private static (string Key, string Label) ByUsageType(UsageHit hit)
    {
        if (hit.IsComment)
        {
            return ("type:comment", Ui.T("Type Comment"));
        }

        if (hit.IsImport)
        {
            return ("type:import", Ui.T("Type Import"));
        }

        return hit.Access switch
        {
            "write" => ("type:write", Ui.T("Write Access")),
            "read" => ("type:read", Ui.T("Read Access")),
            _ => ("type:plain", Ui.T("Plain Reference")),
        };
    }

    private static string AccessLabel(string access) => access switch
    {
        "write" => Ui.T("Write Access"),
        "read" => Ui.T("Read Access"),
        _ => Ui.T("Unmarked"),
    };

    private static string Qualified(UsageHit hit) => hit.ObjectSchema + "." + hit.ObjectName;
}
