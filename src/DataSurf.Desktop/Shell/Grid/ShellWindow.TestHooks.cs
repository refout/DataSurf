using DataSurf.Abstractions;
using DataSurf.Core.Sql;
using Avalonia.Controls;

namespace DataSurf.Desktop.Shell.Chrome;

internal sealed partial class ShellWindow
{
    /// <summary>自检用：按 provider 与连接串直连探针库，不落已保存连接。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task DebugConnectForTestAsync(string providerId, string connectionString)
    {
        var profile = new ConnectionProfile(providerId, "grid4-probe", connectionString);
        return ConnectAsync(profile, remember: false);
    }

    /// <summary>自检用：切到结果区的某一页，截图核对页签选中态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowResultTabForTest(string tab) =>
        ShowResultTab(tab.Equals("output", StringComparison.OrdinalIgnoreCase)
            ? ResultTab.Output
            : tab.Equals("plan", StringComparison.OrdinalIgnoreCase)
                ? ResultTab.Plan
                : ResultTab.Data);

    /// <summary>自检：造两份计划打开对比窗口。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowPlanCompareForTest()
    {
        _previousPlan = ("select * from users where status='active'",
            "Seq Scan on users  (cost=0.00..1.10 rows=10 width=40)\n  Filter: (status = 'active'::text)\n  Buffers: shared hit=1");
        _lastPlan = ("select * from users where id=1",
            "Index Scan using users_pkey on users  (cost=0.00..8.30 rows=1 width=40)\n  Index Cond: (id = 1)\n  Buffers: shared hit=3");
        ComparePlans();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal string PlanCompareSummaryForTest()
    {
        if (_previousPlan is not { } left || _lastPlan is not { } right)
        {
            return "none";
        }

        var lines = PlanCompareWindow.Build(left.Text, right.Text);
        return "both=" + lines.Count(line => line.Side == PlanSide.Both)
               + " left=" + lines.Count(line => line.Side == PlanSide.Left)
               + " right=" + lines.Count(line => line.Side == PlanSide.Right);
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal Window? PlanCompareWindowForTest() => _planCompareWindow;

    /// <summary>自检：造两个结果集比较，验证差异分类与只读窗口。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Task RunCompareForTestAsync()
    {
        ColumnInfo[] columns =
        [
            new ColumnInfo("id", "bigint", false, 0, IsPrimaryKey: true),
            new ColumnInfo("name", "text", true, 1),
        ];
        var left = new QueryResult(
            columns,
            new List<object?[]>
            {
                new object?[] { 1L, "alice" },
                new object?[] { 2L, "bob" },
                new object?[] { 3L, "carol" },
            },
            3,
            TimeSpan.Zero,
            null);
        var right = new QueryResult(
            columns,
            new List<object?[]>
            {
                new object?[] { 1L, "alice2" },
                new object?[] { 3L, "carol" },
                new object?[] { 4L, "dave" },
            },
            3,
            TimeSpan.Zero,
            null);

        _lastCompare = DataSurf.Core.Results.ResultSetDiff.Compare(left, right, new[] { "id" });
        _compareWindow = new ResultCompareWindow(_lastCompare, "基准 3 行", "当前 3 行");
        _compareWindow.Show(this);
        return Task.CompletedTask;
    }

    /// <summary>自检：比较窗口本身，供渲染截图。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Window? CompareWindowForTest() => _compareWindow;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string CompareSummaryForTest()
    {
        if (_lastCompare is null)
        {
            return "none";
        }

        var counts = Enum.GetValues<DataSurf.Core.Results.DiffKind>()
            .Select(kind => kind + "=" + _lastCompare.Rows.Count(row => row.Kind == kind));
        return _lastCompare.Strategy + " rows=" + _lastCompare.Rows.Count + " " + string.Join(",", counts);
    }

    /// <summary>自检用：打印当前表数据页选中行还原出的 INSERT 或 UPDATE 文本，并写一次剪贴板。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task CopyRowForTestAsync(bool asUpdate)
    {
        var document = CurrentTableDoc;
        if (document is null)
        {
            Console.WriteLine("COPY_SQL none");
            return;
        }

        var result = document.Result;
        if (result is null || result.Rows.Count == 0)
        {
            Console.WriteLine("COPY_SQL none");
            return;
        }

        var row = document.SelectedRowIndex < 0 ? 0 : document.SelectedRowIndex;
        var sql = asUpdate
            ? CopyAsSql.Update(document.Schema, document.Table, result, row, document.KeyColumns)
            : CopyAsSql.Insert(document.Schema, document.Table, result, row);
        Console.WriteLine("COPY_SQL " + sql);

        var (message, error) = await document.CopyAsync(asUpdate);
        Console.WriteLine("COPY_CLIP " + (error ? "FAIL " : "PASS ") + message);
    }

    /// <summary>无人值守复核用：打开表，改一格，返回可编辑状态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task TableEditForTestAsync(string schema, string table, int row, int column, string value)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLE_EDIT=NO_DOC");
            return;
        }

        Console.WriteLine("TABLE_EDIT " + document.DebugEditCell(row, column, value));
    }

