using DataSurf.Core.Settings;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Favorites;

/// <summary>收藏对象种类：库 / schema / 表 / 例程。</summary>
internal static class FavoriteKind
{
    public const string Database = "database";
    public const string Schema = "schema";
    public const string Table = "table";
    public const string Routine = "routine";

    /// <summary>种类的展示名。</summary>
    public static string Label(string kind) => kind switch
    {
        Database => Ui.T("Kind Database"),
        Schema => Ui.T("Kind Schema"),
        Table => Ui.T("Kind Table"),
        Routine => Ui.T("Kind Routine"),
        _ => kind,
    };
}

/// <summary>一条收藏：种类、所属容器、对象名与展示标题。</summary>
internal sealed record FavoriteTarget(string Kind, string Container, string Name, string Label)
{
    /// <summary>持久化编码：kind|container|name|label，反斜杠与竖线转义。</summary>
    public string Ref => string.Join("|", Escape(Kind), Escape(Container), Escape(Name), Escape(Label));

    public static FavoriteTarget? Decode(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        var parts = reference.Split('|');
        if (parts.Length != 4)
        {
            return null;
        }

        var kind = Unescape(parts[0]);
        var container = Unescape(parts[1]);
        var name = Unescape(parts[2]);
        var label = Unescape(parts[3]);
        return new FavoriteTarget(kind, container, name, label);
    }

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("|", "\\|");

    private static string Unescape(string value) =>
        value.Replace("\\|", "|").Replace("\\\\", "\\");
}

/// <summary>
/// 收藏模型：增删、去重，持久化到 <see cref="UiSettings.FavoriteRefs"/>。
/// 不引用结构树或会话，选中对象由外壳回调喂入，打开动作也交回外壳执行。
/// </summary>
internal sealed class FavoritesModel
{
    private readonly UiSettings _settings;
    private readonly List<FavoriteTarget> _items = new();

    public FavoritesModel(UiSettings settings)
    {
        _settings = settings;
        foreach (var reference in settings.FavoriteRefs)
        {
            if (FavoriteTarget.Decode(reference) is { } target)
            {
                _items.Add(target);
            }
        }
    }

    /// <summary>全部收藏，按种类再按名称排序。</summary>
    public IReadOnlyList<FavoriteTarget> All =>
        _items.OrderBy(static item => item.Kind, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    /// <summary>加入收藏；同种类同容器同名视为已存在，返回 <see langword="false"/>。</summary>
    public bool Add(FavoriteTarget target)
    {
        if (string.IsNullOrWhiteSpace(target.Name) || Contains(target))
        {
            return false;
        }

        _items.Add(target);
        Persist();
        return true;
    }

    /// <summary>移除收藏；不存在返回 <see langword="false"/>。</summary>
    public bool Remove(FavoriteTarget target)
    {
        var removed = _items.RemoveAll(item => IsSame(item, target));
        if (removed == 0)
        {
            return false;
        }

        Persist();
        return true;
    }

    /// <summary>是否已收藏同一对象。</summary>
    public bool Contains(string kind, string container, string name) =>
        _items.Any(item => IsSame(item, new FavoriteTarget(kind, container, name, string.Empty)));

    private bool Contains(FavoriteTarget target) => _items.Any(item => IsSame(item, target));

    private static bool IsSame(FavoriteTarget a, FavoriteTarget b) =>
        a.Kind.Equals(b.Kind, StringComparison.OrdinalIgnoreCase)
        && a.Container.Equals(b.Container, StringComparison.OrdinalIgnoreCase)
        && a.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase);

    private void Persist()
    {
        _settings.FavoriteRefs = _items.Select(static item => item.Ref).ToList();
        _settings.Save();
    }
}
