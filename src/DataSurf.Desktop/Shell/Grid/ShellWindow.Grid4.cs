using DataSurf.Abstractions;
using DataSurf.Core.Sql;
using Avalonia.Platform.Storage;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>第四批网格动作：导出 INSERT、加列、CSV 导入、列选项的外壳协同。</summary>
internal sealed partial class ShellWindow
{
    private async Task OpenGridDumpAsync()
    {
        var grid = ActiveGrid;
        var result = grid.Result;
        if (result is null || result.Rows.Count == 0)
        {
            SetStatus("当前没有可导出的结果");
            return;
        }

        var rows = grid.SelectedRowIndexes;
        if (rows.Count == 0)
        {
            rows = Enumerable.Range(0, result.Rows.Count).ToArray();
        }

        var dialect = CopyAsSql.FromProviderId(_session?.Descriptor.Id);
        var (skipComputed, skipGenerated) = ResultColumnOptionsWindow.LoadPolicy();
        var statements = GridDumpDialog.BuildStatements(
            result, rows, grid.TargetSchema, grid.TargetTable, dialect, skipGenerated, skipComputed);
        GridDumpDialog.Show(this, string.IsNullOrEmpty(grid.TargetTable) ? "结果" : grid.TargetTable, statements);
        await Task.CompletedTask;
    }

    private void OpenCopyTableDialog()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var grid = ActiveGrid;
        var result = grid.Result;
        if (result is null || result.Rows.Count == 0)
        {
            SetStatus("当前没有可复制的结果");
            return;
        }

        var table = string.IsNullOrEmpty(grid.TargetTable) ? "ds_copy_target" : grid.TargetTable;
        CopyTableWindow.ShowFor(this, _session, table, result, CopyTableWindow.ProbeTargets());
    }

    private async Task OpenGridAddColumnAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var grid = ActiveGrid;
        var schema = string.IsNullOrEmpty(grid.TargetSchema) ? _targetSchema : grid.TargetSchema;
        var table = string.IsNullOrEmpty(grid.TargetTable) ? _targetTable : grid.TargetTable;
        if (string.IsNullOrEmpty(table))
        {
            SetStatus("当前结果没有目标表，无法加列", error: true);
            return;
        }

        var dialect = CopyAsSql.FromProviderId(_session.Descriptor.Id);
        var plan = await GridAddColumnDialog.ShowAsync(this, schema, table, dialect);
        if (plan is null)
        {
            return;
        }

        try
        {
            await _session.ExecuteAsync(plan.Ddl, CancellationToken.None);
            AppendOutput("ALTER TABLE：" + plan.Ddl);
            SetStatus("已加列 " + plan.ColumnName);
            if (CurrentTableDoc is { } document)
            {
                await document.ReloadAsync();
            }
        }
        catch (ProviderException ex)
        {
            SetStatus(ex.Message, error: true);
        }
    }

    private async Task OpenGridCsvImportAsync()
    {
        if (_session is null)
        {
            SetStatus("先连接一个数据源", error: true);
            return;
        }

        var options = await CsvImportOptionsWindow.ShowAsync(this, CsvImportOptions.Default);
        if (options is null)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择要导入的 CSV 文件",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("CSV") { Patterns = ["*.csv", "*.txt"] }],
        });
        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (string.IsNullOrEmpty(path))
        {
            SetStatus("无法读取所选文件", error: true);
            return;
        }

        var grid = ActiveGrid;
        var schema = string.IsNullOrEmpty(grid.TargetSchema) ? _targetSchema : grid.TargetSchema;
        var table = string.IsNullOrEmpty(grid.TargetTable) ? _targetTable : grid.TargetTable;
        if (string.IsNullOrEmpty(table))
        {
            SetStatus("当前结果没有目标表，无法导入", error: true);
            return;
        }

        var columns = grid.TargetColumns.Count > 0
            ? grid.TargetColumns
            : _tableColumns.Count > 0
                ? _tableColumns
                : await _session.GetColumnsAsync(schema, table, CancellationToken.None);
        var report = await GridCsvImporter.ImportAsync(
            _session, schema, table, columns, path, options, CancellationToken.None);
        if (report.Error is null)
        {
            SetStatus("已导入 " + report.Inserted + " 行");
            AppendOutput("CSV 导入：" + report.Inserted + " 行");
            if (CurrentTableDoc is { } document)
            {
                await document.ReloadAsync();
            }
        }
        else
        {
            SetStatus(report.Error, error: true);
        }
    }

    private async Task OpenGridColumnOptionsAsync()
    {
        await ResultColumnOptionsWindow.ShowAsync(this);
        await Task.CompletedTask;
    }

    /// <summary>按会话方言解析表达式函数名；未连接时退回 ANSI 原文。</summary>
    private string ResolveExpression(SqlExpressionCellValue expr) =>
        _session is null ? expr.RawSql : expr.Resolve(_session.Dialect);

    /// <summary>自检用：按 provider 与连接串直连探针库，不落已保存连接。</summary>
    internal Task DebugConnectForTestAsync(string providerId, string connectionString)
    {
        var profile = new ConnectionProfile(providerId, "grid4-probe", connectionString);
        return ConnectAsync(profile, remember: false);
    }
}
