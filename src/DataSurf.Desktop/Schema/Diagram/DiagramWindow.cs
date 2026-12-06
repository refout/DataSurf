using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DataSurf.Abstractions;
using DataSurf.Core.Diagram;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Schema.Diagram;
/// <summary>
/// 数据库图表：一张 schema 内的表按网格摆开，外键画成连线。
/// 只读，点表头打开对应表的数据页。
/// </summary>
internal sealed class DiagramWindow : Window
{
    private const int MaxTables = 60;

    private readonly IDbSession _session;
    private readonly string _container;
    private readonly UiSettings _settings;
    private readonly Canvas _canvas = new();
    private readonly LayoutTransformControl _zoomHost = new();
    private readonly TextBlock _summary = new();
    private readonly ScrollViewer _scroll;
    private double _zoom = 1.0;

    public DiagramWindow(IDbSession session, string container, UiSettings settings)
    {
        _session = session;
        _container = string.IsNullOrEmpty(container) ? "public" : container;
        _settings = settings;

        Title = "数据库图表 · " + _container;
        Width = 1120;
        Height = 760;
        MinWidth = 640;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _summary.FontSize = 12;
        _summary.Foreground = Palette.Muted;
        _summary.VerticalAlignment = VerticalAlignment.Center;

        // 用普通按钮而不是 ToggleButton：勾选态会吃 FluentAvalonia 的系统强调色
        var showColumns = new Button
        {
            Content = _settings.DiagramShowsColumns ? "隐藏列" : "显示列",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        showColumns.Click += async (_, _) =>
        {
            _settings.DiagramShowsColumns = !_settings.DiagramShowsColumns;
            _settings.Save();
            showColumns.Content = _settings.DiagramShowsColumns ? "隐藏列" : "显示列";
            await LoadAsync();
        };

        var refresh = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("arrow-clockwise", Tokens.Icon, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(refresh, "重新读取结构");
        refresh.Click += async (_, _) => await LoadAsync();

        var toolbar = new DockPanel
        {
            Margin = new Thickness(12, 8, 12, 8),
            LastChildFill = false,
        };
        DockPanel.SetDock(_summary, Dock.Left);
        toolbar.Children.Add(_summary);

        var zoom100 = ZoomButton("100%", 1.0);
        var zoom150 = ZoomButton("150%", 1.5);
        var zoom200 = ZoomButton("200%", 2.0);
        var zoomGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children = { zoom100, zoom150, zoom200 },
        };

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { zoomGroup, showColumns, refresh },
        };
        DockPanel.SetDock(right, Dock.Right);
        toolbar.Children.Add(right);

        _canvas.Background = Palette.Background;
        _zoomHost.Child = _canvas;
        ApplyZoom();

        _scroll = new ScrollViewer
        {
            Content = _zoomHost,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = Palette.Background,
        };

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(toolbar, Dock.Top);
        body.Children.Add(toolbar);
        body.Children.Add(_scroll);
        Content = body;

        Opened += async (_, _) => await LoadAsync();
    }

    /// <summary>点表头：打开这张表。</summary>
    public event Action<string, string>? TableActivated;

    /// <summary>供自检读的当前图像摘要。</summary>
    internal ErDiagram? Current { get; private set; }

    private async Task LoadAsync()
    {
        _summary.Text = "读取结构…";
        try
        {
            var objects = await _session.GetObjectsAsync(_container, CancellationToken.None);
            var sources = new List<ErLayout.TableSource>();
            foreach (var item in objects.Where(static o => o.Kind is "table" or "view").Take(MaxTables))
            {
                var columns = await _session.GetColumnsAsync(_container, item.Name, CancellationToken.None);
                var keys = await _session.GetForeignKeysAsync(_container, item.Name, CancellationToken.None);
                sources.Add(new ErLayout.TableSource(_container, item.Name, columns, keys));
            }

            var diagram = ErLayout.Build(sources, _settings.DiagramShowsColumns);
            Current = diagram;
            Render(diagram);
            _summary.Text = diagram.Tables.Count + " 张表 · " + diagram.Edges.Count + " 条外键"
                            + (objects.Count > MaxTables ? " · 只画前 " + MaxTables + " 张" : string.Empty);
        }
        catch (ProviderException ex)
        {
            _summary.Text = ex.Message;
        }
    }

    private void Render(ErDiagram diagram)
    {
        _canvas.Children.Clear();
        _canvas.Width = diagram.Width;
        _canvas.Height = diagram.Height;

        var positions = new Dictionary<string, ErTable>(StringComparer.Ordinal);
        foreach (var table in diagram.Tables)
        {
            positions[table.Name] = table;
        }

        foreach (var edge in diagram.Edges)
        {
            if (positions.TryGetValue(edge.FromTable, out var from)
                && positions.TryGetValue(edge.ToTable, out var to))
            {
                _canvas.Children.Add(EdgePath(from, edge.FromColumn, to, edge.ToColumn));
            }
        }

        foreach (var table in diagram.Tables)
        {
            _canvas.Children.Add(TableBox(table));
        }
    }

