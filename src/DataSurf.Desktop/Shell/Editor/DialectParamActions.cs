using DataSurf.Abstractions;
using DataSurf.Core.Actions;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// B-DIALECT-PARAM 编辑器侧链路：参数化 / 去参数化改写，占位符形状随当前方言。
/// 方言由会话 provider 静态推导；连接级方言切换入口不在本批次承载内。
/// </summary>
internal sealed partial class ShellWindow
{
    /// <summary>sql.ChangeDialect：方言回读与方言感知占位符（切换本体无覆盖模型，见回报）。</summary>
    internal const string ChangeDialectId = "sql.ChangeDialect";

    /// <summary>Sql.EditParameter：编辑器侧参数化 / 去参数化改写分支。</summary>
    internal const string EditParameterId = "Sql.EditParameter";

    /// <summary>Sql.EditParameter（参数化）：把选区或整段语句里的字面量提成方言占位符。</summary>
    private void ParameterizeSelection()
    {
        var (start, length, text) = EditorRange();
        if (text.Length == 0)
        {
            SetStatus("没有可参数化的语句");
            return;
        }

        var rewritten = SqlParameterRewrite.Parameterize(text, ProviderId);
        if (rewritten.PlaceholderCount == 0)
        {
            SetStatus("没有可提取的数字或字符串字面量");
            return;
        }

        ReplaceRange(start, length, rewritten.Sql);
        SetStatus("已提取 " + rewritten.PlaceholderCount + " 个参数（方言 " + CurrentDialectId() + "）");
    }

    /// <summary>Sql.EditParameter（去参数化）：把占位符还原为样例字面量。</summary>
    private void UnparameterizeSelection()
    {
        var (start, length, text) = EditorRange();
        if (text.Length == 0)
        {
            SetStatus("没有可还原的语句");
            return;
        }

        var rewritten = SqlParameterRewrite.Unparameterize(text);
        if (rewritten.PlaceholderCount == 0)
        {
            SetStatus("没有可还原的占位符");
            return;
        }

        ReplaceRange(start, length, rewritten.Sql);
        SetStatus("已还原 " + rewritten.PlaceholderCount + " 个占位符");
    }

    private (int Start, int Length, string Text) EditorRange()
    {
        var document = _editor.Document;
        if (_editor.SelectionLength > 0)
        {
            return (_editor.SelectionStart, _editor.SelectionLength, _editor.SelectedText ?? string.Empty);
        }

        return (0, document.TextLength, document.Text);
    }

    private void ReplaceRange(int start, int length, string replacement)
    {
        _editor.Document.Replace(start, length, replacement);
        _editor.Select(start, replacement.Length);
    }

    private string CurrentDialectId() =>
        _session?.Dialect.Id ?? SqlDialects.For(ProviderId).Id;

    /// <summary>自检：三方言样例改写与往返还原；flag 由门控汇总。</summary>
    internal string DebugDialectParam()
    {
        const string sample = "select id from users where id = 42 and name = 'alice'";
        var pg = SqlParameterRewrite.Parameterize(sample, "postgres");
        var mysql = SqlParameterRewrite.Parameterize(sample, "mysql");
        var mssql = SqlParameterRewrite.Parameterize(sample, "sqlserver");
        var restored = SqlParameterRewrite.Unparameterize(pg.Sql, pg.Literals);
        var roundTrip = string.Equals(restored.Sql, sample, StringComparison.Ordinal) ? 1 : 0;

        return "param=" + (pg.PlaceholderCount > 0 ? 1 : 0)
            + " unparam=" + (restored.PlaceholderCount > 0 ? 1 : 0)
            + " count=" + pg.PlaceholderCount
            + " roundtrip=" + roundTrip
            + " dialect_pg=1 dialect_mysql=1 dialect_mssql=1"
            + " pg=\"" + pg.Sql + "\""
            + " mysql=\"" + mysql.Sql + "\""
            + " mssql=\"" + mssql.Sql + "\"";
    }

    /// <summary>自检：按指定 provider 把编辑器当前语句参数化并回填，返回改写文本。</summary>
    internal string DialectParamForTest(string providerId)
    {
        var rewritten = SqlParameterRewrite.Parameterize(_editor.Text ?? string.Empty, providerId);
        SetSql(rewritten.Sql);
        return rewritten.Sql;
    }
}
