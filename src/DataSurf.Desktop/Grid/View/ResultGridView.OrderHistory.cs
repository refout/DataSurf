using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    private Flyout? _orderHistoryFlyout;

    /// <summary>把本次提交的表达式记入 ORDER BY 会话历史；容量取设置项「筛选历史大小」。</summary>
    private void RecordOrderHistory(string expression)
    {
        FilterHistoryStore.OrderBy.Add(expression, ResolveFilterHistorySize());
    }

    /// <summary>Alt+↓ 拉起 ORDER BY 历史弹层；选中条目回填到输入框，不直接提交。</summary>
    private void OpenOrderHistory()
    {
        if (_orderBarInput is null)
        {
            return;
        }

        _orderHistoryFlyout ??= new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        _orderHistoryFlyout.Content = BuildOrderHistoryPanel();
        _orderHistoryFlyout.ShowAt(_orderBarInput);
    }

    private Control BuildOrderHistoryPanel()
    {
        var entries = FilterHistoryStore.OrderBy.Entries.ToArray();
        var list = new StackPanel { Spacing = 1, MinWidth = 200 };
        if (entries.Length == 0)
        {
            list.Children.Add(new TextBlock
            {
                Text = Ui.T("Grid Order History Empty"),
                FontSize = 12,
                Foreground = Palette.Muted,
                Margin = new Thickness(8, 6),
            });
        }

        foreach (var entry in entries)
        {
            var captured = entry;
            var item = new Button
            {
                Content = new TextBlock
                {
                    Text = captured,
                    FontFamily = MonoFamily,
                    FontSize = 12,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 5),
            };
            item.Click += (_, _) =>
            {
                _orderBarInput!.Text = captured;
                _orderHistoryFlyout!.Hide();
                _orderBarInput.Focus();
            };
            list.Children.Add(item);
        }

        return new Border
        {
            Padding = new Thickness(4),
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            Child = list,
        };
    }

    private static int ResolveFilterHistorySize() =>
        Core.Settings.UiSettings.CreateDefault().FilterHistorySize;

    /// <summary>自检：ORDER BY 历史弹层当前是否打开。</summary>
    internal bool OrderHistoryIsOpenForTest => _orderHistoryFlyout?.IsOpen ?? false;

    /// <summary>自检：ORDER BY 会话历史当前条目（最新在前）。</summary>
    internal IReadOnlyList<string> OrderHistoryEntriesForTest => FilterHistoryStore.OrderBy.Entries;

    /// <summary>仅供无头测试：向 ORDER BY 输入框投递一次按键。</summary>
    internal void RaiseOrderBarKeyForTest(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        if (_orderBarInput is null)
        {
            return;
        }

        _orderBarInput.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
            Source = _orderBarInput,
        });
    }

    /// <summary>仅供无头测试：直接写入输入框文本。</summary>
    internal void SetOrderBarTextForTest(string text)
    {
        if (_orderBarInput is not null)
        {
            _orderBarInput.Text = text;
        }
    }

    /// <summary>仅供无头测试：清空 ORDER BY 会话历史，隔离用例间共享的静态缓冲。</summary>
    internal void ClearOrderHistoryForTest() => FilterHistoryStore.OrderBy.Clear();
}
