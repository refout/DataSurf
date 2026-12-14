using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Connections;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Schema.Tree.FilterPopup;

/// <summary>
/// 数据源节点上的数据库筛选浮层：勾选「所有数据库」为总开关，单库勾选立即回传；
/// 与数据源对话框「架构页」共享同一份架构模式筛选状态。
/// <para>
/// 取证见 docs/decompile/schemas.md：DataGrip 浮层宿主为 DataSourceUiUtil.buildHiddenNamespacesPopup，
/// 勾选状态写回数据源 introspection scope；模式节点由 DataSourceScopeEditorTree 承载
/// （`ADD_PATTERN_TAG="add_pattern"`，`MyTreeCellEditor` 就地编辑 `TreePatternNode$PatternWrapper`，
/// javap 见 artifacts/_ev/javap/ScopeEditorTree.txt）；本浮层只做库/架构两层勾选，不移植模式节点编辑。
/// </para>
/// </summary>
internal sealed partial class DatabaseFilterPopup : Border
{
    private sealed class Entry
    {
        public Entry(string name, bool isDefaultDatabase, bool isChecked)
        {
            Name = name;
            IsDefaultDatabase = isDefaultDatabase;
            IsChecked = isChecked;
        }

        public string Name { get; }

        public bool IsDefaultDatabase { get; }

        public bool IsChecked { get; set; }
    }

    private readonly List<Entry> _entries;
    private readonly CheckBox _master;
    private readonly StackPanel _rows = new() { Spacing = Tokens.IconTextGap };
    private bool _suppressEvents;

    /// <summary>勾选集合变化时回传当前勾选的库名；浮层保持打开，由外壳持久化并刷新树。</summary>
    public event Action<IReadOnlyList<string>>? SelectionChanged;

    /// <summary>点击工具栏刷新；外壳重读库列表后重建浮层。</summary>
    public event Action? RefreshRequested;

    /// <summary>点击关闭按钮；外壳收起浮层。</summary>
    public event Action? CloseRequested;

    public DatabaseFilterPopup(IReadOnlyList<DatabaseScopeEntry> entries)
    {
        _entries = entries
            .Select(entry => new Entry(entry.Name, entry.IsDefaultDatabase, entry.IsChecked))
            .ToList();

        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
        Padding = new Thickness(Tokens.PanelInset);
        MinWidth = 250;
        MaxHeight = 340;

        _master = BuildMasterRow();
        var list = new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = _rows,
        };

        var header = BuildHeader();
        var footer = BuildFooter();

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(footer);
        root.Children.Add(list);
        Child = root;

