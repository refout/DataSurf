using Avalonia.Controls;
using DataSurf.Abstractions;
using DataSurf.Core.Editing;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableDocument
{
    private Button BuildInsertButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("plus", Tokens.Icon, Palette.Text),
        };
        ToolTip.SetTip(button, "插入行");
        button.Click += async (_, _) => await InsertRowAsync();
        return button;
    }

    private Button BuildDeleteButton()
    {
        var button = new Button
        {
            Classes = { "icon" },
            Content = Icons.View("minus", Tokens.Icon, Palette.Text),
        };
        ToolTip.SetTip(button, "删除选中的行");
        button.Click += async (_, _) => await DeleteSelectedRowsAsync();
        return button;
    }

    private async Task InsertRowAsync()
    {
        if (_lastResult is null)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "表还没有加载";
            return;
        }

        if (_columns.Count == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "没有读到表结构，无法插入";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var values = await InsertRowWindow.ShowAsync(owner, _schema, _table, _columns);
        if (values is null)
        {
            return;
        }

        await ApplyInsertAsync(values);
    }

    /// <summary>右键「复制行」：用当前行原值预填插入窗口，主键/自增仍留给用户改。</summary>
    private async Task DuplicateRowAsync()
    {
        if (_lastResult is null || _columns.Count == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "表还没有加载";
            return;
        }

        var index = _grid.SelectedRowIndex;
        if (index < 0 || index >= _lastResult.Rows.Count)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "先选中要复制的行";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var source = _lastResult.Rows[index];
        var initial = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < _columns.Count && i < source.Length; i++)
        {
            initial[_columns[i].Name] = source[i];
        }

        var values = await InsertRowWindow.ShowAsync(owner, _schema, _table, _columns, initial);
        if (values is null)
        {
            return;
        }

        await ApplyInsertAsync(values);
    }

    private async Task ApplyInsertAsync(IReadOnlyList<CellChange> values)
    {
        try
        {
            var plan = InsertPlanner.Plan(_schema, _table, _columns, values, SqlParameterStyle.Named, ActiveDialect);
            var outcome = await _session.ExecuteWithParametersAsync(
                plan.Sql,
                plan.Parameters,
                SqlParameterStyle.Named,
                CancellationToken.None);
            await ReloadAsync();
            _summary.Foreground = Palette.Success;
            _summary.Text = "已插入 " + Math.Max(1, outcome.AffectedRows) + " 行";
        }
        catch (ProviderException ex)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "插入失败：" + ex.Message;
        }
    }

    private async Task DeleteSelectedRowsAsync()
    {
        if (_lastResult is null || _columns.Count == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = _columns.Count == 0 ? "没有读到表结构，无法删除" : "表还没有加载";
            return;
        }

        if (_grid.SelectedRowIndex < 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "先在网格里选中要删除的行";
            return;
        }

        var indexes = _grid.SelectedRowIndexes
            .Where(index => index >= 0 && index < _lastResult.Rows.Count)
            .Distinct()
            .ToArray();
        if (indexes.Length == 0)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "没有可删除的已选行";
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var confirmed = await DropConfirmWindow.ShowAsync(
            owner,
            "删除行",
            "确认删除选中的 " + indexes.Length + " 行？",
            Key + " · 按主键定位，删除后不能撤销",
            "这次删除会直接执行，不进入待提交栏。");
        if (!confirmed)
        {
            return;
        }

        var names = _lastResult.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            foreach (var index in indexes)
            {
                var row = _lastResult.Rows[index];
                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var plan = DeletePlanner.Plan(_schema, _table, _columns, originals);
                var outcome = await _session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
            }

            await ReloadAsync();
            _summary.Foreground = Palette.Success;
            _summary.Text = "已删除 " + affected + " 行";
        }
        catch (ProviderException ex)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "删除失败：" + ex.Message;
        }
    }

    private void OnCellActivated(int column)
    {
        var result = _grid.Result;
        if (result is null || column >= result.Columns.Count)
        {
            return;
        }

        var name = result.Columns[column].Name;
        var key = _foreignKeys.FirstOrDefault(fk => fk.Column.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (key is null)
        {
            return;
        }

        var value = _grid.SelectedValue(column);
        if (value is null or DBNull)
        {
            _summary.Foreground = Palette.Muted;
            _summary.Text = name + " 为空，没有可跳转的行";
            return;
        }

        ForeignKeyJumpRequested?.Invoke(key, value);
    }


    /// <summary>双击外键单元格：请求外壳打开被引用的那张表并定位到这一行。</summary>
    public event Action<ForeignKeyInfo, object?>? ForeignKeyJumpRequested;

    /// <summary>
    /// 能不能就地改：会话不是只读、表有主键、且主键列都在当前结果里（要用它定位行）。
    /// 视图或不带主键的结果一律只读，规则与查询结果区一致。
    /// </summary>
    private void UpdateEditability(QueryResult result)
    {
        if (_grid.HasEdits)
        {
            return;
        }

        var visible = result.Columns.Select(static column => column.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var locatable = KeyColumns.Count > 0 && KeyColumns.All(visible.Contains);
        _grid.Editable = !_session.ReadOnly && locatable;
    }

    private void UpdateEditBar()
    {
        _editBar.IsVisible = _grid.HasEdits;
        _editSummary.Text = _grid.EditCount + " 处改动 · 提交前不写库";
        _undo.IsEnabled = _grid.CanUndo;
        _redo.IsEnabled = _grid.CanRedo;

        // 「立即提交更改」开启后，改动落进待提交栏即走现有提交路径回库；校验未过的改动留给用户改，不自动提交。
        if (_settings?.SubmitChangesImmediately == true && _grid.HasEdits && _grid.Issues.Count == 0 && !_committingImmediately)
        {
            _ = CommitImmediatelyAsync();
        }
    }

    private async Task CommitImmediatelyAsync()
    {
        if (_committingImmediately)
        {
            return;
        }

        _committingImmediately = true;
        try
        {
            await CommitAsync();
        }
        finally
        {
            _committingImmediately = false;
        }
    }

    /// <summary>按当前会话 provider 解析 DML 标识符引用方言。</summary>
    private SqlDialect ActiveDialect => CopyAsSql.FromProviderId(_session.Descriptor.Id);

    /// <summary>把待提交的改动逐行写成 UPDATE，成功后重新取数。</summary>
    private async Task CommitAsync()
    {
        if (!_grid.HasEdits || _lastResult is null)
        {
            return;
        }

        if (_columns.Count == 0)
        {
            _summary.Text = "没有读到表结构，无法生成 UPDATE";
            _summary.Foreground = Palette.Error;
            return;
        }

        var issues = _grid.Issues;
        if (issues.Count > 0)
        {
            // 校验未通过就不发请求，用户改到值能解析为止
            _summary.Text = "有 " + issues.Count + " 处值格式不符：" + string.Join("；", issues.Take(3));
            _summary.Foreground = Palette.Error;
            return;
        }

        var names = _lastResult.Columns.Select(static column => column.Name).ToArray();
        var affected = 0;
        try
        {
            foreach (var (row, cells) in _grid.PendingEdits())
            {
                var changes = new List<CellChange>();
                foreach (var (column, value) in cells)
                {
                    if (column >= 0 && column < names.Length)
                    {
                        changes.Add(new CellChange(names[column], value));
                    }
                }

                if (changes.Count == 0)
                {
                    continue;
                }

                var originals = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < names.Length && i < row.Length; i++)
                {
                    originals[names[i]] = row[i];
                }

                var plan = UpdatePlanner.Plan(_schema, _table, _columns, originals, changes, SqlParameterStyle.Named, ActiveDialect);
                var outcome = await _session.ExecuteWithParametersAsync(
                    plan.Sql,
                    plan.Parameters,
                    SqlParameterStyle.Named,
                    CancellationToken.None);
                affected += Math.Max(0, outcome.AffectedRows);
            }

            _grid.ClearEdits();
            UpdateEditBar();
            await ReloadAsync();
            _summary.Foreground = Palette.Success;
            _summary.Text = "已提交 " + affected + " 行修改";
        }
        catch (ProviderException ex)
        {
            _summary.Foreground = Palette.Error;
            _summary.Text = "提交失败：" + ex.Message;
        }
    }

    /// <summary>自检用：改一格，再读改动条状态。</summary>
    internal string DebugEditCell(int row, int column, object? value)
    {
        _grid.SetCellValue(row, column, value);
        UpdateEditBar();
        return "EDITS=" + _grid.EditCount + " EDITABLE=" + _grid.Editable;
    }

    /// <summary>自检用：真的提交回库。</summary>
    internal async Task<bool> DebugCommitAsync()
    {
        if (!_grid.HasEdits)
        {
            return false;
        }

        await CommitAsync();
        Console.WriteLine("TABLE_SUMMARY=" + _summary.Text);
        return !_grid.HasEdits;
    }

    /// <summary>撤销待提交改动后刷新本页改动条（外壳变更集回调走这里）。</summary>
    internal void RefreshEditBar() => UpdateEditBar();

    /// <summary>自检回读：当前待提交的单元格改动数。</summary>
    internal int PendingEditCount => _grid.EditCount;

}
