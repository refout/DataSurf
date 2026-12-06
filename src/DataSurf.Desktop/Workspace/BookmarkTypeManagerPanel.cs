using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DataSurf.Desktop.Workspace;

/// <summary>
/// 书签类型 / 分组管理面板：新建类型、改标记色、改分组、删除类型，
/// 以及把书签重写到指定类型。改动直接落进 <see cref="BookmarkTypeModel"/>，
/// 书签列表窗订阅模型变化后按新颜色 / 分组刷新。
/// </summary>
internal sealed class BookmarkTypeManagerPanel : Window
{
    private readonly BookmarkTypeModel _model;
    private readonly ListBox _list = new();
    private readonly TextBlock _summary = new();
    private readonly TextBlock _status = new();

    public BookmarkTypeManagerPanel(BookmarkTypeModel? model = null)
    {
        _model = model ?? BookmarkTypeModel.Default;

        Title = "书签类型管理";
        Width = 560;
        Height = 480;
        MinWidth = 420;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _summary.FontSize = 12;
        _summary.Foreground = Palette.TextStrong;
        _summary.Margin = new Thickness(12, 10, 12, 4);

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.Margin = new Thickness(12, 4, 12, 6);

        _list.Background = Brushes.Transparent;

        var create = MakeButton("新建类型", () => _ = CreateAsync());
        var rename = MakeButton("重命名", () => _ = RenameAsync());
        var color = MakeButton("改颜色", () => _ = ChangeColorAsync());
        var group = MakeButton("改分组", () => _ = ChangeGroupAsync());
        var delete = MakeButton("删除类型", () => DeleteSelected());

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(12, 8, 12, 0),
            Children = { create, rename, color, group, delete },
        };

        var body = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true };
        DockPanel.SetDock(_summary, Dock.Top);
        body.Children.Add(_summary);
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        DockPanel.SetDock(_status, Dock.Bottom);
        body.Children.Add(_status);
        body.Children.Add(_list);
        Content = body;

        _model.Changed += Refresh;
        Loaded += (_, _) => Refresh();
    }

    /// <summary>当前类型条数，自检回读用。</summary>
    internal int TypeCountForTest => _model.Types.Count;

    internal string? SelectedTypeIdForTest => Selected()?.Id;

    internal BookmarkTypeRecord? CreateForTest(string name, string color, string group) =>
        _model.Create(name, color, group);

    internal bool DeleteSelectedForTest() => DeleteSelected();

    internal bool RenameSelectedForTest(string name) =>
        Selected() is { } type && _model.Rename(type.Id, name);

    internal bool SetColorSelectedForTest(string color) =>
        Selected() is { } type && _model.SetColor(type.Id, color);

    internal bool SetGroupSelectedForTest(string group) =>
        Selected() is { } type && _model.SetGroup(type.Id, group);

    /// <summary>把一条书签重写到选中类型，返回带类型信息的新条目。</summary>
    internal BookmarkEntry RewriteTypeForTest(BookmarkEntry entry) =>
        Selected() is { } type ? _model.AssignType(entry, type.Id) : entry;

    private void Refresh()
    {
        _list.ItemsSource = _model.Types.Select(static type => new ListBoxItem
        {
            Tag = type,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(6, 3),
                Children =
                {
                    new Avalonia.Controls.Shapes.Ellipse
                    {
                        Width = 10,
                        Height = 10,
                        Fill = BrushFor(type.Color),
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = type.Name,
                        FontSize = 13,
                        Foreground = Palette.TextStrong,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = "· " + type.Group,
                        FontSize = 11,
                        Foreground = Palette.Faint,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        }).ToArray();
        _summary.Text = _model.Types.Count + " 个书签类型";
    }

    private async Task CreateAsync()
    {
        var name = await PromptWindow.ShowAsync(this, "新建书签类型", "类型名称", string.Empty, "新建");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var color = await PromptWindow.ShowAsync(this, "标记色", "十六进制颜色", "#3574F0", "确定");
        var group = await PromptWindow.ShowAsync(this, "所属分组", "分组名", "默认", "确定");
        var created = _model.Create(name, color ?? "#3574F0", group ?? "默认");
        _status.Text = created is null ? "类型名已存在或为空" : "已新建类型：" + created.Name;
    }

    private async Task RenameAsync()
    {
        var type = Selected();
        if (type is null)
        {
            return;
        }

        var name = await PromptWindow.ShowAsync(this, "重命名类型", "类型名称", type.Name, "重命名");
        if (!string.IsNullOrWhiteSpace(name) && _model.Rename(type.Id, name))
        {
            _status.Text = "已重命名为：" + name;
        }
    }

    private async Task ChangeColorAsync()
    {
        var type = Selected();
        if (type is null)
        {
            return;
        }

        var color = await PromptWindow.ShowAsync(this, "修改标记色", "十六进制颜色", type.Color, "确定");
        if (!string.IsNullOrWhiteSpace(color))
        {
            _model.SetColor(type.Id, color);
            _status.Text = "已更新标记色";
        }
    }

    private async Task ChangeGroupAsync()
    {
        var type = Selected();
        if (type is null)
        {
            return;
        }

        var group = await PromptWindow.ShowAsync(this, "修改分组", "分组名", type.Group, "确定");
        if (!string.IsNullOrWhiteSpace(group))
        {
            _model.SetGroup(type.Id, group);
            _status.Text = "已更新分组：" + group;
        }
    }

    private bool DeleteSelected()
    {
        var type = Selected();
        if (type is null)
        {
            return false;
        }

        if (type.IsProtected)
        {
            _status.Text = "默认类型受保护，不能删除";
            return false;
        }

        var ok = _model.Delete(type.Id);
        _status.Text = ok ? "已删除类型：" + type.Name : "删除失败";
        return ok;
    }

    private BookmarkTypeRecord? Selected() =>
        _list.SelectedItem is ListBoxItem { Tag: BookmarkTypeRecord type } ? type : null;

    private static Button MakeButton(string content, Action onClick) => new Button
    {
        Content = content,
        FontSize = 12,
        Padding = new Thickness(10, 5),
    }.WithClick(onClick);

    private static IBrush BrushFor(string hex)
    {
        try
        {
            return new SolidColorBrush(Color.Parse(hex));
        }
        catch (FormatException)
        {
            return Palette.Faint;
        }
    }
}
