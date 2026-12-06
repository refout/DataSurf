using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Ddl;
/// <summary>
/// 执行计划页：有 JSON 计划时先给树，原始文本留一个切页；
/// 只有文本计划时直接显示原文。树节点按 DataGrip 的读法排：
/// 操作在前，对象名其次，代价、行数、实际耗时贴右侧。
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
        _copyButton = PlanIconButton("copy", "复制计划文本", CopyAsync);
        _saveButton = PlanIconButton("download", "保存计划文本", SaveAsync);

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
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children = { toolbarHost, body },
        };
        AvaloniaGrid.SetRow(toolbarHost, 0);
        AvaloniaGrid.SetRow(body, 1);
        Content = grid;
        SetMode(tree: true);
    }

    /// <summary>显示一次计划。json 为空或解析失败时退回原始文本。</summary>
    public void Show(string raw, string? json)
    {
        _raw.Text = raw;
        _tree.Items.Clear();
        _hasTree = false;

        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                {
                    root = root[0];
                }

                if (root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("Plan", out var plan)
                    && plan.ValueKind == JsonValueKind.Object)
                {
                    var totalCost = Number(plan, "Total Cost") ?? 0;
                    _tree.Items.Add(BuildNode(plan, totalCost));
                    _hasTree = true;
                }
            }
            catch (JsonException)
            {
                _hasTree = false;
            }
        }

        _treeButton.IsEnabled = _hasTree;
        _expandButton.IsEnabled = _hasTree;
        _collapseButton.IsEnabled = _hasTree;
        _copyButton.IsEnabled = _raw.Text.Length > 0;
        _saveButton.IsEnabled = _raw.Text.Length > 0;
        _hint.Text = _hasTree ? string.Empty : "文本计划";
        SetMode(tree: _hasTree);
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

    private Task CopyAsync() => ClipboardText.SetAsync(this, _raw.Text ?? string.Empty);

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
            SuggestedFileName = "plan.txt",
            DefaultExtension = "txt",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("文本") { Patterns = new[] { "*.txt" } },
                new FilePickerFileType("SQL") { Patterns = new[] { "*.sql" } },
            },
        });
        if (file is null)
        {
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        await writer.WriteAsync(_raw.Text ?? string.Empty);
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

    private static TreeViewItem BuildNode(JsonElement plan, double maxCost)
    {
        var item = new TreeViewItem
        {
            Header = BuildHeader(plan, maxCost),
            IsExpanded = true,
        };

        if (plan.TryGetProperty("Plans", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                item.Items.Add(BuildNode(child, maxCost));
            }
        }

        return item;
    }

    /// <summary>节点自身成本 = 总成本减去子节点成本之和，避免根节点永远最红。</summary>
    private static double SelfCost(JsonElement plan)
    {
        var total = Number(plan, "Total Cost") ?? 0;
        if (plan.TryGetProperty("Plans", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                total -= Number(child, "Total Cost") ?? 0;
            }
        }

        return Math.Max(0, total);
    }

    /// <summary>自身成本占整条计划的比例：超过 50% 标红，超过 25% 标黄，其余保持正文色。</summary>
    private static IBrush Heat(JsonElement plan, double planCost)
    {
        if (planCost <= 0)
        {
            return Palette.Text;
        }

        var share = SelfCost(plan) / planCost;
        return share >= 0.5 ? Palette.Error : share >= 0.25 ? Palette.Warning : Palette.Text;
    }

    private static Control BuildHeader(JsonElement plan, double maxCost)
    {
        var nodeType = Text(plan, "Node Type") ?? "Plan";
        var relation = Text(plan, "Relation Name") ?? Text(plan, "Alias") ?? Text(plan, "Index Name");
        var heat = Heat(plan, maxCost);
        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        title.Children.Add(Icons.View(IconFor(nodeType), 13, heat));
        title.Children.Add(new TextBlock
        {
            Text = nodeType,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = heat,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!string.IsNullOrEmpty(relation))
        {
            title.Children.Add(new TextBlock
            {
                Text = relation,
                FontSize = 12,
                Foreground = Palette.Muted,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var metrics = new TextBlock
        {
            Text = Metrics(plan),
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 11,
            Foreground = Palette.Muted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 6, 0),
        };

        var header = new DockPanel { LastChildFill = true, MinHeight = 22 };
        DockPanel.SetDock(metrics, Dock.Right);
        header.Children.Add(metrics);
        header.Children.Add(title);
        return header;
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

    private static string Metrics(JsonElement plan)
    {
        var parts = new List<string>();
        if (Number(plan, "Startup Cost") is { } startup && Number(plan, "Total Cost") is { } total)
        {
            parts.Add("cost " + F(startup) + ".." + F(total));
        }

        if (Number(plan, "Plan Rows") is { } rows)
        {
            parts.Add("rows " + F(rows));
        }

        if (Number(plan, "Actual Total Time") is { } totalTime)
        {
            parts.Add(F(totalTime) + " ms");
        }

        if (Number(plan, "Actual Rows") is { } actualRows && Number(plan, "Actual Loops") is { } loops)
        {
            parts.Add("actual " + F(actualRows) + (loops > 1 ? " × " + F(loops) : string.Empty));
        }

        if (Number(plan, "Shared Hit Blocks") is { } hit)
        {
            parts.Add("hit " + F(hit));
        }

        if (Number(plan, "Shared Read Blocks") is { } read && read > 0)
        {
            parts.Add("read " + F(read));
        }

        return string.Join("  ·  ", parts);
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;

    private static string F(double value) =>
        value.ToString(value == Math.Floor(value) && Math.Abs(value) < 1_000_000 ? "0" : "0.##", CultureInfo.InvariantCulture);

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
