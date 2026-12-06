using System.Text;

namespace DataSurf.Core.Actions;

/// <summary>一次「抽取为例程」在某个方言下的产物：方言、函数/过程、原文定义。</summary>
public sealed record ExtractedRoutine(string ProviderId, string Kind, string Name, string Definition);

/// <summary>
/// 把选中的 SQL 片段抽成例程：同时生成 PostgreSQL 函数、MySQL 过程、SQL Server 过程原文。
/// 片段只作为函数体落位，不做语句改写；三方言原文都可粘进对应控制台再调整参数与返回值。
/// </summary>
public static class FunctionExtract
{
    /// <summary>三方言全量产物；<paramref name="routineName"/> 为空时给默认名。</summary>
    public static IReadOnlyList<ExtractedRoutine> ExtractAll(string fragment, string? routineName)
    {
        var name = SanitizeName(routineName);
        var body = CleanBody(fragment);
        return new[]
        {
            BuildPostgres(name, body),
            BuildMySql(name, body),
            BuildSqlServer(name, body),
        };
    }

    private static ExtractedRoutine BuildPostgres(string name, string body)
    {
        var sql = new StringBuilder();
        sql.Append("create or replace function ").Append(name).Append("()\n");
        sql.Append("returns void\n");
        sql.Append("language plpgsql\n");
        sql.Append("as $$\n");
        sql.Append(Indent(body)).Append('\n');
        sql.Append("$$;\n");
        return new ExtractedRoutine("postgres", "function", name, sql.ToString());
    }

    private static ExtractedRoutine BuildMySql(string name, string body)
    {
        var sql = new StringBuilder();
        sql.Append("create procedure ").Append(name).Append("()\n");
        sql.Append("begin\n");
        sql.Append(Indent(body)).Append('\n');
        sql.Append("end;\n");
        return new ExtractedRoutine("mysql", "procedure", name, sql.ToString());
    }

    private static ExtractedRoutine BuildSqlServer(string name, string body)
    {
        var sql = new StringBuilder();
        sql.Append("create procedure ").Append(name).Append('\n');
        sql.Append("as\n");
        sql.Append("begin\n");
        sql.Append(Indent(body)).Append('\n');
        sql.Append("end;\n");
        return new ExtractedRoutine("sqlserver", "procedure", name, sql.ToString());
    }

    private static string CleanBody(string? fragment)
    {
        var body = (fragment ?? string.Empty).Trim();
        if (body.EndsWith(';'))
        {
            body = body[..^1].TrimEnd();
        }

        return body.Length == 0 ? "-- 待补充函数体" : body;
    }

    private static string Indent(string body) =>
        string.Join(Environment.NewLine, body.Split('\n').Select(line => "    " + line.TrimEnd()));

    internal static string SanitizeName(string? routineName)
    {
        var source = (routineName ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            return "ds_extracted_routine";
        }

        var builder = new StringBuilder(source.Length);
        foreach (var ch in source)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_')
            {
                builder.Append(ch);
            }
            else
            {
                builder.Append('_');
            }
        }

        var result = builder.ToString().Trim('_');
        if (result.Length == 0)
        {
            return "ds_extracted_routine";
        }

        return char.IsDigit(result[0]) ? "fn_" + result : result;
    }
}
