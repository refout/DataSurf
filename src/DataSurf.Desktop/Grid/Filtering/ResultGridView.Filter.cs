using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaGrid = Avalonia.Controls.Grid;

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
    public void SortLocal(int index, bool descending, bool append = false)
    {
        if (append && _localSortIndex >= 0 && index != _localSortIndex)
        {
            var existing = _localSortMore.FindIndex(pair => pair.Index == index);
            if (existing >= 0)
            {
                _localSortMore[existing] = (index, descending);
            }
            else
            {
                _localSortMore.Add((index, descending));
            }
        }
        else
        {
            _localSortIndex = index;
            _localSortDesc = descending;
            _localSortMore.Clear();
        }

        RebuildRows();
        FilterChanged?.Invoke();
        StatusRequested?.Invoke("本页排序：" + LocalSortText());
    }

    public bool IsLocalSorted(int index) =>
        _localSortIndex == index || _localSortMore.Any(pair => pair.Index == index);

    /// <summary>当前本地排序的描述，按生效顺序。</summary>
    public string LocalSortText()
    {
        if (_localSortIndex < 0)
        {
            return "无";
        }

        var parts = new List<string> { ColumnNameAt(_localSortIndex) + (_localSortDesc ? " 降序" : " 升序") };
        parts.AddRange(_localSortMore.Select(pair =>
            ColumnNameAt(pair.Index) + (pair.Desc ? " 降序" : " 升序")));
        return string.Join("，", parts);
    }

    public void AddLocalSort(int index, bool descending) => SortLocal(index, descending, append: true);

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
            if (!Passes(values, _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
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

    /// <summary>按列录入的包含条件逐列比对；筛选行关闭时同样不生效。</summary>
    private bool PassesColumnConditions(object?[] values)
    {
        if (!_filtersEnabled)
        {
            return true;
        }

        foreach (var (index, condition) in _columnConditions)
        {
            if (index >= values.Length)
            {
                return false;
            }

            if (!Format(values[index]).Contains(condition, StringComparison.OrdinalIgnoreCase))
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
        // 打开时默认全勾：取消某个值才开始筛，全部勾回来就清掉该列筛选。
        var selected = HasValueFilter(index)
            ? new HashSet<string>(_valueFilters[index], StringComparer.Ordinal)
            : new HashSet<string>(counts.Select(static pair => pair.Value), StringComparer.Ordinal);
        var condition = _columnConditions.TryGetValue(index, out var existing) ? existing : string.Empty;

        var rows = new List<(string Value, CheckBox Box, Control Row)>();
        var list = new StackPanel { Spacing = 0 };
        var empty = new TextBlock
        {
            Text = "没有匹配的值",
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(8, 12, 8, 12),
            IsVisible = false,
        };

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

            rows.Add((value, box, row));
            list.Children.Add(row);
        }

        var conditionBox = new TextBox
        {
            Height = 28,
            Text = condition,
            PlaceholderText = "条件（包含）",
            Padding = new Thickness(8, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        var search = new TextBox
        {
            Height = 28,
            PlaceholderText = "搜索值",
            Padding = new Thickness(28, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        var searchIcon = Icons.View("search", 16, Palette.Faint);
        searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
        searchIcon.VerticalAlignment = VerticalAlignment.Center;
        searchIcon.Margin = new Thickness(8, 0, 0, 0);
        searchIcon.IsHitTestVisible = false;
        var searchBox = new Panel { Children = { search, searchIcon } };
        search.TextChanged += (_, _) =>
        {
            var query = (search.Text ?? string.Empty).Trim();
            var any = false;
            foreach (var (value, _, row) in rows)
            {
                var visible = query.Length == 0 || value.Contains(query, StringComparison.OrdinalIgnoreCase);
                row.IsVisible = visible;
                any |= visible;
            }

            empty.IsVisible = !any;
        };

        var scroller = new ScrollViewer
        {
            Content = list,
            MaxHeight = 320,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        void Close() => flyout?.Hide();

        void Apply()
        {
            var keep = rows.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Value).ToArray();
            SetValueFilter(index, keep.Length == 0 || keep.Length == counts.Count ? null : keep);
            SetColumnCondition(index, conditionBox.Text);
            Close();
        }

        var selectAll = new Button
        {
            Content = "全选",
            Height = 28,
            MinWidth = 72,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        selectAll.Click += (_, _) =>
        {
            foreach (var (_, box, _) in rows)
            {
                box.IsChecked = true;
            }
        };
        var clearAll = new Button
        {
            Content = "清空",
            Height = 28,
            MinWidth = 72,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        clearAll.Click += (_, _) =>
        {
            foreach (var (_, box, _) in rows)
            {
                box.IsChecked = false;
            }
        };
        var cancel = new Button
        {
            Content = "取消",
            Height = 28,
            MinWidth = 72,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        cancel.Click += (_, _) => Close();
        var apply = new Button
        {
            Content = "应用",
            Height = 28,
            MinWidth = 72,
            IsDefault = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        apply.Click += (_, _) => Apply();

        var leftGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { selectAll, clearAll },
        };
        var rightGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, apply },
        };
        var footer = new DockPanel
        {
            LastChildFill = false,
            Children = { leftGroup, rightGroup },
        };
        DockPanel.SetDock(leftGroup, Dock.Left);
        DockPanel.SetDock(rightGroup, Dock.Right);

        return new Border
        {
            Width = 420,
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            BoxShadow = BoxShadows.Parse("0 8 24 0 #33000000"),
            Padding = new Thickness(12),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = columnName,
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    conditionBox,
                    searchBox,
                    scroller,
                    empty,
                    footer,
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

        var all = new MenuItem { Header = "全选" };
        all.Click += (_, _) =>
        {
            foreach (var (box, _) in boxes)
            {
                box.IsChecked = true;
            }
        };
        var none = new MenuItem { Header = "全不选" };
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
        var sortAsc = new MenuItem { Header = "本页升序（不重查）" };
        sortAsc.Click += (_, _) =>
        {
            SortLocal(index, false);
            FilterChanged?.Invoke();
        };
        var sortDesc = new MenuItem { Header = "本页降序（不重查）" };
        sortDesc.Click += (_, _) =>
        {
            SortLocal(index, true);
            FilterChanged?.Invoke();
        };
        flyout.Items.Add(sortAsc);
        flyout.Items.Add(sortDesc);
        var sortAppendAsc = new MenuItem { Header = "追加本页升序" };
        sortAppendAsc.Click += (_, _) => AddLocalSort(index, false);
        var sortAppendDesc = new MenuItem { Header = "追加本页降序" };
        sortAppendDesc.Click += (_, _) => AddLocalSort(index, true);
        flyout.Items.Add(sortAppendAsc);
        flyout.Items.Add(sortAppendDesc);

        var clear = new MenuItem { Header = "清除本列筛选" };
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
        StatusRequested?.Invoke("已重置视图");
    }

    /// <summary>清掉本页筛选、取值筛选与本地排序；新执行的结果从干净状态开始。</summary>
    public void ClearLocalView()
    {
        _filter = string.Empty;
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
            StatusRequested?.Invoke("先定位到有结果的单元格");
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
        StatusRequested?.Invoke((exclude ? "已排除 " : "只保留 ") + column + " = " + text);
    }

    private void ClearCurrentColumnFilter()
    {
        var index = CurrentColumnIndex;
        if (index < 0 || !HasValueFilter(index))
        {
            StatusRequested?.Invoke("当前列没有筛选");
            return;
        }

        SetValueFilter(index, null);
        StatusRequested?.Invoke("已清除当前列筛选");
    }

    private void ClearAllFilters()
    {
        if (_valueFilters.Count == 0 && _filter.Length == 0)
        {
            StatusRequested?.Invoke("没有筛选");
            return;
        }

        _valueFilters.Clear();
        _columnConditions.Clear();
        _filter = string.Empty;
        RebuildRows();
        foreach (var hook in _filterHooks)
        {
            hook();
        }

        FilterChanged?.Invoke();
        StatusRequested?.Invoke("已清除全部筛选");
    }

    private void SortCurrentColumn(bool descending)
    {
        var column = CurrentColumnIndex;
        if (column >= 0)
        {
            SortDirectionRequested?.Invoke(column, descending);
        }
    }

    private void FilterByCurrentCell()
    {
        var column = CurrentColumnIndex;
        if (column < 0)
        {
            StatusRequested?.Invoke("先选中一个单元格");
            return;
        }

        var value = SelectedValue(column);
        SetValueFilter(column, new[] { Format(value) });
        StatusRequested?.Invoke("只显示 " + ColumnNameAt(column) + " = " + Format(value));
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
            StatusRequested?.Invoke("当前没有本地排序");
            return;
        }

        _localSortIndex = -1;
        _localSortDesc = false;
        _localSortMore.Clear();
        RebuildRows();
        FilterChanged?.Invoke();
        StatusRequested?.Invoke("已清除本地排序");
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
