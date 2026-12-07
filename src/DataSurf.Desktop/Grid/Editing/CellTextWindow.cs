using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace DataSurf.Desktop.Grid.Editing;

/// <summary>
/// 单元格最大化查看器：长文本按窗口宽度换行；条目面板随布局方向真停靠到底部或右侧。
/// 可切到 SQL 表达式编辑模式，确认后把表达式写回当前格；语言标记决定格式化口径。
/// </summary>
internal sealed class CellTextWindow : Window
{
    private readonly string _text;
    private readonly TextBox _body;
    private readonly ResultGridView? _grid;
    private readonly CellMaximizedBar? _bar;
    private readonly Border _recordHost;
    private readonly ListBox _recordList;
    private readonly ToggleButton _expressionMode;
    private bool _expressionActive;

    private CellTextWindow(string column, int row, string text, Window owner, ResultGridView? grid)
    {
        _text = text;
        _grid = grid;
        _ = row;
        Title = "单元格 · " + column;
        Width = 760;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _body = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Background = Palette.Surface,
            Foreground = Palette.Text,
            Margin = new Thickness(12),
        };

        _recordList = new ListBox
        {
            Background = Brushes.Transparent,
            SelectionMode = SelectionMode.Single,
            Margin = new Thickness(8, 4, 8, 8),
        };
        _recordList.SelectionChanged += OnRecordSelected;
        _recordHost = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = _recordList,
        };

        var wrap = new ToggleButton { Content = "自动换行", IsChecked = true };
        wrap.IsCheckedChanged += (_, _) =>
            _body.TextWrapping = wrap.IsChecked == true ? TextWrapping.Wrap : TextWrapping.NoWrap;

        var format = new Button { Content = "格式化" };
        format.IsEnabled = TryFormat(text, out _);
        format.Click += (_, _) =>
        {
            if (TryFormat(_body.Text ?? _text, out var formatted))
            {
                _body.Text = formatted;
            }
        };

        _expressionMode = new ToggleButton { Content = "SQL 表达式" };
        _expressionMode.IsCheckedChanged += (_, _) => ToggleExpressionMode();

        var copy = new Button { Content = "复制" };
        copy.Click += async (_, _) => await ClipboardText.SetAsync(this, _body.Text ?? _text);

        var close = new Button { Content = "关闭", IsCancel = true };
        close.Click += (_, _) => CloseViewer();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 0, 12, 12),
            Children = { wrap, format, _expressionMode },
        };

        if (owner is ShellWindow shell)
        {
            var editor = new Button { Content = "在编辑器中打开" };
            editor.Click += (_, _) =>
            {
                shell.ShowCellTextInEditor(_body.Text ?? _text);
                CloseViewer();
            };
            actions.Children.Add(editor);
        }

        actions.Children.Add(copy);
        actions.Children.Add(close);

        _bar = BuildBar();
        var root = new DockPanel();
        if (_bar is not null)
        {
            DockPanel.SetDock(_bar, Dock.Top);
            root.Children.Add(_bar);
        }

        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(_recordHost);
        root.Children.Add(_body);
        Content = root;

        Relayout();
        RefreshRecordList();

        if (_grid is not null)
        {
            _grid.MaximizedLayoutChanged += OnLayoutChanged;
        }

        Opened += (_, _) => RestoreScroll();
        Closed += (_, _) =>
        {
            SaveScroll();
            MaximizedViewState.IsOpen = false;
            if (_grid is not null)
            {
                _grid.MaximizedLayoutChanged -= OnLayoutChanged;
            }
        };
        MaximizedViewState.IsOpen = true;

        KeyDown += OnKeyDown;
    }

    private CellMaximizedBar? BuildBar()
    {
        if (_grid is null)
        {
            return null;
        }

        var bar = new CellMaximizedBar
        {
            PositionText = "第 " + _grid.CurrentRowNumber + " 行 / 共 " + _grid.TotalRowCount + " 行",
            HideDeletedRows = _grid.HideDeletedRows,
            HorizontalLayout = _grid.HorizontalLayout,
        };
        bar.Previous += () => { _grid.GoToPreviousRow(); RefreshPosition(); };
        bar.Next += () => { _grid.GoToNextRow(); RefreshPosition(); };
        bar.First += () => { _grid.GoToFirstRow(); RefreshPosition(); };
        bar.Last += () => { _grid.GoToLastRow(); RefreshPosition(); };
        bar.ToggleLayout += () => { _grid.ToggleRecordLayout(); bar.HorizontalLayout = _grid.HorizontalLayout; };
        bar.HideDeletedToggled += _ => _grid.ToggleHideDeletedRows();
        bar.CloseRequested += CloseViewer;
        return bar;
    }

    private void OnLayoutChanged(bool horizontal) => Relayout();

    private void Relayout()
    {
        var horizontal = _grid?.HorizontalLayout ?? true;
        DockPanel.SetDock(_recordHost, horizontal ? Dock.Bottom : Dock.Right);
        _recordHost.Height = horizontal ? 180 : double.NaN;
        _recordHost.Width = horizontal ? double.NaN : 260;
        if (_bar is not null)
        {
            _bar.HorizontalLayout = horizontal;
        }
    }

    private void RefreshRecordList()
    {
        if (_grid is null)
        {
            return;
        }

        var values = _grid.CurrentRowValues();
        _recordList.ItemsSource = values.Select(static pair => pair.Column + " = " + pair.Value).ToArray();
    }

    private void OnRecordSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_grid is null || _recordList.SelectedIndex < 0)
        {
            return;
        }

        _grid.SelectCell(_recordList.SelectedIndex, _grid.CurrentOutputColumn < 0 ? 0 : _grid.CurrentOutputColumn);
        RefreshPosition();
    }

    private void RefreshPosition()
    {
        if (_bar is not null && _grid is not null)
        {
            _bar.PositionText = "第 " + _grid.CurrentRowNumber + " 行 / 共 " + _grid.TotalRowCount + " 行";
        }
    }

    private void ToggleExpressionMode()
    {
        _expressionActive = _expressionMode.IsChecked == true;
        _body.IsReadOnly = !_expressionActive;
        if (_grid is not null)
        {
            _grid.ToggleExpressionMode();
        }

        if (_expressionActive)
        {
            _body.Focus();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_grid is null)
        {
            return;
        }

        if (e.Key == Key.Left && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            _grid.GoToPreviousRow();
            RefreshPosition();
        }
        else if (e.Key == Key.Right && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            _grid.GoToNextRow();
            RefreshPosition();
        }
        else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            // Ctrl+Enter 提交：表达式模式下把内容写回当前格；Esc 只关闭不写回。
            e.Handled = true;
            CloseViewer();
        }
        else if (e.Key == Key.Escape)
        {
            CloseViewer();
        }
    }

    private void CloseViewer()
    {
        if (_expressionActive && _grid is not null && !string.IsNullOrWhiteSpace(_body.Text))
        {
            var row = _grid.SelectedRowIndex;
            var column = _grid.CurrentOutputColumn;
            if (row >= 0 && column >= 0)
            {
                _grid.SetCellValue(row, column, SqlExpressionCellValue.Custom(_body.Text));
            }
        }

        Close();
    }

    private ScrollViewer? BodyScroll() =>
        _body.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    private void SaveScroll()
    {
        var scroll = BodyScroll();
        if (scroll is not null)
        {
            MaximizedViewState.ScrollOffset = scroll.Offset.Y;
        }
    }

    private void RestoreScroll()
    {
        var scroll = BodyScroll();
        if (scroll is not null && MaximizedViewState.ScrollOffset > 0)
        {
            scroll.Offset = new Vector(0, MaximizedViewState.ScrollOffset);
        }
    }

    /// <summary>只处理 JSON 与 XML；其他文本原样返回并判为不可格式化。</summary>
    internal static bool TryFormat(string text, out string formatted)
    {
        formatted = text;
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        try
        {
            if (trimmed[0] is '{' or '[')
            {
                var node = JsonNode.Parse(trimmed);
                if (node is null)
                {
                    return false;
                }

                formatted = node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                return true;
            }

            if (trimmed[0] == '<' && trimmed.Contains("</", StringComparison.Ordinal))
            {
                formatted = XDocument.Parse(trimmed, LoadOptions.None).ToString();
                return true;
            }
        }
        catch (JsonException)
        {
            return false;
        }
        catch (System.Xml.XmlException)
        {
            return false;
        }

        return false;
    }

    /// <summary>自检：回读表达式模式与条目面板停靠方向。</summary>
    internal string DebugState() =>
        "expression=" + (_expressionActive ? 1 : 0)
        + " layout=" + (_grid?.HorizontalLayout == true ? "bottom" : "right");

    /// <summary>自检：回读查看器承载的完整单元格文本（未截断）。</summary>
    internal string TextForTest => _text;

    public static void ShowFor(string column, int row, string text, Window owner, ResultGridView? grid = null) =>
        Create(column, row, text, owner, grid).Show(owner);

    /// <summary>工厂：返回窗口实例，便于外壳跟踪并在“关闭最大化查看器”动作里关掉它。</summary>
    internal static CellTextWindow Create(
        string column,
        int row,
        string text,
        Window owner,
        ResultGridView? grid = null) =>
        new(column, row, text, owner, grid);
}
