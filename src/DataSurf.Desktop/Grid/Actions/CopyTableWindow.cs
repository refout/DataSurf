using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;

namespace DataSurf.Desktop.Grid.Actions;

/// <summary>一个可选择的目标连接。</summary>
public sealed record CopyTargetProfile(string Name, string ProviderId, string ConnectionString);

/// <summary>
/// 跨库复制对话框：选目标连接与目标表、勾选列映射、查看不兼容告警并选择跳过/强制，
/// 进度条回传批次进度，完成后给出行数与抽样比对摘要。列表项全部代码构造，不走反射绑定。
/// </summary>
internal sealed class CopyTableWindow : Window
{
    private readonly IDbSession? _source;
    private readonly string _sourceTable;
    private readonly QueryResult _sourceResult;
    private readonly ComboBox _targetBox;
    private readonly TextBox _targetTable;
    private readonly CheckBox _createMissing;
    private readonly RadioButton _keepExisting;
    private readonly RadioButton _truncateExisting;
    private readonly StackPanel _mappingList;
    private readonly ProgressBar _progress;
    private readonly TextBlock _summary;
    private readonly Button _start;
    private readonly List<MappingRow> _rows;

    private CopyTableWindow(
        IDbSession? source,
        string sourceTable,
        QueryResult sourceResult,
        IReadOnlyList<CopyTargetProfile> targets)
    {
        _source = source;
        _sourceTable = sourceTable;
        _sourceResult = sourceResult;

        Title = "复制表数据到其他库";
        Width = 820;
        Height = 620;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _targetBox = new ComboBox { MinWidth = 180 };
        foreach (var target in targets)
        {
            _targetBox.Items.Add(new ComboBoxItem { Content = target.Name, Tag = target });
        }

        if (_targetBox.Items.Count > 0)
        {
            _targetBox.SelectedIndex = 0;
        }

        _targetTable = new TextBox { Text = sourceTable, MinWidth = 150 };
        _createMissing = new CheckBox { Content = "目标表不存在时新建同名表", IsChecked = true };

        _keepExisting = new RadioButton
        {
            Content = "中止：保留原有行（默认）",
            GroupName = "target-existing",
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _truncateExisting = new RadioButton
        {
            Content = "清空后写入",
            GroupName = "target-existing",
            VerticalAlignment = VerticalAlignment.Center,
        };
        _truncateExisting.IsCheckedChanged += OnTruncateChanged;

        var existingRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "目标表已有数据：", VerticalAlignment = VerticalAlignment.Center },
                _keepExisting,
                _truncateExisting,
            },
        };

        var targetRow = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(16, 12, 16, 4),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                    {
                        new TextBlock { Text = "目标连接", VerticalAlignment = VerticalAlignment.Center },
                        _targetBox,
                        new TextBlock { Text = "目标表", VerticalAlignment = VerticalAlignment.Center },
                        _targetTable,
                    },
                },
                _createMissing,
                existingRow,
            },
        };

        var mappings = TableCopyPlanner.Map(sourceResult.Columns, sourceResult.Columns);
        _rows = mappings.Select(static mapping => new MappingRow(mapping)).ToList();
        _mappingList = new StackPanel { Spacing = 6, Margin = new Thickness(16, 4, 16, 8) };
        foreach (var row in _rows)
        {
            AddMappingRow(row);
        }

        _progress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 8, Margin = new Thickness(16, 4, 16, 4) };
        _summary = new TextBlock
        {
            Foreground = Palette.Muted,
            Margin = new Thickness(16, 4, 16, 8),
            Text = "勾选要复制的列；红色为不兼容列，可跳过或强制写入。",
            TextWrapping = TextWrapping.Wrap,
        };

        _start = new Button { Content = "开始复制", MinWidth = 100, IsDefault = true };
        _start.Click += OnStart;
        var close = new Button { Content = "关闭", MinWidth = 80, IsCancel = true };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { _start, close },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        DockPanel.SetDock(targetRow, Dock.Top);
        DockPanel.SetDock(_summary, Dock.Top);
        DockPanel.SetDock(_progress, Dock.Top);
        root.Children.Add(actions);
        root.Children.Add(targetRow);
        root.Children.Add(_summary);
        root.Children.Add(_progress);
        root.Children.Add(_mappingList);
        Content = root;
    }

    /// <summary>探针库预设目标连接（自检/演示用）；SQLite 走本地临时文件。</summary>
    public static IReadOnlyList<CopyTargetProfile> ProbeTargets()
    {
        var sqliteFile = Path.Combine(Path.GetTempPath(), "datasurf-copy-probe.db");
        return new[]
        {
            new CopyTargetProfile("PostgreSQL 探针", "postgres",
                "Host=10.0.0.10;Port=54321;Username=postgres;Password=88888888;Database=datasurf_probe"),
            new CopyTargetProfile("MySQL 探针", "mysql",
                "Host=10.0.0.10;Port=33306;Username=root;Password=88888888;Database=datasurf_probe"),
            new CopyTargetProfile("SQL Server 探针", "sqlserver",
                "Server=10.0.0.10,31433;User ID=sa;Password=DataSurf2026x;Database=datasurf_probe;TrustServerCertificate=True;Encrypt=Optional"),
            new CopyTargetProfile("SQLite 临时库", "sqlite", "Data Source=" + sqliteFile),
        };
    }

    /// <summary>打开复制对话框；无可用目标连接或空结果时返回 null。</summary>
    public static CopyTableWindow? ShowFor(
        Window owner,
        IDbSession? source,
        string sourceTable,
        QueryResult sourceResult,
        IReadOnlyList<CopyTargetProfile> targets)
    {
        if (sourceResult.Columns.Count == 0)
        {
            return null;
        }

        var window = new CopyTableWindow(source, sourceTable, sourceResult, targets);
        window.Show(owner);
        return window;
    }

    private void AddMappingRow(MappingRow row)
    {
        var check = new CheckBox
        {
            Content = row.Mapping.SourceName + " → " + row.Mapping.TargetName,
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        check.IsCheckedChanged += (_, _) => row.Included = check.IsChecked == true;

        var badge = new TextBlock
        {
            Text = row.StatusText,
            Foreground = row.StatusBrush,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var warn = new TextBlock
        {
            Text = row.Warning,
            Foreground = Palette.Warning,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        var skip = new RadioButton
        {
            Content = "跳过",
            GroupName = row.Mapping.SourceName,
            IsChecked = row.Mapping.Status != ColumnCompatibility.Incompatible,
            Margin = new Thickness(8, 0, 0, 0),
        };
        var force = new RadioButton
        {
            Content = "强制",
            GroupName = row.Mapping.SourceName,
            Margin = new Thickness(8, 0, 0, 0),
        };
        skip.IsCheckedChanged += (_, _) => row.Force = skip.IsChecked != true;
        force.IsCheckedChanged += (_, _) => row.Force = force.IsChecked == true;

        var line = new Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("2*,auto,2*,auto,auto"),
            Margin = new Thickness(0, 0, 0, 6),
            Children = { check, badge, warn, skip, force },
        };
        Avalonia.Controls.Grid.SetColumn(check, 0);
        Avalonia.Controls.Grid.SetColumn(badge, 1);
        Avalonia.Controls.Grid.SetColumn(warn, 2);
        Avalonia.Controls.Grid.SetColumn(skip, 3);
        Avalonia.Controls.Grid.SetColumn(force, 4);
        _mappingList.Children.Add(line);
    }

    /// <summary>自检/截图用：切换「清空后写入」口径并刷新按钮文案与配色。</summary>
    internal void SetTruncateForTest(bool truncate)
    {
        _truncateExisting.IsChecked = truncate;
        _keepExisting.IsChecked = !truncate;
    }

    private void OnTruncateChanged(object? sender, RoutedEventArgs e)
    {
        var truncate = _truncateExisting.IsChecked == true;
        _start.Content = truncate ? "开始复制（先清空目标表）" : "开始复制";
        _start.Foreground = truncate ? Palette.Error : null;
    }

    private async void OnStart(object? sender, RoutedEventArgs e)
    {
        if (App.Host is null || _source is null)
        {
            _summary.Text = "缺少源会话或会话宿主。";
            return;
        }

        if (_targetBox.SelectedItem is not ComboBoxItem { Tag: CopyTargetProfile profile })
        {
            _summary.Text = "缺少目标连接。";
            return;
        }

        var targetTable = string.IsNullOrWhiteSpace(_targetTable.Text) ? _sourceTable : _targetTable.Text.Trim();
        var truncateTarget = _truncateExisting.IsChecked == true;
        if (truncateTarget)
        {
            var confirmed = await ConfirmWindow.ShowAsync(
                this,
                "确认清空目标表",
                "将先删除目标表已有数据，再写入本次复制内容",
                $"目标表：{targetTable}；原有行删除后无法恢复。",
                confirmText: "清空并复制");
            if (!confirmed)
            {
                _summary.Text = "已取消：未清空目标表。";
                return;
            }
        }

        _start.IsEnabled = false;
        _summary.Text = "正在打开目标连接并分批复制…";
        _progress.Value = 0;

        try
        {
            await using var target = await App.Host.OpenAsync(
                new ConnectionProfile(profile.ProviderId, profile.Name, profile.ConnectionString),
                CancellationToken.None);

            var selectedMappings = _rows
                .Where(static row => row.Included)
                .Select(row => row.Mapping with { Force = row.Force })
                .ToList();

            var progress = new Progress<(int DoneRows, int TotalRows)>(report =>
            {
                var ratio = report.TotalRows <= 0 ? 0 : (double)report.DoneRows / report.TotalRows;
                _progress.Value = ratio * 100;
            });

            var report = await TableCopyReplication.ReplicateAsync(
                _source, _sourceTable, target, targetTable, _sourceResult.Rows.Count,
                CancellationToken.None, _createMissing.IsChecked == true, progress, selectedMappings,
                truncateTarget);

            _progress.Value = 100;
            var skipped = string.Join(", ", report.SkippedColumns);
            _summary.Text = report.Ok
                ? $"完成：目标 {report.TargetRows} 行，抽样 {report.SampleMatched}/{report.SampleChecked} 列匹配"
                : $"复制未完全成功：目标 {report.TargetRows} 行，抽样 {report.SampleMatched}/{report.SampleChecked}；{report.Error}";
            if (skipped.Length > 0)
            {
                _summary.Text += $"；跳过列：{skipped}";
            }
        }
        catch (Exception error)
        {
            _summary.Text = "复制失败：" + error.Message;
        }
        finally
        {
            _start.IsEnabled = true;
        }
    }

    private sealed class MappingRow
    {
        public MappingRow(ColumnMapping mapping)
        {
            Mapping = mapping;
        }

        public ColumnMapping Mapping { get; }

        public bool Included { get; set; } = true;

        public bool Force { get; set; }

        public string StatusText => Mapping.Status switch
        {
            ColumnCompatibility.Compatible => "兼容",
            ColumnCompatibility.WarnConvert => "需转换",
            _ => "不兼容",
        };

        public IBrush StatusBrush => Mapping.Status switch
        {
            ColumnCompatibility.Compatible => Palette.Success,
            ColumnCompatibility.WarnConvert => Palette.Warning,
            _ => Palette.Error,
        };

        public string Warning => Mapping.Warning ?? string.Empty;
    }
}
