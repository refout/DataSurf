using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Editor.Table;

internal sealed partial class TableEditorWindow
{

    private string? Validate()
    {
        if (!_loaded)
        {
            return _loadError ?? "结构尚未加载";
        }

        if (string.IsNullOrWhiteSpace(_draft.Name))
        {
            return "表名不能为空";
        }

        if (_create && _draft.Columns.Count == 0)
        {
            return "至少添加一列";
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in _draft.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Name))
            {
                return "列名不能为空";
            }

            if (string.IsNullOrWhiteSpace(column.DataType))
            {
                return "列 " + column.Name + " 缺少数据类型";
            }

            if (!names.Add(column.Name))
            {
                return "列名重复：" + column.Name;
            }
        }

        if (_draft.Keys.Count(key => key.Primary) > 1)
        {
            return "只能有一个主键";
        }

        foreach (var key in _draft.Keys)
        {
            if (key.Columns.Count == 0)
            {
                return "键 " + key.Name + " 没有列";
            }

            if (key.Columns.Any(column => !names.Contains(column)))
            {
                return "键 " + key.Name + " 引用了不存在的列";
            }
        }

        foreach (var index in _draft.Indexes)
        {
            if (index.Columns.Count == 0)
            {
                return "索引 " + index.Name + " 没有列";
            }

            if (index.Columns.Any(column => !names.Contains(column)))
            {
                return "索引 " + index.Name + " 引用了不存在的列";
            }
        }

        foreach (var key in _draft.ForeignKeys)
        {
            if (key.Pairs.Count == 0 || string.IsNullOrWhiteSpace(key.RefTable))
            {
                return "外键 " + key.Name + " 没有目标";
            }

            if (key.Pairs.Any(pair => !names.Contains(pair.Column)))
            {
                return "外键 " + key.Name + " 引用了不存在的列";
            }

            if (key.Pairs.Any(pair => string.IsNullOrWhiteSpace(pair.RefColumn)))
            {
                return "外键 " + key.Name + " 缺少目标列";
            }
        }

        foreach (var check in _draft.Checks)
        {
            if (string.IsNullOrWhiteSpace(check.Expression))
            {
                return "检查 " + check.Name + " 缺少表达式";
            }
        }

        return null;
    }

    private async Task ConfirmAsync()
    {
        if (_busy)
        {
            return;
        }

        var error = Validate();
        if (error is not null)
        {
            ShowError(error);
            return;
        }

        IReadOnlyList<string> statements;
        try
        {
            statements = BuildStatements();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            return;
        }

        if (statements.Count == 0)
        {
            Close(true);
            return;
        }

        if (!_create && !await IsStillCurrentAsync())
        {
            ShowError("表结构已被其他会话修改，请关闭后重新打开");
            return;
        }

        _busy = true;
        _ok.IsEnabled = false;
        _error.IsVisible = false;
        try
        {
            await ExecuteStatementsAsync(statements);
            Close(true);
        }
        catch (Exception ex)
        {
            ShowError("执行失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            _ok.IsEnabled = !_readOnly;
        }
    }

    /// <summary>table.structure.editor.apply：独立的应用动作入口，等价于“确定”按钮。</summary>
    internal Task ApplyAsync() => ConfirmAsync();

    /// <summary>自检 / 无人值守提交入口，复用同一套校验与执行链路。</summary>
    internal Task SubmitForDebugAsync() => ConfirmAsync();

    private async Task ExecuteStatementsAsync(IReadOnlyList<string> statements)
    {
        var began = false;
        try
        {
            await _session.BeginAsync(CancellationToken.None);
            began = true;
        }
        catch (ProviderException)
        {
            // SQLite / 只支持单语句的 provider 没有显式事务时，按顺序执行。
        }

        try
        {
            foreach (var statement in statements)
            {
                await _session.ExecuteAsync(statement, CancellationToken.None);
            }

            if (began)
            {
                await _session.CommitAsync(CancellationToken.None);
            }
        }
        catch
        {
            if (began)
            {
                try
                {
                    await _session.RollbackAsync(CancellationToken.None);
                }
                catch (Exception)
                {
                    // 回滚失败不能掩盖原始错误。
                }
            }

            throw;
        }
    }

    private async Task<bool> IsStillCurrentAsync()
    {
        try
        {
            var columns = await _session.GetColumnsAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            var indexes = await _session.GetIndexesAsync(_draft.OriginalSchema, _draft.OriginalName, CancellationToken.None);
            var foreignKeys = await _session.GetForeignKeysAsync(
                _draft.OriginalSchema,
                _draft.OriginalName,
                CancellationToken.None);
            return _fingerprint.Equals(Fingerprint(columns, indexes, foreignKeys), StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static string Fingerprint(
        IReadOnlyList<ColumnInfo> columns,
        IReadOnlyList<IndexInfo> indexes,
        IReadOnlyList<ForeignKeyInfo> foreignKeys)
    {
        var text = SchemaDiff.Fingerprint(columns, indexes)
                   + "|" + string.Join(";", foreignKeys
                       .OrderBy(key => key.Name, StringComparer.Ordinal)
                       .ThenBy(key => key.Column, StringComparer.Ordinal)
                       .Select(key => key.Name + ":" + key.Column + ">" + key.RefTable + "." + key.RefColumn));
        return text;
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }
}
