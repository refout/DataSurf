namespace DataSurf.Desktop.Grid;

/// <summary>
/// 单元格“SQL 表达式”占位标记。只承载固定的表达式文本（如 <c>NOW()</c>），
/// 不接受自由 SQL：预览/提交时写成 <c>col = 表达式</c>，不产生绑定参数。
/// 与 <see cref="DefaultCellValue"/> 区分：后者落到列默认值关键字 DEFAULT。
/// </summary>
public sealed class SqlExpressionCellValue
{
    private SqlExpressionCellValue(string rawSql)
    {
        RawSql = rawSql;
    }

    /// <summary>插入当前时间表达式 NOW() 的全局实例。</summary>
    public static readonly SqlExpressionCellValue Now = new("NOW()");

    /// <summary>原样进入 SET 子句的表达式文本；由调用方限定为安全常量。</summary>
    public string RawSql { get; }

    /// <summary>单元格里显示成表达式本身。</summary>
    public override string ToString() => RawSql;
}

internal sealed partial class ResultGridView
{
    /// <summary>右键“插入 NOW() 表达式”：把当前格标为当前时间 SQL 表达式，待提交。</summary>
    private void InsertNowExpression()
    {
        if (!Editable)
        {
            StatusRequested?.Invoke("当前结果不可编辑");
            return;
        }

        SetCurrentCellValue(SqlExpressionCellValue.Now, "已插入 NOW() 表达式，待提交");
    }

    /// <summary>自检：回读 NOW 表达式标记的原文。</summary>
    internal static string DebugNowExpressionText() => SqlExpressionCellValue.Now.RawSql;
}