        RebuildRows();
        SyncMasterState();
    }

    /// <summary>自检用：当前勾选的库名快照。</summary>
    internal IReadOnlyList<string> CheckedNamesForTest =>
        _entries.Where(entry => entry.IsChecked).Select(entry => entry.Name).ToArray();

    /// <summary>自检用：全部条目快照。</summary>
    internal IReadOnlyList<DatabaseScopeEntry> EntriesForTest =>
        _entries.Select(entry => new DatabaseScopeEntry(entry.Name, entry.IsDefaultDatabase, entry.IsChecked)).ToArray();

    /// <summary>自检用：总开关三态（true=全选，false=全不选，null=部分）。</summary>
    internal bool? MasterStateForTest => _master.IsChecked;

    /// <summary>自检用：总开关勾选框。</summary>
    internal CheckBox MasterCheckForTest => _master;

    /// <summary>自检用：按序号取单库勾选框（0=总开关之后的第一条）。</summary>
    internal CheckBox EntryCheckForTest(int index) =>
        _rows.Children.OfType<CheckBox>().ElementAt(index + 1);

    private CheckBox BuildMasterRow()
    {
        var check = new CheckBox
        {
            IsThreeState = true,
            VerticalAlignment = VerticalAlignment.Center,
            Content = Ui.T("Schemas All Databases"),
        };
        check.IsCheckedChanged += OnMasterChanged;
        return check;
    }

    private DockPanel BuildHeader()
    {
        var panel = new DockPanel { Margin = new Thickness(0, 0, 0, Tokens.GroupGap) };

        var close = ToolButton("close", Ui.T("Close"), () => CloseRequested?.Invoke());
        var refresh = ToolButton("refresh", Ui.T("Refresh"), () => RefreshRequested?.Invoke());
        DockPanel.SetDock(close, Dock.Right);
        DockPanel.SetDock(refresh, Dock.Right);
        panel.Children.Add(close);
        panel.Children.Add(refresh);
        return panel;
    }

    private DockPanel BuildFooter()
    {
        var panel = new DockPanel { Margin = new Thickness(0, Tokens.GroupGap, 0, 0) };

        // 「添加模式」在原端是向 DataSourceScopeEditorTree 插入 add_pattern 节点并进入行内编辑
        // （MyTreeCellEditor 编辑 PatternWrapper，javap 见 artifacts/_ev/javap/ScopeEditorTree.txt）；
        // 本浮层是扁平勾选列表，未移植该交互，按钮置灰不弹自造对话框。
        var addPattern = new Button
        {
            Content = Ui.T("Schemas Add Schema"),
            Foreground = Palette.Faint,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            IsEnabled = false,
        };
        ToolTip.SetTip(addPattern, Ui.T("Database Filter Add Pattern Disabled"));
        DockPanel.SetDock(addPattern, Dock.Top);

        var hint = new TextBlock
        {
            Text = Ui.T("Database Filter Apply Hint"),
            Foreground = Palette.Faint,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
        };
        DockPanel.SetDock(hint, Dock.Bottom);

        panel.Children.Add(addPattern);
        panel.Children.Add(hint);
        return panel;
    }

    private static Button ToolButton(string icon, string tooltip, Action onClick)
    {
        var button = new Button
        {
            Content = Icons.View(icon, Tokens.IconSize, Palette.Muted),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(Tokens.IconTextGap),
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    private void RebuildRows()
    {
        _rows.Children.Clear();
        _rows.Children.Add(_master);

        foreach (var entry in _entries)
        {
            _rows.Children.Add(BuildEntryRow(entry));
        }
    }

    private Control BuildEntryRow(Entry entry)
    {
        var check = new CheckBox
        {
            IsChecked = entry.IsChecked,
            VerticalAlignment = VerticalAlignment.Center,
            Content = BuildEntryLabel(entry),
        };
        check.IsCheckedChanged += (_, _) => OnEntryChanged(entry, check.IsChecked == true);
        return check;
    }

    private TextBlock BuildEntryLabel(Entry entry)
    {
        var label = entry.IsDefaultDatabase
            ? entry.Name + " " + Ui.T("Schemas Default Database Suffix")
            : entry.Name;
        return new TextBlock
        {
            Text = label,
            FontWeight = entry.IsDefaultDatabase ? FontWeight.Bold : FontWeight.Normal,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private void OnMasterChanged(object? sender, RoutedEventArgs e)
    {
        if (_suppressEvents)
        {
            return;
        }

        var checkAll = _master.IsChecked == true;
        _suppressEvents = true;
        foreach (var entry in _entries)
        {
            entry.IsChecked = checkAll;
        }

        _suppressEvents = false;
        RebuildRows();
        SyncMasterState();
        RaiseSelectionChanged();
    }

    private void OnEntryChanged(Entry entry, bool isChecked)
    {
        if (_suppressEvents)
        {
            return;
        }

        entry.IsChecked = isChecked;
        SyncMasterState();
        RaiseSelectionChanged();
    }

    private void SyncMasterState()
    {
        _suppressEvents = true;
        var checkedCount = _entries.Count(static entry => entry.IsChecked);
        _master.IsChecked = _entries.Count == 0
            ? true
            : checkedCount == 0
                ? false
                : checkedCount == _entries.Count
                    ? true
                    : null;
        _suppressEvents = false;
    }

    private void RaiseSelectionChanged() =>
        SelectionChanged?.Invoke(CheckedNamesForTest);
}
