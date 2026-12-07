using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Core.Console;

namespace DataSurf.Desktop.Schema.Ddl;
/// <summary>
/// 执行计划页：消费 Core 归一后的 <see cref="PlanParseResult"/> 树，跨方言显示节点操作、对象、
/// 代价、行数、实际耗时与代价占比条；原始文本留一个切页。支持展开收起、复制子树、导出 JSON / 文本。
/// </summary>
internal sealed class PlanView : UserControl
{
    private readonly TreeView _tree = new()
    {
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(6, 4),
    };

    private readonly SelectableTextBlock _raw = new()
    {
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        FontSize = 12,
        Foreground = Palette.Code,
        Margin = new Thickness(10, 6),
        TextWrapping = TextWrapping.NoWrap,
    };

    private readonly ScrollViewer _treeScroll = new();
    private readonly ScrollViewer _rawScroll = new();
    private readonly Button _treeButton;
    private readonly Button _rawButton;
    private readonly Button _expandButton;
    private readonly Button _collapseButton;
    private readonly Button _copyButton;
    private readonly Button _saveButton;
    private readonly TextBlock _hint = new()
    {
        FontSize = 11,
        Foreground = Palette.Muted,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(10, 0, 0, 0),
    };
    private readonly Panel _legend = new()
    {
        Margin = new Thickness(10, 4, 10, 6),
    };

    private PlanParseResult? _result;
    private bool _hasTree;

