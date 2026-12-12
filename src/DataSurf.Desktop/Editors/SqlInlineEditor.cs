using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Editor;
using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Localization;
using DataSurf.Editor;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Editors;
/// <summary>
/// 工具条里的单行 SQL 输入框。DataGrip 的 WHERE / ORDER BY 是一行文本，
/// 但关键字仍然要有颜色；这里把着色后的 TextBlock 垫在透明文字的 TextBox 下面，
/// 既不把 AvaloniaEdit 塞进 24 像素高的盒子，也保留输入、光标和选中行为。
/// 补全挂在这个输入框上，候选只来自当前表。
/// </summary>
internal sealed class SqlInlineEditor : UserControl
{
    private readonly TextBox _box;
    private readonly TextBlock _highlight;
    private readonly Border _shell;
    private readonly ListBox _completionList = new();
    private readonly Popup _completion;

    private SqlInlineAssistant? _assistant;
    private bool _suppressCompletion;
    private int _prefixStart;

    private FilterHistory? _history;
    private Flyout? _historyFlyout;
    private Control? _historyPanel;

    public SqlInlineEditor(string placeholder)
    {
        Height = 24;
        MinHeight = 24;
        VerticalAlignment = VerticalAlignment.Center;

        _highlight = new TextBlock
        {
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 11,
            Padding = new Thickness(6, 2, 18, 2),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            IsHitTestVisible = false,
            IsVisible = false,
        };

        _box = new TextBox
        {
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 11,
            Padding = new Thickness(6, 2, 18, 2),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Center,
            PlaceholderText = placeholder,
            AcceptsReturn = false,
            // 输入框自己画文字。原先用透明文字垫一层着色 TextBlock，实际运行时
            // 两层都没有显示，导致 WHERE/ORDER BY 整个空白；这里以可读性优先。
            Foreground = Palette.Text,
            CaretBrush = Palette.Text,
        };
        _box.TextChanged += (_, _) =>
        {
            RenderHighlight(_box.Text);
            if (!_suppressCompletion)
            {
                ShowCompletion(force: false);
            }
        };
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
                        FontFamily = FontFamily.Parse(Palette.MonoFont),
                        FontSize = 11.5,
                        Foreground = Palette.Text,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = item.Kind,
                        FontSize = 10,
                        Foreground = Palette.Faint,
                        Margin = new Thickness(12, 0, 0, 0),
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

        _shell = new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Child = new Avalonia.Controls.Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children = { _box, _highlight },
            },
        };
        Content = _shell;
    }

    public event EventHandler? Submitted;

    public SqlInlineAssistant? Assistant
    {
        get => _assistant;
        set => _assistant = value;
    }

    /// <summary>占位提示文案；切语言后可重设。</summary>
    public string PlaceholderText
    {
        get => _box.PlaceholderText ?? string.Empty;
        set => _box.PlaceholderText = value;
    }

    /// <summary>编辑器当前正文。</summary>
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

    /// <summary>把焦点交给编辑器输入框。</summary>
    public void FocusEditor() => _box.Focus();

    /// <summary>仅供无头测试：当前补全浮层是否打开。</summary>
    internal bool CompletionIsOpenForTest => _completion.IsOpen;

    /// <summary>
    /// 挂载的会话条件历史；未挂载时 Alt+↓ 不弹历史浮层。
    /// 依据：DataGrip 的 WHERE / ORDER BY 字段 Alt+↓ 各看自己一份历史，由外壳按分桶接入。
    /// </summary>
    internal FilterHistory? History
    {
        get => _history;
        set => _history = value;
    }

    /// <summary>仅供无头测试：历史浮层当前是否打开。</summary>
    internal bool HistoryIsOpenForTest => _historyFlyout?.IsOpen ?? false;

    /// <summary>仅供无头测试：最近一次构建的历史浮层面板，供结构断言。</summary>
    internal Control? HistoryPanelForTest => _historyPanel;

    /// <summary>仅供无头测试：当前历史条目（最新在前）。</summary>
    internal IReadOnlyList<string> HistoryEntriesForTest =>
        _history?.Entries ?? Array.Empty<string>();

    /// <summary>仅供无头测试：清空挂载的历史，隔离用例间共享的静态缓冲。</summary>
    internal void ClearHistoryForTest() => _history?.Clear();

    /// <summary>仅供无头测试：向内部输入框投递一次按键。</summary>
    internal void RaiseKeyForTest(Key key, KeyModifiers modifiers = KeyModifiers.None)
        => _box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
            Source = _box,
        });

    /// <summary>仅供无头测试：模拟键入字符，走与真实输入一致的文本变更与补全链路。</summary>
    internal void TypeCharForTest(string text)
    {
        _box.Text = (_box.Text ?? string.Empty) + text;
        _box.CaretIndex = _box.Text.Length;
        ShowCompletion(force: false);
    }

    /// <summary>仅供无头测试：当前补全浮层候选条数。</summary>
    internal int CompletionCandidateCountForTest => _completionList.ItemCount;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            ShowCompletion(force: true);
            e.Handled = true;
            return;
        }

        if (_completion.IsOpen)
        {
            if (e.Key == Key.Down)
            {
                MoveCompletion(1);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Up)
            {
                MoveCompletion(-1);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Home)
            {
                SelectCompletion(CompletionSelection.Home(_completionList.ItemCount));
                e.Handled = true;
                return;
            }

            if (e.Key == Key.End)
            {
                SelectCompletion(CompletionSelection.End(_completionList.ItemCount));
                e.Handled = true;
                return;
            }

            if (e.Key is Key.Enter or Key.Tab)
            {
                var kind = e.Key == Key.Tab ? CompletionKeyKind.Tab : CompletionKeyKind.Enter;
                var outcome = CompletionAcceptPolicy.Decide(
                    isOpen: true,
                    _completionList.SelectedItem is CompletionItem,
                    _completionList.ItemCount,
                    kind);
                if (outcome == CompletionOutcome.Accept)
                {
                    // 只补全：浮层打开时回车不触发 Submitted，提交仍归浮层关闭后的回车。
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
                    // 无选中 / 无候选：关窗放行，不吞按键。
                    CloseCompletion();
                }

                return;
            }

            if (e.Key == Key.Escape)
            {
                CloseCompletion();
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Down && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            if (_history is null)
            {
                return;
            }

            CloseCompletion();
            e.Handled = true;
            OpenHistory();
            return;
        }

        if (e.Key == Key.Enter)
        {
            CloseCompletion();
            e.Handled = true;
            RecordHistory();
            Submitted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void MoveCompletion(int delta)
        => SelectCompletion(CompletionSelection.Move(_completionList.SelectedIndex, delta, _completionList.ItemCount));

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
        if (_assistant is null)
        {
            CloseCompletion();
            return;
        }

        var text = _box.Text ?? string.Empty;
        var caret = Math.Clamp(_box.CaretIndex, 0, text.Length);
        if (!force && caret != text.Length)
        {
            CloseCompletion();
            return;
        }

        var start = caret;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$'))
        {
            start--;
        }

        var prefix = text[start..caret];
        if (!force && prefix.Length == 0)
        {
            CloseCompletion();
            return;
        }

        var items = _assistant.Complete(text, caret);
        if (items.Count == 0)
        {
            CloseCompletion();
            return;
        }

        _prefixStart = start;
        _completionList.ItemsSource = items;
        // 打开即高亮第一项；重新过滤后选中回到第一项并同步滚动。
        _completionList.SelectedIndex = 0;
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

    /// <summary>把本次提交的完整条件串记入挂载的会话历史；容量取设置项「筛选历史大小」。</summary>
    private void RecordHistory()
    {
        _history?.Add(_box.Text ?? string.Empty, ResolveHistorySize());
    }

    /// <summary>Alt+↓ 拉起历史浮层；条目是完整条件串，选中只回填输入框，不直接提交。</summary>
    private void OpenHistory()
    {
        _historyFlyout ??= new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        _historyPanel = BuildHistoryPanel();
        _historyFlyout.Content = _historyPanel;
        _historyFlyout.ShowAt(_box);
    }

    /// <summary>
    /// 构建历史浮层：无表头、无图标、无单条删除控件；每条只暴露一个完整条件串文本。
    /// 空历史时显示单行空态文案。
    /// </summary>
    private Control BuildHistoryPanel()
    {
        var entries = (_history?.Entries ?? Array.Empty<string>()).ToArray();
        var list = new StackPanel { Spacing = 0 };

        if (entries.Length == 0)
        {
            list.Children.Add(new TextBlock
            {
                Text = Ui.T("Grid Filter History Empty"),
                Foreground = Palette.Muted,
                // TODO(filterhistory): 空态行字号/内边距/行高待按 DataGrip 实拍量取；
                // 依据：capture-20261208/filter-history-popup.png 仅取到单条浮层，空态形态未取证。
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
                    FontFamily = FontFamily.Parse(Palette.MonoFont),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    // TODO(filterhistory): 条目字号/内边距/行高待按实拍量取；依据同上。
                },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
            };
            item.Click += (_, _) =>
            {
                _box.Text = captured;
                _historyFlyout!.Hide();
                _box.Focus();
            };
            list.Children.Add(item);
        }

        return new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            Child = list,
            // TODO(filterhistory): 浮层圆角/内边距/宽度待按实拍量取；
            // 依据：capture-20261208/filter-history-popup.png 的小圆角浮层，像素尺寸本次未取证。
        };
    }

    private static int ResolveHistorySize() =>
        Core.Settings.UiSettings.CreateDefault().FilterHistorySize;

    private void RenderHighlight(string? text)
    {
        text ??= string.Empty;
        _highlight.IsVisible = false;
        var inlines = _highlight.Inlines;
        if (inlines is null)
        {
            return;
        }

        inlines.Clear();
        if (text.Length == 0)
        {
            return;
        }

        var tokens = SqlLexer.Tokenize(text);
        var cursor = 0;
        foreach (var token in tokens)
        {
            if (token.Start > cursor)
            {
                inlines.Add(new Run(text.Substring(cursor, token.Start - cursor))
                {
                    Foreground = Palette.Code,
                });
            }

            inlines.Add(new Run(token.TextOf(text))
            {
                Foreground = BrushFor(token.Kind, token.TextOf(text)),
            });
            cursor = token.Start + token.Length;
        }

        if (cursor < text.Length)
        {
            inlines.Add(new Run(text[cursor..]) { Foreground = Palette.Code });
        }
    }

    private static IBrush BrushFor(SqlTokenKind kind, string text) => kind switch
    {
        SqlTokenKind.Comment => Palette.Comment,
        SqlTokenKind.String => Palette.String,
        SqlTokenKind.Number => Palette.Number,
        SqlTokenKind.QuotedIdentifier => Palette.Identifier,
        SqlTokenKind.Word => Spelling.IsKeyword(text) ? Palette.Keyword : Palette.Code,
        _ => Palette.Code,
    };
}
