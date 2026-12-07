using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Bookmarks;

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

        Title = Ui.T("Bookmark Types Management");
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

        var create = MakeButton(Ui.T("New Type"), () => _ = CreateAsync());
        var rename = MakeButton(Ui.T("Rename"), () => _ = RenameAsync());
        var color = MakeButton(Ui.T("Change Color"), () => _ = ChangeColorAsync());
        var group = MakeButton(Ui.T("Change Group"), () => _ = ChangeGroupAsync());
        var delete = MakeButton(Ui.T("Delete Type"), () => DeleteSelected());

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
        _summary.Text = Ui.T("Bookmark Types Summary", _model.Types.Count);
    }

    private async Task CreateAsync()
    {
        var name = await PromptWindow.ShowAsync(this, Ui.T("New Bookmark Type"), Ui.T("Type Name"), string.Empty, Ui.T("New Type"));
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var color = await PromptWindow.ShowAsync(this, Ui.T("Marker Color"), Ui.T("Hex Color"), "#3574F0", Ui.T("OK"));
        var group = await PromptWindow.ShowAsync(this, Ui.T("Change Bookmark Group"), Ui.T("Group Name"), Ui.T("Default Group"), Ui.T("OK"));
        var created = _model.Create(name, color ?? "#3574F0", group ?? Ui.T("Default Group"));
        _status.Text = created is null ? Ui.T("Type Name Exists Or Empty") : Ui.T("Type Created", created.Name);
    }

    private async Task RenameAsync()
    {
        var type = Selected();
        if (type is null)
        {
            return;
        }

        var name = await PromptWindow.ShowAsync(this, Ui.T("Rename Type"), Ui.T("Type Name"), type.Name, Ui.T("Rename"));
        if (!string.IsNullOrWhiteSpace(name) && _model.Rename(type.Id, name))
        {
            _status.Text = Ui.T("Renamed To", name);
        }
    }

    private async Task ChangeColorAsync()
    {
        var type = Selected();
        if (type is null)
        {
            return;
        }

        var color = await PromptWindow.ShowAsync(this, Ui.T("Change Marker Color"), Ui.T("Hex Color"), type.Color, Ui.T("OK"));
        if (!string.IsNullOrWhiteSpace(color))
        {
            _model.SetColor(type.Id, color);
            _status.Text = Ui.T("Marker Color Updated");
        }
    }

    private async Task ChangeGroupAsync()
    {
        var type = Selected();
        if (type is null)
        {
            return;
        }

        var group = await PromptWindow.ShowAsync(this, Ui.T("Change Bookmark Group"), Ui.T("Group Name"), type.Group, Ui.T("OK"));
        if (!string.IsNullOrWhiteSpace(group))
        {
            _model.SetGroup(type.Id, group);
            _status.Text = Ui.T("Group Updated", group);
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
            _status.Text = Ui.T("Default Type Protected");
            return false;
        }

        var ok = _model.Delete(type.Id);
        _status.Text = ok ? Ui.T("Type Deleted", type.Name) : Ui.T("Delete Failed");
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