    public PlanView()
    {
        _treeButton = ModeButton("树形", () => SetMode(tree: true));
        _rawButton = ModeButton("原始", () => SetMode(tree: false));
        _expandButton = PlanIconButton("expand-all", "全部展开", () =>
        {
            SetExpanded(true);
            return Task.CompletedTask;
        });
        _collapseButton = PlanIconButton("collapse-all", "全部收起", () =>
        {
            SetExpanded(false);
            return Task.CompletedTask;
        });
        _copyButton = PlanIconButton("copy", "复制所选子树（未选则整棵）", CopyAsync);
        _saveButton = PlanIconButton("download", "导出计划（JSON / 文本）", SaveAsync);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _hint, _expandButton, _collapseButton, _copyButton, _saveButton },
        };
        var modes = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Children = { _treeButton, _rawButton },
        };

        var toolbar = new DockPanel
        {
            Background = Palette.SurfaceAlt,
            LastChildFill = false,
            Children = { actions, modes },
        };
        DockPanel.SetDock(actions, Dock.Left);
        DockPanel.SetDock(modes, Dock.Right);
        var toolbarHost = new Border
        {
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = toolbar,
        };

        _treeScroll.Content = _tree;
        _rawScroll.Content = _raw;

        var body = new Panel { Children = { _treeScroll, _rawScroll } };
        var grid = new AvaloniaGrid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Children = { toolbarHost, body, _legend },
        };
        AvaloniaGrid.SetRow(toolbarHost, 0);
        AvaloniaGrid.SetRow(body, 1);
        AvaloniaGrid.SetRow(_legend, 2);
        Content = grid;
        BuildLegend();
        SetMode(tree: true);
    }

    /// <summary>解析出的节点总数（自检回读）。</summary>
    internal int NodeCount => _result?.NodeCount ?? 0;

    /// <summary>解析备注（含降级原因，自检回读）。</summary>
    internal string? LastNote => _result?.Note;

    /// <summary>代价图例是否可见（自检回读）。</summary>
    internal bool LegendVisibleForTest => _legend.IsVisible;

    /// <summary>显示一次跨方言计划；解析失败时退回原始文本并在备注里写明原因。</summary>
    public void Show(PlanParseResult result, string rawText)
    {
        _result = result;
        _raw.Text = rawText;
        _tree.Items.Clear();
        _hasTree = false;

        if (result.Parsed && result.Root is not null)
        {
            _tree.Items.Add(BuildItem(result.Root, result.Root));
            _hasTree = true;
        }

        _treeButton.IsEnabled = _hasTree;
        _expandButton.IsEnabled = _hasTree;
        _collapseButton.IsEnabled = _hasTree;
        _copyButton.IsEnabled = _raw.Text.Length > 0;
        _saveButton.IsEnabled = _raw.Text.Length > 0;
        _hint.Text = _hasTree ? string.Empty : "文本计划";
        SetMode(tree: _hasTree);
    }

    /// <summary>解析失败或未生成计划时，只显示备注原文，不建树。</summary>
    public void ShowNote(string note)
    {
        _result = null;
        _raw.Text = note;
        _tree.Items.Clear();
        _hasTree = false;
        _treeButton.IsEnabled = false;
        _expandButton.IsEnabled = false;
        _collapseButton.IsEnabled = false;
        _copyButton.IsEnabled = note.Length > 0;
        _saveButton.IsEnabled = note.Length > 0;
        _hint.Text = "文本计划";
        SetMode(tree: false);
    }

    private void SetExpanded(bool expanded)
    {
        foreach (var item in _tree.Items.OfType<TreeViewItem>())
        {
            Expand(item, expanded);
        }
    }

    private static void Expand(TreeViewItem item, bool expanded)
    {
        item.IsExpanded = expanded;
        foreach (var child in item.Items.OfType<TreeViewItem>())
        {
            Expand(child, expanded);
        }
    }

    private Task CopyAsync()
    {
        var selected = _tree.SelectedItem as TreeViewItem;
        if (selected?.Tag is PlanNode node && _result?.Root is { } root)
        {
            return ClipboardText.SetAsync(this, PlanMetrics.ToText(node));
        }

        return ClipboardText.SetAsync(this, _raw.Text ?? string.Empty);
    }

    private async Task SaveAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null)
        {
            return;
        }

        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "保存执行计划",
            SuggestedFileName = "plan",
            DefaultExtension = "json",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } },
                new FilePickerFileType("文本") { Patterns = new[] { "*.txt" } },
            },
        });
        if (file is null)
        {
            return;
        }

        var text = file.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? ToJson()
            : _raw.Text ?? string.Empty;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        await writer.WriteAsync(text);
    }

    private string ToJson()
    {
        if (_result?.Root is not { } root)
        {
            return _raw.Text ?? string.Empty;
        }

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            WriteNode(writer, root);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteNode(Utf8JsonWriter writer, PlanNode node)
    {
        writer.WriteStartObject();
        writer.WriteString("operation", node.Operation);
        if (node.Object is not null)
        {
            writer.WriteString("object", node.Object);
        }

        WriteNumber(writer, "estimatedRows", node.EstimatedRows);
        WriteNumber(writer, "actualRows", node.ActualRows);
        WriteNumber(writer, "cost", node.Cost);
        WriteNumber(writer, "actualTimeMs", node.ActualTimeMs);
        writer.WriteStartArray("children");
        foreach (var child in node.Children)
        {
            WriteNode(writer, child);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteNumber(Utf8JsonWriter writer, string name, double? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(name, number);
        }
    }

    private static Button PlanIconButton(string icon, string tip, Func<Task> click)
    {
        var button = new Button
        {
            Content = Icons.View(icon, 13, Palette.Muted),
            Padding = new Thickness(5, 2),
            MinHeight = 22,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        ToolTip.SetTip(button, tip);
        button.Click += async (_, _) => await click();
        return button;
    }

    /// <summary>清空计划原文、解析树与相关按钮状态。</summary>
    public void Clear()
    {
        _result = null;
        _raw.Text = string.Empty;
        _tree.Items.Clear();
        _hasTree = false;
        _treeButton.IsEnabled = false;
        _expandButton.IsEnabled = false;
        _collapseButton.IsEnabled = false;
        _copyButton.IsEnabled = false;
        _saveButton.IsEnabled = false;
    }

    private void SetMode(bool tree)
    {
        var showingTree = tree && _hasTree;
        _treeScroll.IsVisible = showingTree;
        _rawScroll.IsVisible = !showingTree;
        _legend.IsVisible = showingTree;
        _treeButton.Foreground = showingTree ? Palette.Accent : Palette.Muted;
        _rawButton.Foreground = showingTree ? Palette.Muted : Palette.Accent;
    }

    private static Button ModeButton(string text, Action click)
    {
        var button = new Button
        {
            Content = text,
            FontSize = 11,
            Padding = new Thickness(8, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            MinHeight = 22,
            Foreground = Palette.Muted,
        };
        button.Click += (_, _) => click();
        return button;
    }

    private TreeViewItem BuildItem(PlanNode node, PlanNode root)
    {
        var item = new TreeViewItem
        {
            Header = BuildHeader(node, root),
            IsExpanded = true,
            Tag = node,
        };

        foreach (var child in node.Children)
        {
            item.Items.Add(BuildItem(child, root));
        }

        return item;
    }

    private static IBrush BandBrush(CostBand band) => band switch
    {
        CostBand.High => Palette.Accent,
        CostBand.Mid => Mix(Palette.Accent.Color, Palette.Text.Color, 0.45),
        _ => Palette.Muted,
    };

    private static SolidColorBrush Mix(Color a, Color b, double t)
    {
        var r = (byte)(a.R + (b.R - a.R) * t);
        var g = (byte)(a.G + (b.G - a.G) * t);
        var blue = (byte)(a.B + (b.B - a.B) * t);
        return new SolidColorBrush(Color.FromRgb(r, g, blue));
    }

    private Control BuildHeader(PlanNode node, PlanNode root)
    {
        var band = PlanMetrics.Band(node, root);
        var heat = BandBrush(band);
        var share = PlanMetrics.Share(node, root);

        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        title.Children.Add(Icons.View(IconFor(node.Operation), 13, heat));
        title.Children.Add(new TextBlock
        {
            Text = node.Operation,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = heat,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!string.IsNullOrEmpty(node.Object))
        {
            title.Children.Add(new TextBlock
            {
                Text = node.Object,
                FontSize = 12,
                Foreground = Palette.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var metrics = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 6, 0),
        };
        metrics.Children.Add(new TextBlock
        {
            Text = Metrics(node),
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        });
        metrics.Children.Add(ShareBar(share, heat));

        var header = new DockPanel { LastChildFill = true, MinHeight = 22 };
        DockPanel.SetDock(metrics, Dock.Right);
        header.Children.Add(metrics);
        header.Children.Add(title);
        return header;
    }

    private static Control ShareBar(double share, IBrush fill)
    {
        var track = new Border
        {
            Width = 64,
            Height = 4,
            Background = Palette.BorderSoft,
            CornerRadius = new CornerRadius(2),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var ratio = Math.Clamp(share, 0, 1);
        var bar = new Border
        {
            Width = track.Width * ratio,
            Height = 4,
            Background = fill,
            CornerRadius = new CornerRadius(2),
        };
        track.Child = bar;
        return track;
    }

    private static string IconFor(string nodeType)
    {
        if (nodeType.Contains("Index", StringComparison.OrdinalIgnoreCase))
        {
            return "index";
        }

        if (nodeType.Contains("Join", StringComparison.OrdinalIgnoreCase)
            || nodeType.Contains("Nested Loop", StringComparison.OrdinalIgnoreCase))
        {
            return "link";
        }

        if (nodeType.Contains("Aggregate", StringComparison.OrdinalIgnoreCase)
            || nodeType.Contains("Group", StringComparison.OrdinalIgnoreCase))
        {
            return "aggregate";
        }

        if (nodeType.Contains("Sort", StringComparison.OrdinalIgnoreCase))
        {
            return "sort-down";
        }

        if (nodeType.Contains("Scan", StringComparison.OrdinalIgnoreCase)
            || nodeType.Contains("Table", StringComparison.OrdinalIgnoreCase))
        {
            return "table";
        }

        return "function";
    }

    private static string Metrics(PlanNode node)
    {
        var parts = new List<string>();
        if (node.Cost is { } cost)
        {
            parts.Add("cost " + F(cost));
        }

        if (node.EstimatedRows is { } rows)
        {
            parts.Add("rows " + F(rows));
        }

        if (node.ActualRows is { } actualRows)
        {
            parts.Add("actual " + F(actualRows));
        }

        if (node.ActualTimeMs is { } time)
        {
            parts.Add(F(time) + " ms");
        }

        return string.Join("  ·  ", parts);
    }

    private static string F(double value) =>
        value.ToString(value == Math.Floor(value) && Math.Abs(value) < 1_000_000 ? "0" : "0.##", CultureInfo.InvariantCulture);

    private void BuildLegend()
    {
        _legend.Children.Clear();
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        row.Children.Add(LegendItem("高代价（占比 ≥ 33%）", BandBrush(CostBand.High)));
        row.Children.Add(LegendItem("中代价（占比 ≥ 12%）", BandBrush(CostBand.Mid)));
        row.Children.Add(LegendItem("低代价", BandBrush(CostBand.Low)));
        _legend.Children.Add(row);
    }

    private static Control LegendItem(string label, IBrush brush)
    {
        var swatch = new Avalonia.Controls.Shapes.Rectangle
        {
            Width = 12,
            Height = 12,
            Fill = brush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        var text = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { swatch, text },
        };
        return panel;
    }

    /// <summary>把一行 JSON 计划展开成可读文本，给“原始”页用。</summary>
    public static string Pretty(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
            {
                document.RootElement.WriteTo(writer);
            }

            return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
