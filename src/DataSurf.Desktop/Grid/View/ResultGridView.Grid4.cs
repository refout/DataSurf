using Avalonia.Controls;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

internal sealed partial class ResultGridView
{
    /// <summary>请求外壳打开 dump（导出 INSERT）对话框。</summary>
    public event EventHandler? DumpRequested;

    /// <summary>请求外壳打开“加列”确认框并执行 ALTER TABLE。</summary>
    public event EventHandler? AddColumnRequested;

    /// <summary>请求外壳打开 CSV 导入选项并执行导入。</summary>
    public event EventHandler? ImportCsvRequested;

    /// <summary>请求打开列选项（跳过计算列/生成列）面板。</summary>
    public event EventHandler? ColumnOptionsRequested;

    private Window? OwnerWindow => TopLevel.GetTopLevel(this) as Window;

    /// <summary>Console.TableResult.EditCellAsSqlExpression：打开表达式编辑器并把结果写进当前格。</summary>
    private async Task OpenExpressionEditorAsync()
    {
        var owner = OwnerWindow;
        if (owner is null || !Editable)
        {
            StatusRequested?.Invoke(Ui.T("Grid Result Not Editable"));
            return;
        }

        var columnName = CurrentOutputColumn >= 0 && _result is not null
            ? _result.Columns[CurrentOutputColumn].Name
            : "value";
        var expression = await SqlExpressionEditorWindow.ShowAsync(owner, columnName, null);
        if (expression is not null)
        {
            SetExpressionCell(expression, Ui.T("Grid Sql Expression Written Pending"));
        }
    }

    /// <summary>Console.TableResult.OpenLocalFileAction：选择本地文件，按列类型载入内容到当前格。</summary>
    private Task OpenLocalFileAsync() => PickAndLoadFileAsync(asBlob: false);

    /// <summary>Console.TableResult.LoadFile：选择本地文件，按 BLOB 二进制载入当前格。</summary>
    private Task LoadFileAsync() => PickAndLoadFileAsync(asBlob: true);

    /// <summary>Console.TableResult.OpenWebUrlAction：录入 URL 拉取内容到当前格。</summary>
    private async Task LoadUrlAsync()
    {
        var owner = OwnerWindow;
        if (owner is null)
        {
            return;
        }

        var url = await PromptWindow.ShowAsync(owner, Ui.T("Grid Load Url Title"), Ui.T("Grid Load Url Address Label"), string.Empty, Ui.T("Grid Load Url Hint"));
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        var asText = !CellFileLoader.IsTextColumn(CurrentColumnInfo());
        var result = await CellFileLoader.LoadUrlAsync(url, asText);
        ApplyLoadResult(result);
    }

    private async Task PickAndLoadFileAsync(bool asBlob)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = asBlob ? Ui.T("Grid Load Blob To Cell") : Ui.T("Grid Load File To Cell"),
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(Ui.T("Grid All Files")) { Patterns = ["*"] },
            },
        });

        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var asText = asBlob ? false : CellFileLoader.IsTextColumn(CurrentColumnInfo());
        var result = CellFileLoader.LoadLocalFile(path, asText);
        ApplyLoadResult(result);
    }

    private void ApplyLoadResult(CellLoadResult result)
    {
        if (result.Error is not null)
        {
            StatusRequested?.Invoke(result.Error);
            return;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return;
        }

        SetCellValue(row, column, result.Value);
        StatusRequested?.Invoke(Ui.T("Grid Bytes Loaded Pending", result.Size));
    }

    private ColumnInfo? CurrentColumnInfo()
    {
        var column = CurrentColumnIndex;
        return _result is not null && column >= 0 && column < _result.Columns.Count
            ? _result.Columns[column]
            : null;
    }

    private void RaiseDump() => DumpRequested?.Invoke(this, EventArgs.Empty);

    private void RaiseAddColumn() => AddColumnRequested?.Invoke(this, EventArgs.Empty);

    private void RaiseImportCsv() => ImportCsvRequested?.Invoke(this, EventArgs.Empty);

    private void RaiseColumnOptions() => ColumnOptionsRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>工具条/自检复用：触发与右键菜单同一组事件，外壳只挂一套处理器。</summary>
    public void RequestDump() => RaiseDump();

    /// <summary>工具条/自检复用：触发与右键菜单同一组事件，外壳只挂一套处理器。</summary>
    public void RequestAddColumn() => RaiseAddColumn();

    /// <summary>工具条/自检复用：触发与右键菜单同一组事件，外壳只挂一套处理器。</summary>
    public void RequestImportCsv() => RaiseImportCsv();

    /// <summary>工具条/自检复用：触发与右键菜单同一组事件，外壳只挂一套处理器。</summary>
    public void RequestColumnOptions() => RaiseColumnOptions();


    /// <summary>第四批菜单项：表达式、文件/URL 载入、列选项、导入、加列、导出 INSERT。</summary>
    private void AddGrid4MenuItems(ContextMenu menu)
    {
        menu.Items.Add(new Separator());

        var expression = new MenuItem { Header = Ui.T("Grid Sql Expression Menu"), IsEnabled = Editable };
        var editExpression = new MenuItem { Header = Ui.T("Grid Edit As Sql Expression…") };
        editExpression.Click += async (_, _) => await OpenExpressionEditorAsync();
        var insertCurrentDate = new MenuItem { Header = Ui.T("Grid Insert Current Date Expression") };
        insertCurrentDate.Click += (_, _) => InsertCurrentDateExpression();
        var toggleExpression = new MenuItem { Header = Ui.T("Grid Toggle Expression Mode") };
        toggleExpression.Click += (_, _) => ToggleExpressionMode();
        expression.Items.Add(editExpression);
        expression.Items.Add(insertCurrentDate);
        expression.Items.Add(toggleExpression);
        menu.Items.Add(expression);

        var openLocal = new MenuItem { Header = Ui.T("Grid Open Local File…") };
        openLocal.Click += async (_, _) => await OpenLocalFileAsync();
        var loadBlob = new MenuItem { Header = Ui.T("Grid Load Blob From File…") };
        loadBlob.Click += async (_, _) => await LoadFileAsync();
        var loadUrl = new MenuItem { Header = Ui.T("Grid Load Url Menu…") };
        loadUrl.Click += async (_, _) => await LoadUrlAsync();
        menu.Items.Add(openLocal);
        menu.Items.Add(loadBlob);
        menu.Items.Add(loadUrl);

        menu.Items.Add(new Separator());
        var columnOptions = new MenuItem { Header = Ui.T("Grid Column Options…") };
        columnOptions.Click += (_, _) => RaiseColumnOptions();
        var importCsv = new MenuItem { Header = Ui.T("Grid Import Csv…") };
        importCsv.Click += (_, _) => RaiseImportCsv();
        var addColumn = new MenuItem { Header = Ui.T("Grid Add Column…") };
        addColumn.Click += (_, _) => RaiseAddColumn();
        var dump = new MenuItem { Header = Ui.T("Grid Export Insert…"), Icon = DgIcons.DumpDialog() };
        dump.Click += (_, _) => RaiseDump();
        menu.Items.Add(columnOptions);
        menu.Items.Add(importCsv);
        menu.Items.Add(addColumn);
        menu.Items.Add(dump);
    }
}
