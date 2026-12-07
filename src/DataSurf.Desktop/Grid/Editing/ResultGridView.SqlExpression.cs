using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Grid.View;

/// <summary>单元格 SQL 表达式预置种类。</summary>
public enum SqlExpressionKind
{
    /// <summary>当前时间：PG/MySQL/SQLite 用 NOW()，SQL Server 用 GETDATE()。</summary>
    Now,

    /// <summary>当前日期：PG/MySQL/SQLite 用 CURRENT_DATE，SQL Server 用 CAST(GETDATE() AS DATE)。</summary>
    CurrentDate,

    /// <summary>调用方录入的自定义表达式原文。</summary>
    Custom,
}

/// <summary>
/// 单元格“SQL 表达式”占位标记。只承载固定的表达式文本（如 <c>NOW()</c>），
/// 不接受自由 SQL：预览/提交时写成 <c>col = 表达式</c>，不产生绑定参数。
/// 函数名按会话方言解析；与 <see cref="DefaultCellValue"/> 区分：后者落到列默认值关键字 DEFAULT。
/// </summary>
public sealed class SqlExpressionCellValue
{
    private SqlExpressionCellValue(SqlExpressionKind kind, string rawSql)
    {
        Kind = kind;
        RawSql = rawSql;
    }

    /// <summary>插入当前时间表达式的全局实例。</summary>
    public static readonly SqlExpressionCellValue Now = new(SqlExpressionKind.Now, "NOW()");

    /// <summary>插入当前日期表达式的全局实例。</summary>
    public static readonly SqlExpressionCellValue CurrentDate = new(SqlExpressionKind.CurrentDate, "CURRENT_DATE");

    /// <summary>自定义表达式；调用方必须保证是安全的常量表达式。</summary>
    public static SqlExpressionCellValue Custom(string rawSql) =>
        new(SqlExpressionKind.Custom, rawSql);

    /// <summary>表达式种类。</summary>
    public SqlExpressionKind Kind { get; }

    /// <summary>原样进入 SET 子句的表达式文本（ANSI 口径）；由调用方按方言再解析。</summary>
    public string RawSql { get; }

    /// <summary>按会话方言解析出可嵌入 UPDATE SET 子句的表达式原文。</summary>
    public string Resolve(ISqlDialect dialect) => Kind switch
    {
        SqlExpressionKind.Now => dialect.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase)
            ? "GETDATE()"
            : "NOW()",
        SqlExpressionKind.CurrentDate => dialect.Id.Equals("sqlserver", StringComparison.OrdinalIgnoreCase)
            ? "CAST(GETDATE() AS DATE)"
            : "CURRENT_DATE",
        _ => RawSql,
    };

    /// <summary>单元格里显示成表达式本身。</summary>
    public override string ToString() => RawSql;
}

internal sealed partial class ResultGridView
{
    /// <summary>表达式录入模式：开启后单元格编辑器里键入的文本按自定义 SQL 表达式落待提交改动。</summary>
    public bool ExpressionMode { get; private set; }

    /// <summary>右键“插入 NOW() 表达式”：把当前格标为当前时间 SQL 表达式，待提交。</summary>
    private void InsertNowExpression() => SetExpressionCell(SqlExpressionCellValue.Now, Ui.T("Grid Now Expression Inserted Pending"));

    /// <summary>右键“插入 CURRENT_DATE 表达式”：把当前格标为当前日期 SQL 表达式，待提交。</summary>
    private void InsertCurrentDateExpression() =>
        SetExpressionCell(SqlExpressionCellValue.CurrentDate, Ui.T("Grid Current Date Expression Inserted Pending"));

    /// <summary>把一个表达式标记写进当前格；不可编辑/未定位到格时回落提示。</summary>
    private bool SetExpressionCell(SqlExpressionCellValue expression, string message)
    {
        if (!Editable)
        {
            StatusRequested?.Invoke(Ui.T("Grid Result Not Editable"));
            return false;
        }

        var row = _grid.SelectedIndex;
        var column = CurrentColumnIndex;
        if (row < 0 || row >= _rows.Count || column < 0)
        {
            StatusRequested?.Invoke(Ui.T("Grid Select Cell First"));
            return false;
        }

        SetCellValue(row, column, expression);
        StatusRequested?.Invoke(message);
        return true;
    }

    /// <summary>切换表达式录入模式；返回切换后的状态。</summary>
    public bool ToggleExpressionMode()
    {
        ExpressionMode = !ExpressionMode;
        StatusRequested?.Invoke(ExpressionMode ? Ui.T("Grid Expression Mode On") : Ui.T("Grid Expression Mode Off"));
        return ExpressionMode;
    }

    /// <summary>自检：回读 NOW 表达式标记的原文。</summary>
    internal static string DebugNowExpressionText() => SqlExpressionCellValue.Now.RawSql;

    /// <summary>自检：按方言解析表达式原文。</summary>
    internal static string DebugResolveExpression(SqlExpressionCellValue expression, ISqlDialect dialect) =>
        expression.Resolve(dialect);
}