    /// <summary>列在表里的纵向中心；不显示列时退回表头中心。</summary>
    private static double ColumnCenter(ErTable table, string column)
    {
        var index = -1;
        for (var i = 0; i < table.Columns.Count; i++)
        {
            if (table.Columns[i].Name.Equals(column, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0 || table.Height <= ErLayout.HeaderHeight)
        {
            return table.Y + ErLayout.HeaderHeight / 2;
        }

        return table.Y + ErLayout.HeaderHeight + index * ErLayout.RowHeight + ErLayout.RowHeight / 2;
    }

    /// <summary>外键连线：从本表一侧出发，弯到目标表一侧，末端一个小三角。</summary>
    private static Control EdgePath(ErTable from, string fromColumn, ErTable to, string toColumn)
    {
        var toRight = to.X + to.Width / 2 >= from.X + from.Width / 2;
        var x1 = toRight ? from.X + from.Width : from.X;
        var y1 = ColumnCenter(from, fromColumn);
        var x2 = toRight ? to.X : to.X + to.Width;
        var y2 = ColumnCenter(to, toColumn);

        var bend = Math.Max(28, Math.Abs(x2 - x1) / 2);
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(x1, y1), isFilled: false);
            context.CubicBezierTo(
                new Point(x1 + (toRight ? bend : -bend), y1),
                new Point(x2 + (toRight ? -bend : bend), y2),
                new Point(x2, y2));
            context.EndFigure(isClosed: false);
        }

        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = geometry,
            Stroke = Palette.Border,
            StrokeThickness = 1.2,
            IsHitTestVisible = false,
        };

        var arrow = new Polygon
        {
            Points = toRight
                ? new Points { new Point(x2, y2), new Point(x2 - 7, y2 - 4), new Point(x2 - 7, y2 + 4) }
                : new Points { new Point(x2, y2), new Point(x2 + 7, y2 - 4), new Point(x2 + 7, y2 + 4) },
            Fill = Palette.Muted,
            IsHitTestVisible = false,
        };

        return new Canvas { Children = { path, arrow } };
    }

    private Control TableBox(ErTable table)
    {
        var title = new TextBlock
        {
            Text = table.Name,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var header = new Border
        {
            Height = ErLayout.HeaderHeight,
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = title,
        };
        header.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(header).Properties.IsLeftButtonPressed)
            {
                TableActivated?.Invoke(table.Schema, table.Name);
            }
        };

        var content = new StackPanel { Children = { header } };
        for (var i = 0; i < table.Columns.Count && i < ErLayout.MaxVisibleColumns; i++)
        {
            content.Children.Add(ColumnRow(table, table.Columns[i]));
        }

        if (table.Columns.Count > ErLayout.MaxVisibleColumns)
        {
            content.Children.Add(new TextBlock
            {
                Text = "还有 " + (table.Columns.Count - ErLayout.MaxVisibleColumns) + " 列",
                FontSize = 11,
                Foreground = Palette.Faint,
                Height = ErLayout.RowHeight,
                Margin = new Thickness(10, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var box = new Border
        {
            Width = table.Width,
            Height = table.Height,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Child = content,
        };

        Canvas.SetLeft(box, table.X);
        Canvas.SetTop(box, table.Y);
        return box;
    }

    private static Control ColumnRow(ErTable table, ColumnInfo column)
    {
        var isForeign = table.ForeignKeys.Any(fk => fk.Column.Equals(column.Name, StringComparison.OrdinalIgnoreCase));
        var marks = new List<string>();
        if (column.IsPrimaryKey)
        {
            marks.Add("PK");
        }

        if (isForeign)
        {
            marks.Add("FK");
        }

        var name = new TextBlock
        {
            Text = column.Name,
            FontSize = 11,
            Foreground = column.IsPrimaryKey ? Palette.TextStrong : Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var type = new TextBlock
        {
            Text = marks.Count > 0 ? column.TypeName + " · " + string.Join(" · ", marks) : column.TypeName,
            FontSize = 10,
            Foreground = isForeign ? Palette.Accent : Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var row = new DockPanel
        {
            Height = ErLayout.RowHeight,
            Margin = new Thickness(10, 0),
            LastChildFill = true,
        };
        DockPanel.SetDock(name, Dock.Left);
        name.Width = 118;
        row.Children.Add(name);
        row.Children.Add(type);
        return row;
    }

    private Button ZoomButton(string label, double zoom)
    {
        var button = new Button
        {
            Content = label,
            MinWidth = 56,
            MinHeight = 28,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        button.Click += (_, _) =>
        {
            _zoom = zoom;
            ApplyZoom();
        };
        return button;
    }

    private void ApplyZoom() => _zoomHost.LayoutTransform = new ScaleTransform(_zoom, _zoom);

    /// <summary>自检 / 导出：按指定缩放离屏渲染 ER 图，高 DPI 位图避免放大发糊。</summary>
    internal async Task<string> CaptureDiagramAsync(string path, double zoom)
    {
        for (var i = 0; i < 40 && Current is null; i++)
        {
            await Task.Delay(150);
        }

        _zoom = zoom;
        ApplyZoom();
        await Task.Delay(150);

        var diagram = Current;
        if (diagram is null)
        {
            return "ER_TABLES=0 ER_EDGES=0 zoom=" + zoom;
        }

        var width = (int)Math.Max(320, diagram.Width * zoom);
        var height = (int)Math.Max(240, diagram.Height * zoom);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96 * zoom, 96 * zoom));
        bitmap.Render(_zoomHost);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        return "ER_TABLES=" + diagram.Tables.Count + " ER_EDGES=" + diagram.Edges.Count + " zoom=" + zoom;
    }

    /// <summary>自检：把当前图像渲成 PNG，并打出统计。</summary>
    internal async Task<string> CaptureForTestAsync(string path)
    {
        // 结构是异步拉的，冷启动时 600ms 可能还没回来；等 Current 落地再截图
        for (var i = 0; i < 40 && Current is null; i++)
        {
            await Task.Delay(150);
        }

        var width = (int)Math.Max(Bounds.Width, 320);
        var height = (int)Math.Max(Bounds.Height, 240);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        bitmap.Render(this);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        return "ER_TABLES=" + (Current?.Tables.Count ?? 0) + " ER_EDGES=" + (Current?.Edges.Count ?? 0);
    }
}
