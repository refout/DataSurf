using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Editor;
using DataSurf.Core.Results.GridParity;
using DataSurf.Core.Settings;
using DataSurf.Editor;

namespace DataSurf.Desktop.Schema.Tree.Completion;

/// <summary>
/// 通用单行过滤框补全：候选来源由外壳注入（结构树节点、结果网格列名等），
/// 键入时按已键入前缀给出建议；回车 / Tab 接受，Esc 关闭且不改已输入文本。
/// 按键处置复用 <see cref="CompletionAcceptPolicy"/>，选中移动复用 <see cref="CompletionSelection"/>，
/// 插入后缀复用 <see cref="CompletionInsertSuffix"/>，不另起一套补全引擎。
/// </summary>
internal sealed class FilterCompletionBox : UserControl
{
    private readonly TextBox _box;
    private readonly ListBox _completionList = new();
    private readonly Popup _completion;
    private bool _suppressCompletion;
    private int _prefixStart;
    private int _historyIndex = -1;

    public FilterCompletionBox(string placeholder)
    {
        _box = new TextBox
        {
            PlaceholderText = placeholder,
            FontSize = 12,
            MinHeight = 28,
            AcceptsReturn = false,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _box.TextChanged += OnTextChanged;
        _box.KeyDown += OnKeyDown;
        _box.LostFocus += (_, _) => CloseCompletion();

        _completionList.Focusable = false;
        _completionList.MaxHeight = 190;
        _completionList.MinWidth = 230;
        _completionList.Background = Palette.Surface;
        _completionList.BorderThickness = new Thickness(0);
        _completionList.ItemTemplate = new FuncDataTemplate<CompletionItem>((item, _) =>
        {
            if (item is null)
            {
                return new Panel();
            }

            return new Avalonia.Controls.Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new TextBlock
                    {
                        Text = item.Text,
                        FontSize = 12,
                        Foreground = Palette.Text,
                        VerticalAlignment = VerticalAlignment.Center,
                        MaxWidth = 170,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                    new TextBlock
                    {
                        Text = item.Kind,
                        FontSize = 10,
                        Foreground = Palette.Faint,
                        Margin = new Thickness(Tokens.PanelInset, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        [Avalonia.Controls.Grid.ColumnProperty] = 1,
                    },
                },
            };
        });
        _completionList.PointerReleased += (_, _) =>
        {
            if (_completionList.SelectedItem is CompletionItem)
            {
                ApplyCompletion();
            }
        };

        _completion = new Popup
        {
            PlacementTarget = _box,
            // 浮层挂在输入框下方，不遮住正在输入的文本。
            Placement = PlacementMode.Bottom,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                Background = Palette.Surface,
                BorderBrush = Palette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(2),
                Child = _completionList,
            },
        };

        Content = _box;
    }

    /// <summary>底层输入框；外壳把它挂到过滤应用链上。</summary>
    public TextBox Box => _box;

    /// <summary>补全候选来源；未挂载时不弹补全。</summary>
    public Func<IReadOnlyList<CompletionItem>>? CompletionSource { get; set; }

    /// <summary>挂载的过滤历史；未挂载时历史候选不参与补全。</summary>
    public FilterHistory? History { get; set; }

    /// <summary>历史容量上限；未显式设置时取设置项「筛选历史大小」。</summary>
    public int HistoryCapacity { get; set; } = ResolveHistorySize();

    /// <summary>
    /// 浮层关闭状态下按回车时触发；对话框类外壳借此走默认确认，
    /// 补全浮层打开时的回车仍由本控件接受候选，不向外冒泡。
    /// </summary>
    public event EventHandler? EnterPressed;

    /// <summary>输入框当前正文。</summary>
    public string Text
    {
        get => _box.Text ?? string.Empty;
        set
        {
            _suppressCompletion = true;
            _box.Text = value;
            _suppressCompletion = false;
            CloseCompletion();
        }
    }

    /// <summary>把焦点交给输入框。</summary>
    public void FocusEditor() => _box.Focus();

    // ── 仅供无头测试 ──────────────────────────────────────────────────────

    internal bool CompletionIsOpenForTest => _completion.IsOpen;

    internal int CompletionCandidateCountForTest => _completionList.ItemCount;

    internal IReadOnlyList<CompletionItem> CompletionItemsForTest =>
        _completionList.ItemsSource as IReadOnlyList<CompletionItem> ?? Array.Empty<CompletionItem>();

    internal string? CompletionSelectedTextForTest =>
        (_completionList.SelectedItem as CompletionItem)?.Text;

    /// <summary>把候选列表从浮层剥离并交还临时窗挂载（仅供自检取证）。</summary>
    internal ListBox DetachCompletionListForTest()
    {
        if (_completion.Child is Border border)
        {
            border.Child = null;
        }

        return _completionList;
    }

