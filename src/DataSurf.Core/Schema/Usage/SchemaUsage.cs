using System.Text;
using DataSurf.Core.Schema.Ddl;

namespace DataSurf.Core.Schema.Usage;

/// <summary>
/// 查视图和函数对某张表的依赖。只读 pg_catalog / information_schema，不改库。
/// </summary>
public static class SchemaUsage
{
    /// <summary>生成查询视图与函数对指定表依赖关系的 SQL；只查系统目录，不改库。</summary>
    /// <param name="schema">表所在模式。</param>
    /// <param name="table">表名。</param>
    /// <returns>返回引用类型与对象名的查询语句。</returns>
    public static string FindingsSql(string schema, string table)
    {
        var regclass = "'" + TableDdlGenerator.Quote(schema) + "." + TableDdlGenerator.Quote(table) + "'";
        return """
               with target as (select to_regclass(%REGCLASS%) as oid)
               select 'view' as kind, n.nspname || '.' || c.relname as object
               from pg_depend d
               join pg_rewrite r on r.oid = d.objid
               join pg_class c on c.oid = r.ev_class
               join pg_namespace n on n.oid = c.relnamespace
               where d.classid = 'pg_rewrite'::regclass
                 and d.refobjid = (select oid from target)
                 and c.relkind in ('v', 'm')
               union
               select 'routine', n.nspname || '.' || p.proname
               from pg_depend d
               join pg_proc p on p.oid = d.objid
               join pg_namespace n on n.oid = p.pronamespace
               where d.classid = 'pg_proc'::regclass
                 and d.refobjid = (select oid from target)
               order by 1, 2;
               """.Replace("%REGCLASS%", regclass, StringComparison.Ordinal);
    }

    /// <summary>把依赖发现结果格式化为界面可读的中文清单；无引用时给出空结论。</summary>
    /// <param name="usages">引用类型与对象名清单。</param>
    /// <returns>多行说明文本。</returns>
    public static string Format(IReadOnlyList<(string Kind, string Name)> usages)
    {
        if (usages.Count == 0)
        {
            return "没有视图或函数引用该表。";
        }

        var builder = new StringBuilder();
        builder.Append(usages.Count).AppendLine(" 处引用：");
        foreach (var (kind, name) in usages)
        {
            builder.Append("  ").Append(kind == "view" ? "视图" : "函数/过程").Append("  ").AppendLine(name);
        }

        return builder.ToString();
    }
}
