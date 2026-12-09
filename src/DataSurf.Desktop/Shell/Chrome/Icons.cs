using Avalonia.Controls;
using Avalonia.Media;
using FluentIcons.Avalonia.Fluent;
using FluentIcons.Common;

namespace DataSurf.Desktop.Shell.Chrome;
/// <summary>
/// 图标统一走 Fluent System Icons（FluentIcons.Avalonia，MIT，字形随包内嵌字体走，
/// 不依赖系统装没装 Fluent 字体）。语义名到 <see cref="Icon"/> 的映射收在这里，
/// 界面里只写业务语义（"table"、"lock"），换图标集时只改这张表。
/// </summary>
internal static partial class Icons
{
    private static readonly Dictionary<string, Icon> Map = new(StringComparer.Ordinal)
    {
        ["play"] = Icon.Play,
        ["stop"] = Icon.Stop,
        ["plug"] = Icon.PlugConnected,
        ["unplug"] = Icon.PlugDisconnected,
        ["database"] = Icon.Database,
        ["table"] = Icon.Table,
        ["view"] = Icon.Eye,
        ["folder"] = Icon.Folder,
        ["column"] = Icon.Column,
        ["columns"] = Icon.Table,
        ["minus"] = Icon.Subtract,
        ["key"] = Icon.Key,
        ["link"] = Icon.Link,
        ["index"] = Icon.DatabaseSearch,
        ["sequence"] = Icon.NumberSymbolSquare,
        ["function"] = Icon.MathFormula,
        ["aggregate"] = Icon.MathFormula,
        ["refresh"] = Icon.ArrowSync,
        ["plus"] = Icon.Add,
        ["trash"] = Icon.Delete,
        ["close"] = Icon.Dismiss,
        ["search"] = Icon.Search,
        ["terminal"] = Icon.WindowConsole,
        ["download"] = Icon.ArrowDownload,
        ["filter"] = Icon.Filter,
        ["settings"] = Icon.Settings,
        ["history"] = Icon.History,
        ["chevron-right"] = Icon.ChevronRight,
        ["chevron-left"] = Icon.ChevronLeft,
        ["chevron-double-left"] = Icon.ChevronDoubleLeft,
        ["chevron-double-right"] = Icon.ChevronDoubleRight,
        ["chevron-down"] = Icon.ChevronDown,
        ["chevron-up"] = Icon.ChevronUp,
        ["expand-all"] = Icon.ChevronDown,
        ["collapse-all"] = Icon.ChevronUp,
        ["copy"] = Icon.Copy,
        ["activity"] = Icon.DataLine,
        ["file-text"] = Icon.DocumentText,
        ["users"] = Icon.People,
        ["lock"] = Icon.LockClosed,
        ["dot"] = Icon.CircleSmall,
        ["check"] = Icon.Checkmark,
        ["undo"] = Icon.ArrowUndo,
        ["redo"] = Icon.ArrowRedo,
        ["align"] = Icon.TextAlignLeft,
        ["sort-up"] = Icon.ArrowSortUp,
        ["sort-down"] = Icon.ArrowSortDown,
        ["more"] = Icon.MoreHorizontal,
        ["expand-component"] = Icon.ArrowExpand,
        ["collapse-component"] = Icon.ArrowMinimize,
        ["menu"] = Icon.Navigation,
        ["flash"] = Icon.Flash,
        ["trigger"] = Icon.Pulse,
        ["type"] = Icon.Tag,
        ["domain"] = Icon.Tag,
        ["role"] = Icon.People,
        ["save"] = Icon.Save,
        ["edit"] = Icon.Edit,
        ["help"] = Icon.QuestionCircle,
    };

    /// <summary>
    /// 取一个图标控件。字形本身画在图标字体里，指定 FontSize 即可；
    /// 同一个尺寸下所有图标的视觉重量由字体保证一致，不再各自缩包围盒。
    /// </summary>
    public static Control View(string name, double size = 16, IBrush? brush = null, double thickness = 0) =>
        Make(name, size, brush, IconVariant.Regular);

    /// <summary>实心图标（执行键的绿三角这类）。</summary>
    public static Control Solid(string name, double size = 16, IBrush? brush = null) =>
        Make(name, size, brush, IconVariant.Filled);

    /// <summary>图标元数据（语义名 → 字形枚举）的有界 LRU 缓存；容量 256 条，超出淘汰最久未用。</summary>
    private static readonly BoundedResourceCache<string, Icon> IconCache = new(256);


    private static FluentIcon Make(string name, double size, IBrush? brush, IconVariant variant) => new()
    {
        Icon = IconCache.GetOrAdd(name, n => Map.TryGetValue(n, out var found) ? found : Icon.CircleSmall),
        IconVariant = variant,
        IconSize = IconSize.Resizable,
        FontSize = size,
        Foreground = brush ?? Palette.Muted,
        Width = size,
        Height = size,
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        IsHitTestVisible = false,
    };
}