    internal void RaiseKeyForTest(Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        _box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
            Source = _box,
        });

    internal void TypeCharForTest(string text)
    {
        _box.Text = (_box.Text ?? string.Empty) + text;
        _box.CaretIndex = _box.Text.Length;
        ShowCompletion(force: false);
    }

    // ── 补全链路 ───────────────────────────────────────────────────────────

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        _historyIndex = -1;
        if (!_suppressCompletion)
        {
            ShowCompletion(force: false);
        }
    }

    private void CycleHistory(int delta)
    {
        var entries = History!.Entries;
        if (entries.Count == 0)
        {
            return;
        }

        _historyIndex = _historyIndex < 0
            ? 0
            : (_historyIndex + delta + entries.Count) % entries.Count;
        var entry = entries[_historyIndex];
        _suppressCompletion = true;
        _box.Text = entry;
        _box.CaretIndex = entry.Length;
        _suppressCompletion = false;
        CloseCompletion();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_completion.IsOpen)
        {
            switch (e.Key)
            {
                case Key.Down:
                    MoveCompletion(1);
                    e.Handled = true;
                    return;
                case Key.Up:
                    MoveCompletion(-1);
                    e.Handled = true;
                    return;
                case Key.Home:
                    SelectCompletion(CompletionSelection.Home(_completionList.ItemCount));
                    e.Handled = true;
                    return;
                case Key.End:
                    SelectCompletion(CompletionSelection.End(_completionList.ItemCount));
                    e.Handled = true;
                    return;
                case Key.Enter or Key.Tab:
                    var kind = e.Key == Key.Tab ? CompletionKeyKind.Tab : CompletionKeyKind.Enter;
                    var outcome = CompletionAcceptPolicy.Decide(
                        isOpen: true,
                        _completionList.SelectedItem is CompletionItem,
                        _completionList.ItemCount,
                        kind);
                    if (outcome == CompletionOutcome.Accept)
                    {
                        ApplyCompletion();
                        e.Handled = true;
                    }
                    else if (outcome == CompletionOutcome.CloseOnly)
                    {
                        CloseCompletion();
                        e.Handled = true;
                    }
                    else
                    {
                        CloseCompletion();
                    }

                    return;
                case Key.Escape:
                    CloseCompletion();
                    e.Handled = true;
                    return;
            }
        }

        if (History is { Entries.Count: > 0 })
        {
            if (e.Key == Key.Down)
            {
                CycleHistory(1);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Up)
            {
                CycleHistory(-1);
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Enter)
        {
            CloseCompletion();
            RecordHistory();
            e.Handled = true;
            EnterPressed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void MoveCompletion(int delta) =>
        SelectCompletion(CompletionSelection.Move(_completionList.SelectedIndex, delta, _completionList.ItemCount));

    private void SelectCompletion(int index)
    {
        if (_completionList.ItemCount == 0)
        {
            return;
        }

        _completionList.SelectedIndex = index;
        _completionList.ScrollIntoView(index);
    }

    private void ShowCompletion(bool force)
    {
        if (CompletionSource is null)
        {
            CloseCompletion();
            return;
        }

        var text = _box.Text ?? string.Empty;
        var caret = Math.Clamp(_box.CaretIndex, 0, text.Length);
        var prefix = ReadPrefix(text, caret, out var start);
        _prefixStart = start;
        if (!force && prefix.Length == 0)
        {
            CloseCompletion();
            return;
        }

        var items = CompletionSource()
            .Where(item => prefix.Length == 0 || item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(static item => item.Rank)
            .ThenBy(static item => item.Text, StringComparer.OrdinalIgnoreCase)
            .Take(80)
            .ToArray();
        if (items.Length == 0)
        {
            CloseCompletion();
            return;
        }

        _completionList.ItemsSource = items;
        _completionList.SelectedIndex = CompletionSelection.FirstIndex;
        if (!_completion.IsOpen)
        {
            _completion.Open();
        }
    }

    private void ApplyCompletion()
    {
        if (_completionList.SelectedItem is not CompletionItem item)
        {
            return;
        }

        var text = _box.Text ?? string.Empty;
        var caret = Math.Clamp(_box.CaretIndex, 0, text.Length);
        var suffix = CompletionInsertSuffix.ForKind(item.Kind);
        var replacement = item.Text + suffix;
        _suppressCompletion = true;
        _box.Text = text[.._prefixStart] + replacement + text[caret..];
        _box.CaretIndex = _prefixStart + replacement.Length;
        _suppressCompletion = false;
        CloseCompletion();
        _box.Focus();
    }

    private void CloseCompletion()
    {
        if (_completion.IsOpen)
        {
            _completion.Close();
        }
    }

    private void RecordHistory() => History?.Add(_box.Text ?? string.Empty, HistoryCapacity);

    private static int ResolveHistorySize() => UiSettings.CreateDefault().FilterHistorySize;

    private static string ReadPrefix(string text, int caret, out int start)
    {
        start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        return text[start..caret];
    }
}
