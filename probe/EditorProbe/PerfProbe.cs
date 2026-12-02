using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace EditorProbe;

public sealed record PerfStats(int Chars, int Iterations, double P50, double P95, double Max, int Diagnostics);

/// <summary>
/// 结构检查的耗时基线与大语句语料。用来验证“按键级 100 ms”预算是否成立。
/// </summary>
public static class PerfProbe
{
    private const int TableCount = 3;
    private const int ColumnsPerTable = 40;

    public static Dictionary<string, string[]> BuildSchema()
    {
        var schema = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        for (var t = 1; t <= TableCount; t++)
        {
            var cols = new string[ColumnsPerTable];
            for (var c = 0; c < ColumnsPerTable; c++)
            {
                cols[c] = "c" + c;
            }

            schema["t" + t] = cols;
        }

        // 真实场景里最常见的几张登记表
        schema["users"] = new[] { "id", "name", "email", "status", "is_active", "created_at" };
        return schema;
    }

    /// <summary>造一条指定规模的语句：多表、长投影、长 WHERE。</summary>
    public static string BuildSql(int targetChars)
    {
        var sb = new StringBuilder(targetChars + 512);
        sb.Append("select ");
        var first = true;
        for (var i = 0; i < 240; i++)
        {
            var t = i % TableCount + 1;
            var c = i % ColumnsPerTable;
            if (!first) sb.Append(", ");
            first = false;
            sb.Append("t").Append(t).Append(".c").Append(c);
            if (i % 7 == 6) sb.Append(" as col_alias_").Append(i);
        }

        sb.Append(" from t1 t1 join t2 t2 on t2.c0 = t1.c0 join t3 t3 on t3.c0 = t2.c0");
        sb.Append(" where t1.c1 = 'x' and t2.c2 = 'y' and t3.c3 = 'z'");

        var round = 0;
        while (sb.Length < targetChars)
        {
            var t = round % TableCount + 1;
            var c = round % ColumnsPerTable;
            sb.Append(" and t").Append(t).Append(".c").Append(c).Append(" = 'v").Append(round).Append('\'');
            if (round % 11 == 10) sb.Append(" and t1.c4 is not null");
            if (round % 17 == 16) sb.Append(" and t2.c5 in ('a', 'b', 'c')");
            if (round % 23 == 22) sb.Append(" and t3.c6 like 'pre%'");
            if (round % 29 == 28) sb.Append(" and t1.c7 between 1 and 100");
            if (round % 31 == 30) sb.Append(" and t2.nmae = 'typo'"); // 故意写错，计入诊断
            round++;
        }

        sb.Append(" order by t1.c0 limit 100;");
        return sb.ToString();
    }

    public static PerfStats Measure(string sql, IReadOnlyDictionary<string, string[]> schema, int iterations)
    {
        // 预热，排除 JIT 与首次正则编译
        for (var i = 0; i < 3; i++)
        {
            SqlCheck.Run(sql, schema);
        }

        var samples = new double[iterations];
        var diagnostics = 0;
        for (var i = 0; i < iterations; i++)
        {
            var sw = Stopwatch.StartNew();
            diagnostics = SqlCheck.Run(sql, schema).Count;
            sw.Stop();
            samples[i] = sw.Elapsed.TotalMilliseconds;
        }

        Array.Sort(samples);
        return new PerfStats(
            sql.Length,
            iterations,
            Percentile(samples, 0.50),
            Percentile(samples, 0.95),
            samples[^1],
            diagnostics);
    }

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var index = (int)Math.Ceiling(p * sorted.Length) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }
}
