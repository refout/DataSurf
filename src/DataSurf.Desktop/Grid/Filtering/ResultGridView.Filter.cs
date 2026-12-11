using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core.Results.GridParity;
using AvaloniaGrid = Avalonia.Controls.Grid;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>DataGrip 工具条上的“过滤行”开关：关掉后保留勾选值但不筛行。</summary>
    public bool FiltersEnabled
    {
        get => _filtersEnabled;
        set
        {
            if (_filtersEnabled == value)
            {
                return;
            }

            _filtersEnabled = value;
            RebuildRows();
            foreach (var hook in _filterHooks)
            {
                hook();
            }

            FilterChanged?.Invoke();
        }
    }

    /// <summary>筛选行（表头漏斗与条件入口）是否可见；隐藏只收起入口，不清除已存筛选。</summary>
    public bool FilterRowVisible
    {
        get => _filterRowVisible;
        set
        {
            if (_filterRowVisible == value)
            {
                return;
            }

            _filterRowVisible = value;
            foreach (var button in _headerFilters)
            {
                button.IsVisible = value;
            }

            FilterChanged?.Invoke();
        }
    }

    /// <summary>按某一列的等值过滤（外键跳转用），与文本筛选叠加。</summary>
    public bool FilterToValue(string column, object? value)
    {
        var result = _result;
        if (result is null)
        {
            return false;
        }

        var index = -1;
        for (var i = 0; i < result.Columns.Count; i++)
        {
            if (result.Columns[i].Name.Equals(column, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return false;
        }

        _valueFilters[index] = new HashSet<string>(StringComparer.Ordinal) { Format(value) };
        _suppressEdit = true;
        try
        {
            RebuildRows();
        }
        finally
        {
            _suppressEdit = false;
        }

        return _rows.Count > 0;
    }

    /// <summary>本页排序（不动数据库），只对已载入的行生效；append 追加为次级排序。</summary>
    public void SortLocal(int index, bool descending, bool append = false, SortTriggerKind kind = SortTriggerKind.Explicit)
    {
        var resolved = SortToggle.Resolve(CurrentLocalDescending(index), descending, kind);

        if (append && _localSortIndex >= 0 && index != _localSortIndex)
        {
            var existing = _localSortMore.FindIndex(pair => pair.Index == index);
            if (existing >= 0)
            {
                _localSortMore[existing] = (index, resolved);
            }
            else
            {
                _localSortMore.Add((index, resolved));
            }
        }
        else
        {
            _localSortIndex = index;
            _localSortDesc = resolved;
            _localSortMore.Clear();
        }

        RebuildRows();
        FilterChanged?.Invoke();
        StatusRequested?.Invoke(Ui.T("Grid Local Sort Status", LocalSortText()));
    }

    private bool? CurrentLocalDescending(int index)
    {
        if (_localSortIndex == index)
        {
            return _localSortDesc;
        }

        var match = _localSortMore.Find(pair => pair.Index == index);
        return match.Index == index ? match.Desc : null;
    }

    public bool IsLocalSorted(int index) =>
        _localSortIndex == index || _localSortMore.Any(pair => pair.Index == index);

    /// <summary>当前本地排序的描述，按生效顺序。</summary>
    public string LocalSortText()
    {
        if (_localSortIndex < 0)
        {
            return Ui.T("Grid Local Sort None");
        }

        var parts = new List<string> { ColumnNameAt(_localSortIndex) + (_localSortDesc ? Ui.T("Grid Local Sort Desc Suffix") : Ui.T("Grid Local Sort Asc Suffix")) };
        parts.AddRange(_localSortMore.Select(pair =>
            ColumnNameAt(pair.Index) + (pair.Desc ? Ui.T("Grid Local Sort Desc Suffix") : Ui.T("Grid Local Sort Asc Suffix"))));
        return string.Join(Ui.T("Grid Local Sort Separator"), parts);
    }

    public void AddLocalSort(int index, bool descending, SortTriggerKind kind = SortTriggerKind.Explicit)
        => SortLocal(index, descending, append: true, kind);

    /// <summary>某列在“已载入的行里”命中多少行，供列头显示命中数。</summary>
    public int ColumnHitCount(int index)
    {
        if (_result is null)
        {
            return 0;
        }

        var count = 0;
        foreach (var values in _result.Rows)
        {
            if (!PassesTextFilter(values, _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            {
                continue;
            }

            if (!PassesColumnFilters(values))
            {
                continue;
            }

            count++;
        }

        return count;
    }

    public void SetValueFilter(int index, IEnumerable<string>? allowed)
    {
        if (allowed is null)
        {
            _valueFilters.Remove(index);
        }
        else
        {
            _valueFilters[index] = new HashSet<string>(allowed, StringComparer.Ordinal);
        }

        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
    }

    public bool HasValueFilter(int index) => _valueFilters.ContainsKey(index);

    /// <summary>按某一列记录的本地筛选器变体；未记录回退 <see cref="ColumnFilterMode.Equals"/>。</summary>
    private readonly Dictionary<int, ColumnFilterMode> _filterModes = new();    /// <summary>取某列当前筛选变体；未记录返回 <see cref="ColumnFilterMode.Equals"/>。</summary>
    public ColumnFilterMode FilterModeAt(int index) =>
        _filterModes.TryGetValue(index, out var mode) ? mode : ColumnFilterMode.Equals;

    /// <summary>写入某列筛选变体；只切换走哪条既有筛选链，不另起查询拼接。</summary>
    public void SetFilterMode(int index, ColumnFilterMode mode)
    {
        if (index < 0 || index >= ColumnCount)
        {
            return;
        }

        _filterModes[index] = mode;
        FilterChanged?.Invoke();
    }

    /// <summary>本页是否还有额外筛选/排序，仅影响提示文案。</summary>
    public bool HasLocalView => _filter.Length > 0 || (_filtersEnabled && _valueFilters.Count > 0) || _localSortIndex >= 0;

    private bool PassesColumnFilters(object?[] values)
    {
        if (!_filtersEnabled)
        {
            return true;
        }

        foreach (var (index, allowed) in _valueFilters)
        {
            if (index >= values.Length || !allowed.Contains(Format(values[index])))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>按列录入的条件逐列比对：谓词形态走共享表达式引擎，非谓词退回既有大小写不敏感包含。</summary>
    private bool PassesColumnConditions(object?[] values)
    {
        if (!_filtersEnabled || _result is null)
        {
            return true;
        }

        foreach (var (index, condition) in _columnConditions)
        {
            if (index >= values.Length)
            {
                return false;
            }

            var expression = ExpressionFilter.Parse(condition, _result.Columns);
            if (expression.IsPredicate)
            {
                if (!ExpressionFilter.Matches(expression, _result.Columns, values))
                {
                    return false;
                }
            }
            else if (!Format(values[index]).Contains(condition, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// DataGrip 风格的单层筛选浮层：一个背景、一条边框、统一 12px 内边距；
    /// 条件输入、值列表（带搜索）、全选/清空、应用/取消。勾选与条件先落在工作副本上，
    /// 点应用才写回本列筛选；取消丢弃工作副本。
    /// </summary>
    private Control BuildValueFilterPanel(int index, string columnName, Flyout? flyout)
    {
        var counts = ValueCounts(index);
        var countByValue = counts.ToDictionary(static pair => pair.Value, static pair => pair.Count, StringComparer.Ordinal);
        // 打开时默认全勾：取消某个值才开始筛，全部勾回来就清掉该列筛选。
        var selected = HasValueFilter(index)
            ? new HashSet<string>(_valueFilters[index], StringComparer.Ordinal)
            : new HashSet<string>(counts.Select(static pair => pair.Value), StringComparer.Ordinal);

        var rows = new List<(string Value, CheckBox Box, Control Row)>();
        var list = new StackPanel { Spacing = 0 };
        var empty = new TextBlock
        {
            Text = Ui.T("Grid Filter No Match Value"),
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(8, 12, 8, 12),
            IsVisible = false,
        };

        // 表头两列：值 / 计数。
        var filterHeader = new AvaloniaGrid
        {
            ColumnDefinitions = new ColumnDefinitions("26,*,54"),
            Height = 24,
        };
        var headerValue = new TextBlock
        {
            Text = FilterPopupSpec.ValueHeader,
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var headerCount = new TextBlock
        {
            Text = FilterPopupSpec.CountHeader,
            FontSize = 11,
            Foreground = Palette.Faint,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AvaloniaGrid.SetColumn(headerValue, 1);
        filterHeader.Children.Add(headerValue);
        AvaloniaGrid.SetColumn(headerCount, 2);
        filterHeader.Children.Add(headerCount);

        var matchedLabel = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var hintLabel = new TextBlock
        {
            Text = FilterPopupSpec.SelectHint,
            FontSize = 11,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        };

        void RefreshMatched()
        {
            var matched = rows
                .Where(pair => pair.Box.IsChecked == true)
                .Sum(pair => countByValue.TryGetValue(pair.Value, out var count) ? count : 0);
            matchedLabel.Text = FilterPopupSpec.Matched(matched);
            hintLabel.IsVisible = matched == 0;
        }

        foreach (var (value, count) in counts)
        {
            var box = new CheckBox
            {
                IsChecked = selected.Contains(value),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0),
            };

            var text = new TextBlock
            {
                Text = value,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            ToolTip.SetTip(text, value);
            var number = new TextBlock
            {
                Text = count.ToString(CultureInfo.InvariantCulture),
                FontSize = 11,
                Foreground = Palette.Faint,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var row = new AvaloniaGrid
            {
                ColumnDefinitions = new ColumnDefinitions("26,*,54"),
                Height = 28,
            };
            AvaloniaGrid.SetColumn(box, 0);
            row.Children.Add(box);
            AvaloniaGrid.SetColumn(text, 1);
            row.Children.Add(text);
            AvaloniaGrid.SetColumn(number, 2);
            row.Children.Add(number);

            var captured = value;
            box.IsCheckedChanged += (_, _) =>
            {
                var keep = rows.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Value).ToArray();
                SetValueFilter(index, keep.Length == 0 || keep.Length == counts.Count ? null : keep);
                RefreshMatched();
            };

            rows.Add((captured, box, row));
            list.Children.Add(row);
        }

        RefreshMatched();

        var scroller = new ScrollViewer
        {
            Content = list,
            MaxHeight = 320,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        // 变体选择：等于（取值精确匹配）/ 包含（子串）/ 自定义（条件编辑对话框）。
        var modes = FilterModeCatalog.Modes;
        var modeBox = new ComboBox
        {
            ItemsSource = modes.Select(mode => Ui.T(FilterModeCatalog.HeaderKey(mode))).ToArray(),
            SelectedIndex = (int)FilterModeAt(index),
            Margin = new Thickness(0, 0, 0, 8),
        };

        var containsBox = new TextBox
        {
            Text = _columnConditions.TryGetValue(index, out var condition) ? condition : string.Empty,
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 4),
            PlaceholderText = Ui.T("Grid Filter Contains Watermark"),
        };
        containsBox.TextChanged += (_, _) => SetColumnCondition(index, containsBox.Text);

        var customHint = new TextBlock
        {
            Text = Ui.T("Grid Filter Mode Custom Hint"),
            FontSize = 11,
            Foreground = Palette.Faint,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };
        var customButton = new Button
        {
            Content = Ui.T("Grid Filter Mode Custom"),
            MinWidth = 88,
        };
        customButton.Click += async (_, _) => await EditFilterCriteriaAsync();

        var equalsBody = new StackPanel
        {
            Spacing = 8,
            Children = { filterHeader, scroller, empty, matchedLabel, hintLabel },
        };
        var containsBody = new StackPanel { Children = { containsBox } };
        var customBody = new StackPanel { Children = { customHint, customButton } };

        void ApplyModeVisibility()
        {
            var mode = FilterModeAt(index);
            equalsBody.IsVisible = mode == ColumnFilterMode.Equals;
            containsBody.IsVisible = mode == ColumnFilterMode.Contains;
            customBody.IsVisible = mode == ColumnFilterMode.Custom;
        }

        modeBox.SelectionChanged += (_, _) =>
        {
            var picked = modeBox.SelectedIndex >= 0 ? (ColumnFilterMode)modeBox.SelectedIndex : ColumnFilterMode.Equals;
            SetFilterMode(index, picked);
            ApplyModeVisibility();
        };

        ApplyModeVisibility();

        return new Border
        {
            Width = FilterPopupSpec.Width,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            BoxShadow = BoxShadows.Parse("0 8 24 0 #33000000"),
            Padding = new Thickness(10),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = FilterPopupSpec.Title(columnName),
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    modeBox,
                    equalsBody,
                    containsBody,
                    customBody,
                },
            },
        };
    }

    private void FillValueFilter(MenuFlyout flyout, int index)
    {
        flyout.Items.Clear();
        var values = DistinctValues(index);
        var allowed = HasValueFilter(index) ? _valueFilters[index] : new HashSet<string>(values, StringComparer.Ordinal);

        var boxes = new List<(CheckBox Box, string Value)>();

        void Apply()
        {
            var keep = boxes.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Value).ToArray();
            SetValueFilter(index, keep.Length == values.Count ? null : keep);
        }

        var all = new MenuItem { Header = Ui.T("Select All") };
        all.Click += (_, _) =>
        {
            foreach (var (box, _) in boxes)
            {
                box.IsChecked = true;
            }
        };
        var none = new MenuItem { Header = Ui.T("Select None") };
        none.Click += (_, _) =>
        {
            foreach (var (box, _) in boxes)
            {
                box.IsChecked = false;
            }
        };
        flyout.Items.Add(all);
        flyout.Items.Add(none);
        flyout.Items.Add(new Separator());

        foreach (var value in values)
        {
            var box = new CheckBox
            {
                Content = value.Length > 40 ? value[..40] + "…" : value,
                IsChecked = allowed.Contains(value),
                Margin = new Thickness(0, 1, 0, 1),
            };
            boxes.Add((box, value));
            box.IsCheckedChanged += (_, _) => Apply();
            flyout.Items.Add(new MenuItem { Header = box });
        }

        flyout.Items.Add(new Separator());
        var sortAsc = new MenuItem { Header = Ui.T("Grid Local Sort Ascending") };
        sortAsc.Click += (_, _) =>
        {
            SortLocal(index, false);
            FilterChanged?.Invoke();
        };
        var sortDesc = new MenuItem { Header = Ui.T("Grid Local Sort Descending") };
        sortDesc.Click += (_, _) =>
        {
            SortLocal(index, true);
            FilterChanged?.Invoke();
        };
        flyout.Items.Add(sortAsc);
        flyout.Items.Add(sortDesc);
        var sortAppendAsc = new MenuItem { Header = Ui.T("Grid Local Sort Append Ascending") };
        sortAppendAsc.Click += (_, _) => AddLocalSort(index, false);
        var sortAppendDesc = new MenuItem { Header = Ui.T("Grid Local Sort Append Descending") };
        sortAppendDesc.Click += (_, _) => AddLocalSort(index, true);
        flyout.Items.Add(sortAppendAsc);
        flyout.Items.Add(sortAppendDesc);

        var clear = new MenuItem { Header = Ui.T("Grid Filter Clear This Column") };
        clear.Click += (_, _) => SetValueFilter(index, null);
        flyout.Items.Add(clear);
    }

    /// <summary>自检：把一列的表头筛选浮层内容取出来，供离线截图。</summary>
    internal Control DebugFilterPanel(int index) =>
        BuildValueFilterPanel(index, index >= 0 && index < ColumnNames.Count ? ColumnNames[index] : "column", null);

    /// <summary>自检：打开某列表头的筛选浮层，锚定到漏斗按钮上。</summary>
    internal bool DebugOpenHeaderFilter(int index)
    {
        if (index < 0 || index >= _headerFilters.Count || _headerFilters[index].Flyout is not { } flyout)
        {
            return false;
        }

        flyout.ShowAt(_headerFilters[index]);
        return flyout.IsOpen;
    }

    /// <summary>自检：关闭某列已打开的筛选浮层。</summary>
    internal void DebugCloseHeaderFilter(int index)
    {
        if (index < 0 || index >= _headerFilters.Count || _headerFilters[index].Flyout is not { IsOpen: true } flyout)
        {
            return;
        }

        flyout.Hide();
    }

    /// <summary>自检：在已打开的表头筛选浮层里勾一个值，验证勾选真的会筛行。</summary>
    internal bool DebugCheckHeaderFilterValue(string value)
    {
        foreach (var filterButton in _headerFilters)
        {
            if (filterButton.Flyout is not Flyout { IsOpen: true } flyout
                || flyout.Content is not Control panel)
            {
                continue;
            }

            var boxes = panel.GetVisualDescendants().OfType<CheckBox>().ToArray();
            var target = boxes.FirstOrDefault(box =>
                box.Parent is AvaloniaGrid row
                && row.Children.OfType<TextBlock>().FirstOrDefault()?.Text == value);
            if (target is null)
            {
                continue;
            }

            foreach (var box in boxes)
            {
                box.IsChecked = ReferenceEquals(box, target);
            }

            return true;
        }

        return false;
    }

    /// <summary>本页筛选：空格分隔的每个词都要落在某一列里；只筛已载入的行，不重新查库。</summary>
    public void SetFilter(string? text)
    {
        var next = text ?? string.Empty;
        if (string.Equals(_filter, next, StringComparison.Ordinal))
        {
            return;
        }

        _filter = next;
        _expression = ExpressionFilter.Parse(next, _result?.Columns ?? Array.Empty<ColumnInfo>());
        _suppressEdit = true;
        try
        {
            RebuildRows();
        }
        finally
        {
            _suppressEdit = false;
        }

        EditsChanged?.Invoke();
    }

    /// <summary>整表重置：清筛选、本地排序、隐藏列、冻结与列宽，回到刚加载的样子。</summary>
    public void ResetView()
    {
        _filter = string.Empty;
        _expression = PredicateExpression.NonPredicate;
        _valueFilters.Clear();
        _columnConditions.Clear();
        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
        _suppressEdit = true;
        try
        {
            RebuildRows();
        }
        finally
        {
            _suppressEdit = false;
        }

        ShowAllColumns();
        ResetColumnWidths();
        _grid.FrozenColumnCount = 0;
        EditsChanged?.Invoke();
        StatusRequested?.Invoke(Ui.T("Grid View Reset"));
    }

    /// <summary>清掉本页筛选、取值筛选与本地排序；新执行的结果从干净状态开始。</summary>
    public void ClearLocalView()
    {
        _filter = string.Empty;
        _expression = PredicateExpression.NonPredicate;
        _valueFilters.Clear();
        _columnConditions.Clear();
        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
    }

    private void FilterCurrentValue(bool exclude)
    {
        if (!TryGetCurrentCell(out var column, out var value) || CurrentOutputColumn < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Locate Result Cell First"));
            return;
        }

        var text = Format(value);
        var all = _result is null || CurrentOutputColumn >= _result.Columns.Count
            ? new[] { text }
            : _result.Rows.Select(row => Format(row[CurrentOutputColumn]))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        var allowed = exclude
            ? all.Where(item => !string.Equals(item, text, StringComparison.Ordinal))
            : new[] { text };
        SetValueFilter(CurrentOutputColumn, allowed);
        StatusRequested?.Invoke(Ui.T(exclude ? "Grid Filter Excluded" : "Grid Filter Kept", column, text));
    }

    private void ClearCurrentColumnFilter()
    {
        var index = CurrentColumnIndex;
        if (index < 0 || !HasValueFilter(index))
        {
            StatusRequested?.Invoke(Ui.T("Grid Column No Filter"));
            return;
        }

        SetValueFilter(index, null);
        StatusRequested?.Invoke(Ui.T("Grid Current Column Filter Cleared"));
    }

    private void ClearAllFilters()
    {
        if (_valueFilters.Count == 0 && _filter.Length == 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid No Filter"));
            return;
        }

        _valueFilters.Clear();
        _columnConditions.Clear();
        _filter = string.Empty;
        _expression = PredicateExpression.NonPredicate;
        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
        StatusRequested?.Invoke(Ui.T("Grid All Filters Cleared"));
    }

    private void SortCurrentColumn(bool descending)
    {
        var column = CurrentColumnIndex;
        if (column >= 0)
        {
            SortDirectionRequested?.Invoke(column, descending, SortTriggerKind.Explicit);
        }
    }

    private void FilterByCurrentCell()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return;
        }

        var value = SelectedValue(column);
        SetValueFilter(column, new[] { Format(value) });
        StatusRequested?.Invoke(Ui.T("Grid Filter Show Only", ColumnNameAt(column), Format(value)));
    }

    /// <summary>给某一列录入本地包含条件；传 null 或空串清除该列条件。</summary>
    public void SetColumnCondition(int index, string? condition)
    {
        if (_result is null || index < 0 || index >= _result.Columns.Count)
        {
            return;
        }

        var next = condition?.Trim();
        if (string.IsNullOrEmpty(next))
        {
            _columnConditions.Remove(index);
        }
        else
        {
            _columnConditions[index] = next;
        }

        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
    }

    /// <summary>重新执行前快照列别名，重载后按下标还原。</summary>
    public IReadOnlyList<(int Index, string Alias)> AliasEntries() =>
        _aliases.Select(static pair => (pair.Key, pair.Value)).ToArray();

    /// <summary>重新执行前快照取值筛选，重载后还原。</summary>
    public IReadOnlyList<(int Index, IReadOnlyList<string> Allowed)> SnapshotValueFilters() =>
        _valueFilters
            .Select(static pair => (pair.Key, (IReadOnlyList<string>)pair.Value.ToArray()))
            .ToArray();

    /// <summary>重新执行前快照按列条件，重载后还原。</summary>
    public IReadOnlyList<(int Index, string Condition)> SnapshotColumnConditions() =>
        _columnConditions.Select(static pair => (pair.Key, pair.Value)).ToArray();

    /// <summary>清除本页排序，恢复查询返回的原始行顺序。</summary>
    public void ClearLocalSort()
    {
        if (_localSortIndex < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid No Local Sort"));
            return;
        }

        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
        RebuildRows();
        FilterChanged?.Invoke();
        StatusRequested?.Invoke(Ui.T("Grid Local Sort Cleared"));
    }

    /// <summary>
    /// 文本筛选命中判定：谓词形态走表达式引擎，否则退回整行子串匹配（向后兼容）。
    /// </summary>
    private bool PassesTextFilter(object?[] values, string[] tokens)
    {
        if (_expression.IsPredicate)
        {
            return _result is not null && ExpressionFilter.Matches(_expression, _result.Columns, values);
        }

        return Passes(values, tokens);
    }

    private static bool Passes(object?[] values, string[] tokens)
    {
        foreach (var token in tokens)
        {
            var hit = false;
            foreach (var value in values)
            {
                if (Format(value).Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    hit = true;
                    break;
                }
            }

            if (!hit)
            {
                return false;
            }
        }

        return true;
    }
}