    /// <summary>无人值守复核用：表数据页的列冻结/移动/排序/设 NULL/撤销。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task TableGridOpsForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLE_GRID=NO_DOC");
            return;
        }

        Console.WriteLine("TABLE_GRID " + document.DebugGridColumnOps());
        Console.WriteLine("TABLE_EDITOPS " + document.DebugEditableOps());
    }

    /// <summary>无人值守复核用：打开表数据页并翻一页。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task PageForTestAsync(string schema, string table, int direction)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("PAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugPageAsync(direction));
    }

    /// <summary>无人值守复核用：打开表数据页并跳到指定页。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task PageToForTestAsync(string schema, string table, int page)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("GOTOPAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugPageToAsync(page));
    }

    /// <summary>无人值守复核用：统计表数据页当前筛选下的总行数。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task CountForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("COUNT=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugCountAsync());
    }

    /// <summary>无人值守复核用：跳到表数据页最后一页。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task LastPageForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("LASTPAGE=NO_DOC");
            return;
        }

        Console.WriteLine(await document.DebugLastPageAsync());
    }

    /// <summary>无人值守复核用：打印表数据页最近一次执行的 SQL。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task TableSqlForTestAsync(string schema, string table)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("TABLESQL=NO_DOC");
            return;
        }

        Console.WriteLine("TABLESQL " + document.LastSqlForTest);
    }

    /// <summary>无人值守复核用：把表数据页的改动提交回库。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task TableCommitForTestAsync()
    {
        var document = CurrentTableDoc;
        if (document is null)
        {
            Console.WriteLine("TABLE_COMMIT=NO_DOC");
            return;
        }

        var ok = await document.DebugCommitAsync();
        Console.WriteLine("TABLE_COMMIT=" + (ok ? "PASS" : "FAIL"));
    }

    /// <summary>无人值守复核用：打开表并套一个服务端 WHERE。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task WhereForTestAsync(string schema, string table, string where)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("WHERE=NO_DOC");
            return;
        }

        await document.SetWhereForTestAsync(where);
    }

    /// <summary>无人值守复核用：打开表并把某一列当外键双击。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task ForeignKeyForTestAsync(string schema, string table, string column)
    {
        var document = await OpenTableDocumentAsync(schema, table);
        if (document is null)
        {
            Console.WriteLine("FK=NO_DOC");
            return;
        }

        var index = -1;
        var result = document.Result;
        if (result is not null)
        {
            for (var i = 0; i < result.Columns.Count; i++)
            {
                if (result.Columns[i].Name.Equals(column, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
        }

        Console.WriteLine("FK_KEYS=" + document.ForeignKeysForTest.Count + " FK_COLUMN=" + index);
        if (index >= 0)
        {
            document.ActivateCellForTest(index);
        }

        await Task.Delay(600);
        Console.WriteLine("FK_STATUS=" + StatusText);
    }

    /// <summary>自检：打开/关闭最大化查看器并回读是否仍在打开。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowCurrentCellForTest() => ShowCurrentCell();

    // 仅供测试/自检使用：产品代码不得调用。
    internal void CloseCellTextViewerForTest() => CloseCellTextViewer();

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool CellTextViewerOpenForTest() => _cellTextViewer is not null;

    /// <summary>自检：造一段大文本打开查看器。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowLargeObjectForTest()
    {
        var text = new string('a', 200) + "\n" + new string('b', 100);
        ShowLargeObject("note", System.Text.Encoding.UTF8.GetBytes(text));
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal Window? LargeObjectWindowForTest() => _largeObjectWindow;

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<string> RunSqlForTestAsync(string sql)
    {
        if (_session is null)
        {
            return "NO_SESSION";
        }

        try
        {
            var result = await _session.ExecuteAsync(sql, CancellationToken.None);
            return "OK rows=" + result.Rows.Count;
        }
        catch (Exception ex)
        {
            return "ERR " + ex.Message;
        }
    }

}
