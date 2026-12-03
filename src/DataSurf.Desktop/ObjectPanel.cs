using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop;

/// <summary>
/// 右侧对象详情。选中左树里的表或视图时出现，两个页签：
/// 列（名称 / 类型 / 主键 / 可空）与 DDL（视图取服务器原文，表由 provider 汇总）。
/// 宽度固定 260，和左栏一样是"看"而不是"改"的地方。
/// </summary>
internal sealed class ObjectPanel : Border
{
    private readonly TextBlock _title = new();
    private readonly TextBlock _subtitle = new();
    private readonly StackPanel _columns = new() { Spacing = 0 };
    private readonly TextBox _ddl = new();
    private readonly ScrollViewer _columnScroll;
    private readonly ScrollViewer _ddlScroll;
    private readonly TextBlock _columnTab = new() { Text = "列", FontSize = 12 };
    private readonly TextBlock _ddlTab = new() { Text = "DDL", FontSize = 12 };
    private readonly Border _columnTabHost;
    private readonly Border _ddlTabHost;
    private IDbSession? _session;
    private string _container = string.Empty;
    private string _name = string.Empty;
    private string _kind = "table";

    public ObjectPanel()
    {
        Width = 300;
        IsVisible = false;
        Background = Palette.Surface;
        BorderBrush = Palette.Border;
        BorderThickness = new Thickness(1, 0, 0, 0);

        _title.FontSize = 13;
        _title.FontWeight = FontWeight.SemiBold;
        _title.Foreground = Palette.TextStrong;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;

        _subtitle.FontSize = 11;
        _subtitle.Foreground = Palette.Faint;
        _subtitle.Margin = new Thickness(0, 1, 0, 0);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, _subtitle } };

        var close = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("close", 14, Palette.Muted),
            VerticalAlignment = VerticalAlignment.Center,
        };
        close.Click += (_, _) => Hide();

        var header = new DockPanel
        {
            Height = 40,
            Margin = new Thickness(12, 0, 6, 0),
            LastChildFill = false,
        };
        header.Children.Add(text);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);

        _columnTabHost = Tab(_columnTab, () => ShowTab(columns: true));
        _ddlTabHost = Tab(_ddlTab, () => ShowTab(columns: false));

        var tabs = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Height = 28,
            Background = Palette.SurfaceAlt,
            Children = { _columnTabHost, _ddlTabHost },
        };

        _columns.Margin = new Thickness(0, 4, 0, 8);
        _columnScroll = new ScrollViewer { Content = _columns, Padding = new Thickness(0) };

        _ddl.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _ddl.FontSize = 12;
        _ddl.Foreground = Palette.Code;
        _ddl.Background = Palette.Background;
        _ddl.BorderThickness = new Thickness(0);
        _ddl.IsReadOnly = true;
        _ddl.AcceptsReturn = true;
        _ddl.TextWrapping = TextWrapping.NoWrap;
        _ddl.Margin = new Thickness(8, 6);
        _ddlScroll = new ScrollViewer
        {
            Content = _ddl,
            IsVisible = false,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        var body = new Panel { Children = { _columnScroll, _ddlScroll } };

        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        DockPanel.SetDock(tabs, Dock.Top);
        root.Children.Add(tabs);
        root.Children.Add(body);

        Child = root;
        ShowTab(columns: true);
    }

    /// <summary>面板自己关掉时通知外壳，让菜单里的勾选状态跟着复位。</summary>
    public event Action? Closed;

    public void Hide()
    {
        IsVisible = false;
        Closed?.Invoke();
    }

    public async Task ShowAsync(IDbSession session, string container, string name, string kind)
    {
        _session = session;
        _container = container;
        _name = name;
        _kind = kind;

        _title.Text = name;
        _subtitle.Text = (string.IsNullOrEmpty(container) ? string.Empty : container + " · ")
            + (kind.Equals("view", StringComparison.OrdinalIgnoreCase) ? "视图" : "表");
        _columns.Children.Clear();
        _ddl.Text = string.Empty;
        IsVisible = true;
        ShowTab(columns: true);

        SetStatus("读取列定义…");
        try
        {
            var columns = await session.GetColumnsAsync(container, name, CancellationToken.None);
            if (_name != name)
            {
                return;
            }

            _subtitle.Text = (string.IsNullOrEmpty(container) ? string.Empty : container + " · ")
                + (kind.Equals("view", StringComparison.OrdinalIgnoreCase) ? "视图" : "表")
                + " · " + columns.Count + " 列";

            foreach (var column in columns)
            {
                _columns.Children.Add(ColumnRow(column));
            }

            if (columns.Count == 0)
            {
                _columns.Children.Add(new TextBlock
                {
                    Text = "没有可读的列",
                    FontSize = 12,
                    Foreground = Palette.Faint,
                    Margin = new Thickness(12, 6),
                });
            }
        }
        catch (ProviderException ex)
        {
            _columns.Children.Add(new TextBlock
            {
                Text = ex.Message,
                FontSize = 12,
                Foreground = Palette.Error,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 6),
            });
        }
    }

    public async Task ShowDdlAsync()
    {
        if (_session is null)
        {
            return;
        }

        ShowTab(columns: false);
        if (!string.IsNullOrWhiteSpace(_ddl.Text))
        {
            return;
        }

        _ddl.Text = "-- 读取中…";
        try
        {
            var definition = await _session.GetObjectDefinitionAsync(_container, _name, CancellationToken.None);
            _ddl.Text = string.IsNullOrWhiteSpace(definition)
                ? "-- " + _kind + " " + _name + " 没有可读的定义"
                : definition;
        }
        catch (ProviderException ex)
        {
            _ddl.Text = "-- " + ex.Message;
        }
    }

    private void SetStatus(string message) => _subtitle.Text = message;

    private void ShowTab(bool columns)
    {
        _columnScroll.IsVisible = columns;
        _ddlScroll.IsVisible = !columns;
        Paint(_columnTab, _columnTabHost, columns);
        Paint(_ddlTab, _ddlTabHost, !columns);

        if (!columns)
        {
            _ = ShowDdlAsync();
        }

        static void Paint(TextBlock label, Border host, bool selected)
        {
            label.Foreground = selected ? Palette.TextStrong : Palette.Muted;
            host.Background = selected ? Palette.Surface : Brushes.Transparent;
            host.BorderThickness = new Thickness(0, 0, 0, selected ? 2 : 0);
            host.BorderBrush = Palette.Accent;
        }
    }

    private Border Tab(TextBlock label, Action onClick)
    {
        var host = new Border
        {
            Padding = new Thickness(12, 6),
            Child = label,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        host.PointerPressed += (_, _) => onClick();
        return host;
    }

    /// <summary>
    /// 一行一列：名字在左（主键带一枚 PK 角标），类型贴右。
    /// 类型用等宽字，长度不一时右边仍是一条直线。
    /// </summary>
    private static Control ColumnRow(ColumnInfo column)
    {
        var name = new TextBlock
        {
            Text = column.Name,
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 120,
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { name },
        };

        if (column.IsPrimaryKey)
        {
            left.Children.Add(new Border
            {
                Background = Palette.AccentSoft,
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(3, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "PK",
                    FontSize = 9,
                    Foreground = new SolidColorBrush(Color.Parse("#8FB4FF")),
                },
            });
        }

        if (!column.Nullable)
        {
            left.Children.Add(new TextBlock
            {
                Text = "NOT NULL",
                FontSize = 9,
                Foreground = Palette.Faint,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var type = new TextBlock
        {
            Text = column.TypeName.ToLowerInvariant(),
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 11,
            Foreground = Palette.Muted,
            MaxWidth = 180,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
        };

        var row = new DockPanel
        {
            Height = 24,
            Margin = new Thickness(12, 0, 10, 0),
            LastChildFill = true,
            Children = { left },
        };
        DockPanel.SetDock(type, Dock.Right);
        row.Children.Insert(0, type);
        return row;
    }
}
