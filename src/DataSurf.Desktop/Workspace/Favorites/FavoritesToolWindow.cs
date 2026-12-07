using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Favorites;

/// <summary>
/// 收藏对象工具窗：把选中的库 / schema / 表 / 例程加入收藏，双击打开对应对象，
/// 收藏清单持久化到用户设置。选中对象与打开动作由外壳回调提供，面板不碰结构树。
/// </summary>
internal sealed class FavoritesToolWindow : Window
{
    private readonly FavoritesModel _model;
    private readonly Func<FavoriteTarget?> _currentSelection;
    private readonly Action<FavoriteTarget> _open;

    private readonly ListBox _list = new();
    private readonly TextBlock _summary = new();
    private readonly TextBlock _status = new();

    public FavoritesToolWindow(
        FavoritesModel model,
        Func<FavoriteTarget?> currentSelection,
        Action<FavoriteTarget> open)
    {
        _model = model;
        _currentSelection = currentSelection;
        _open = open;

        Title = Ui.T("Favorites");
        Width = 520;
        Height = 460;
        MinWidth = 380;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _summary.FontSize = 12;
        _summary.Foreground = Palette.TextStrong;
        _summary.Margin = new Thickness(12, 10, 12, 4);

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.Margin = new Thickness(12, 4, 12, 6);

        _list.Background = Brushes.Transparent;
        _list.DoubleTapped += (_, _) => OpenSelected();

        var add = MakeButton(Ui.T("Add Current to Favorites"), AddCurrent);
        var remove = MakeButton(Ui.T("Remove Selected"), () => RemoveSelected());
        var refresh = MakeButton(Ui.T("Refresh"), Refresh);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(12, 8, 12, 0),
            Children = { add, remove, refresh },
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

        Loaded += (_, _) => Refresh();
    }

    /// <summary>当前收藏条数，自检回读用。</summary>
    internal int CountForTest => _model.All.Count;

    internal FavoriteTarget? SelectedForTest => Selected();

    internal bool AddForTest(FavoriteTarget target)
    {
        var added = _model.Add(target);
        Refresh();
        return added;
    }

    internal bool RemoveSelectedForTest() => RemoveSelected();

    internal void OpenSelectedForTest() => OpenSelected();

    private void Refresh()
    {
        _list.ItemsSource = _model.All.Select(static target => new ListBoxItem
        {
            Tag = target,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(6, 3),
                Children =
                {
                    new TextBlock
                    {
                        Text = FavoriteKind.Label(target.Kind),
                        FontSize = 11,
                        Foreground = Palette.Faint,
                        Width = 56,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = target.Label,
                        FontSize = 13,
                        Foreground = Palette.TextStrong,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(target.Container) ? string.Empty : "· " + target.Container,
                        FontSize = 11,
                        Foreground = Palette.Muted,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        }).ToArray();
        _summary.Text = Ui.T("Favorites Summary", _model.All.Count);
    }

    private void AddCurrent()
    {
        var target = _currentSelection();
        if (target is null)
        {
            _status.Text = Ui.T("Select Object First");
            return;
        }

        _status.Text = _model.Add(target) ? Ui.T("Added to Favorites") : Ui.T("Already in Favorites");
        Refresh();
    }

    private bool RemoveSelected()
    {
        var target = Selected();
        if (target is null)
        {
            return false;
        }

        var removed = _model.Remove(target);
        _status.Text = removed ? Ui.T("Removed from Favorites") : Ui.T("Remove Failed");
        Refresh();
        return removed;
    }

    private void OpenSelected()
    {
        var target = Selected();
        if (target is null)
        {
            return;
        }

        _open(target);
    }

    private FavoriteTarget? Selected() =>
        _list.SelectedItem is ListBoxItem { Tag: FavoriteTarget target } ? target : null;

    private static Button MakeButton(string content, Action onClick) => new Button
    {
        Content = content,
        FontSize = 12,
        Padding = new Thickness(10, 5),
    }.WithClick(onClick);
}
