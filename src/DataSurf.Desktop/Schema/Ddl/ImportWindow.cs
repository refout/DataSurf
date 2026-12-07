using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Import;

namespace DataSurf.Desktop.Schema.Ddl;
/// <summary>
/// 导入数据：选文件、对列、预览前 100 行、选错误策略，再分批写入。
/// 执行中只显示已提交行数，取消即回滚单事务模式。
/// </summary>
internal sealed class ImportWindow : Window
{
    private readonly IDbSession _session;
    private readonly string _providerId;
    private readonly string _container;
    private readonly string _table;
    private readonly IReadOnlyList<ColumnInfo> _columns;
    private readonly TextBox _path = new() { PlaceholderText = "CSV / TSV / JSON Lines 文件" };
    private readonly ComboBox _encoding = new()
    {
        ItemsSource = new[] { "UTF-8", "GB18030" },
        SelectedIndex = 0,
    };
    private readonly ComboBox _policy = new()
    {
        ItemsSource = new[] { "遇错中止", "跳过并记录", "整批单事务" },
        SelectedIndex = 1,
    };
    private readonly StackPanel _mapping = new() { Spacing = 6 };
    private readonly TextBox _preview = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        FontSize = 12,
        TextWrapping = TextWrapping.NoWrap,
        Height = 220,
    };
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Palette.Muted };
    private readonly ProgressBar _progress = new() { Height = 4, Minimum = 0, Maximum = 100 };
    private readonly Button _run = new() { Content = "开始导入", MinWidth = 96, IsEnabled = false };
    private readonly Button _cancel = new() { Content = "取消", MinWidth = 80, IsEnabled = false };
    private readonly TextBlock _error = new() { FontSize = 11, Foreground = Palette.Error, IsVisible = false };
    private readonly List<ImportColumn> _map = new();
    private string[] _headers = Array.Empty<string>();
    private CancellationTokenSource? _running;

    public ImportWindow(IDbSession session, string container, string table, IReadOnlyList<ColumnInfo> columns, string? initialPath = null)
    {
        _session = session;
        _providerId = session.Descriptor.Id;
        _container = container;
        _table = table;
        _columns = columns;

        Title = "导入数据 · " + table;
        Width = 820;
        Height = 700;
        MinHeight = 520;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var browse = new Button { Content = "浏览…", MinHeight = 0, Padding = new Thickness(10, 4) };
        browse.Click += async (_, _) => await PickFileAsync();
        var pathLine = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(browse, Dock.Right);
        pathLine.Children.Add(browse);
        pathLine.Children.Add(_path);

        _run.Click += async (_, _) => await RunAsync();
        _cancel.Click += (_, _) => _running?.Cancel();
        Closed += OnClosed;
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        if (initialPath is { Length: > 0 })
        {
            _path.Text = initialPath;
            LoadMapping(initialPath);
        }

        Content = new DockPanel
        {
            Margin = new Thickness(16),
            LastChildFill = true,
            Children =
            {
                Header(pathLine),
                Footer(close),
                Body(),
            },
        };
    }

    /// <summary>窗口直接关闭（点系统叉、Esc 或关闭钮）时，进行中的导入立即取消并释放令牌。</summary>
    private void OnClosed(object? sender, EventArgs e)
    {
        if (_running is { } running)
        {
            running.Cancel();
            running.Dispose();
            _running = null;
        }
    }

    private Control Header(Control pathLine)
    {
        var top = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Label("源文件"),
                pathLine,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                    {
                        Field("编码", _encoding, 120),
                        Field("错误策略", _policy, 150),
                        new TextBlock
                        {
                            Text = "编码按声明读取，不猜测；列按名称自动匹配，未匹配的源列视为跳过。",
                            FontSize = 11,
                            Foreground = Palette.Muted,
                            VerticalAlignment = VerticalAlignment.Bottom,
                            TextWrapping = TextWrapping.Wrap,
                        },
                    },
                },
                _error,
            },
        };
        DockPanel.SetDock(top, Dock.Top);
        return top;
    }

    private Control Body()
    {
        var mappingBox = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8),
            Child = _mapping,
        };
        var grid = new Avalonia.Controls.Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto,220"),
            ColumnDefinitions = new ColumnDefinitions("*"),
        };
        AddRow(grid, Label("列映射"), 0);
        AddRow(grid, new ScrollViewer { Content = mappingBox, MaxHeight = 180 }, 1);
        AddRow(grid, Label("预览（前 100 行，✗ 为转换失败）"), 2);
        var previewBorder = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = _preview,
        };
        AddRow(grid, previewBorder, 3);
        return grid;

        static void AddRow(Avalonia.Controls.Grid target, Control child, int row)
        {
            Avalonia.Controls.Grid.SetRow(child, row);
            target.Children.Add(child);
        }
    }

    private Control Footer(Control close)
    {
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { _status, _cancel, _run, close },
        };
        var panel = new StackPanel { Spacing = 8, Children = { _progress, actions } };
        DockPanel.SetDock(panel, Dock.Bottom);
        return panel;
    }

    private async Task PickFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择导入文件",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("数据文件") { Patterns = new[] { "*.csv", "*.tsv", "*.jsonl", "*.ndjson" } },
            },
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path)
        {
            return;
        }

        _path.Text = path;
        LoadMapping(path);
    }

    private Encoding CurrentEncoding => _encoding.SelectedIndex == 1
        ? Encoding.GetEncoding("GB18030")
        : Encoding.UTF8;

    private void LoadMapping(string path)
    {
        try
        {
            _headers = DataImporter.ReadHeaders(path, CurrentEncoding).ToArray();
        }
        catch (Exception ex)
        {
            Fail("读取表头失败：" + ex.Message);
            return;
        }

        _error.IsVisible = false;
        _mapping.Children.Clear();
        _map.Clear();
        for (var i = 0; i < _headers.Length; i++)
        {
            var match = _columns.FirstOrDefault(c => c.Name.Equals(_headers[i], StringComparison.OrdinalIgnoreCase));
            var target = new ComboBox
            {
                ItemsSource = new[] { "跳过" }.Concat(_columns.Select(static c => c.Name)).ToArray(),
                SelectedIndex = match is null ? 0 : _columns.ToList().IndexOf(match) + 1,
                Width = 240,
            };
            var index = i;
            target.SelectionChanged += (_, _) =>
            {
                var selected = target.SelectedIndex;
                var name = selected <= 0 ? null : _columns[selected - 1].Name;
                _map.RemoveAll(column => column.SourceIndex == index);
                _map.Add(new ImportColumn(index, name));
                RefreshPreview();
            };

            _map.RemoveAll(column => column.SourceIndex == i);
            _map.Add(new ImportColumn(i, match?.Name));
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Text = _headers[i],
                        Width = 200,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = Palette.Text,
                    },
                    new TextBlock { Text = "→", Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center },
                    target,
                    new TextBlock
                    {
                        Text = _columns.Any(c => c.Name.Equals(_headers[i], StringComparison.OrdinalIgnoreCase))
                            ? string.Empty
                            : "未匹配，默认跳过",
                        FontSize = 11,
                        Foreground = Palette.Muted,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
            _mapping.Children.Add(row);
        }

        var unmapped = _columns
            .Where(c => !c.Nullable && !c.IsIdentity && !_map.Any(m => string.Equals(m.TargetColumn, c.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(static c => c.Name)
            .ToArray();
        if (unmapped.Length > 0)
        {
            _mapping.Children.Add(new TextBlock
            {
                Text = "目标列未映射且不允许为空：" + string.Join("、", unmapped) + "；写入会按错误策略报行",
                FontSize = 11,
                Foreground = Palette.Error,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        _run.IsEnabled = true;
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var path = _path.Text;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            var preview = DataImporter.Preview(path, CurrentEncoding, _map, _columns, 100);
            var builder = new StringBuilder();
            foreach (var (row, error) in preview)
            {
                builder.Append(row.Number.ToString().PadLeft(4)).Append("  ");
                builder.Append(string.Join(" | ", row.Values.Select(static v => v ?? "NULL")));
                if (error is not null)
                {
                    builder.Append("   ✗ ").Append(error);
                }

                builder.Append('\n');
            }

            _preview.Text = builder.ToString();
            var failures = preview.Count(p => p.Error is not null);
            _status.Text = "预览 " + preview.Count + " 行，转换失败 " + failures + " 行";
        }
        catch (Exception ex)
        {
            Fail("预览失败：" + ex.Message);
        }
    }

    private async Task RunAsync()
    {
        var path = _path.Text;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Fail("先选一个存在的文件");
            return;
        }

        var policy = _policy.SelectedIndex switch
        {
            0 => ImportPolicy.Abort,
            2 => ImportPolicy.SingleTransaction,
            _ => ImportPolicy.SkipAndRecord,
        };
        var encoding = CurrentEncoding;
        var options = new ImportOptions(_container, _table, _map.ToArray(), policy, encoding);

        _running = new CancellationTokenSource();
        _run.IsEnabled = false;
        _cancel.IsEnabled = true;
        _progress.Value = 0;
        _error.IsVisible = false;
        var progress = new Progress<long>(committed =>
        {
            _status.Text = "已提交 " + committed + " 行";
            _progress.Value = Math.Min(100, committed % 100);
        });

        try
        {
            var report = await Task.Run(() => DataImporter.RunAsync(
                _session,
                _providerId,
                path,
                encoding,
                options,
                _columns,
                progress,
                _running.Token));

            var summary = "成功 " + report.Succeeded + " 行，跳过 " + report.Skipped + " 行，失败 " + report.Failed + " 行"
                          + (report.Cancelled ? "（已取消）" : string.Empty);
            _status.Text = summary;
            _progress.Value = 100;
            if (report.Failures.Count > 0)
            {
                var builder = new StringBuilder(summary + "\n");
                foreach (var failure in report.Failures.Take(20))
                {
                    builder.Append("行 ").Append(failure.RowNumber).Append("：").Append(failure.Message).Append('\n');
                }

                _preview.Text = builder.ToString();
            }
        }
        catch (ProviderException ex)
        {
            Fail(ex.Message);
        }
        catch (Exception ex)
        {
            Fail(ex.GetType().Name + "：" + ex.Message);
        }
        finally
        {
            _running.Dispose();
            _running = null;
            _run.IsEnabled = true;
            _cancel.IsEnabled = false;
        }
    }

    private void Fail(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        _status.Text = string.Empty;
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = Palette.Muted,
        Margin = new Thickness(0, 6, 0, 0),
    };

    private static Control Field(string label, Control field, double width)
    {
        field.Width = width;
        return new StackPanel
        {
            Spacing = 4,
            Children = { new TextBlock { Text = label, FontSize = 12, Foreground = Palette.Muted }, field },
        };
    }
}


