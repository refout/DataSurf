using System.Globalization;
using System.Text;
using DataSurf.Abstractions;
using DataSurf.Core.Schema.Ddl;

namespace DataSurf.Core.Connections;

/// <summary>一张演示表：列定义与样例行。行值只用于装配内置示例库，不进界面模型。</summary>
public sealed record DemoTableSeed(
    string Name,
    IReadOnlyList<ColumnInfo> Columns,
    IReadOnlyList<object?[]> Rows);

/// <summary>
/// 内置 SQLite 示例库的结构与样例数据。纯数据定义：不落盘、不打开连接，
/// 由界面层通过 provider 会话执行 DDL 与 INSERT；类型名按 SQLite 方言给。
/// </summary>
public static class DemoDatabaseDefinition
{
    /// <summary>内置示例库在磁盘上的文件名。</summary>
    public const string DemoFileName = "datasurf-demo.db";

    /// <summary>示例库文件落在用户数据目录的 demo 子目录下，不污染源库。</summary>
    public static string ResolveDatabasePath(string? dataDirectory = null)
    {
        var directory = Path.Combine(dataDirectory ?? ConnectionStore.DefaultDirectory(), "demo");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, DemoFileName);
    }

    /// <summary>内置示例库包含的全部演示表（列定义与样例行）。</summary>
    public static IReadOnlyList<DemoTableSeed> Tables { get; } = BuildTables();

    /// <summary>按 SQLite 方言生成某张演示表的建表语句。</summary>
    /// <param name="seed">演示表的列定义与样例数据。</param>
    /// <returns>对应表的 CREATE TABLE 语句。</returns>
    public static string CreateTableSql(DemoTableSeed seed) =>
        TableDdlGenerator.CreateTable("main", seed.Name, seed.Columns, new SqliteSqlDialect());

    /// <summary>按样例行拼 INSERT；字符串单引号翻倍转义，null 落 NULL。</summary>
    public static IReadOnlyList<string> InsertStatements(DemoTableSeed seed)
    {
        var lines = new List<string>(seed.Rows.Count);
        var columns = seed.Columns.Select(static column => column.Name).ToArray();
        foreach (var row in seed.Rows)
        {
            var values = row.Select(Literal).ToArray();
            lines.Add(
                "insert into \"main\".\"" + seed.Name + "\" (" + string.Join(", ", columns.Select(Quote)) + ") values ("
                + string.Join(", ", values) + ");");
        }

        return lines;
    }

    private static string Literal(object? value)
    {
        switch (value)
        {
            case null:
                return "NULL";
            case string text:
                return "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
            case bool flag:
                return flag ? "1" : "0";
            case int or long or short or byte:
                return Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            case double or float or decimal:
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
            default:
                return "'" + value.ToString()!.Replace("'", "''", StringComparison.Ordinal) + "'";
        }
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static IReadOnlyList<DemoTableSeed> BuildTables() =>
    [
        new DemoTableSeed(
            "customers",
            [
                new ColumnInfo("id", "INTEGER", false, 0, IsPrimaryKey: true, IsIdentity: true),
                new ColumnInfo("name", "TEXT", false, 1),
                new ColumnInfo("email", "TEXT", true, 2),
                new ColumnInfo("city", "TEXT", true, 3),
                new ColumnInfo("signup_date", "TEXT", true, 4),
            ],
            [
                [1, "林晓彤", "lin@example.com", "成都", "2024-01-12"],
                [2, "王建国", "wangj@example.com", "重庆", "2024-02-03"],
                [3, "赵敏", "zhaom@example.com", "成都", "2024-03-21"],
                [4, "陈志强", "chenz@example.com", "绵阳", "2024-05-08"],
                [5, "刘婷婷", "liutt@example.com", "重庆", "2024-07-19"],
                [6, "孙浩", "sunh@example.com", "成都", "2024-09-02"],
            ]),
        new DemoTableSeed(
            "products",
            [
                new ColumnInfo("id", "INTEGER", false, 0, IsPrimaryKey: true, IsIdentity: true),
                new ColumnInfo("name", "TEXT", false, 1),
                new ColumnInfo("category", "TEXT", true, 2),
                new ColumnInfo("price", "REAL", true, 3),
                new ColumnInfo("stock", "INTEGER", true, 4),
            ],
            [
                [1, "无线鼠标", "外设", 89.00, 120],
                [2, "机械键盘", "外设", 359.00, 64],
                [3, "27英寸显示器", "显示", 1299.00, 22],
                [4, "笔记本支架", "配件", 149.00, 87],
                [5, "USB-C 扩展坞", "配件", 219.00, 41],
                [6, "降噪耳机", "音频", 699.00, 35],
            ]),
        new DemoTableSeed(
            "orders",
            [
                new ColumnInfo("id", "INTEGER", false, 0, IsPrimaryKey: true, IsIdentity: true),
                new ColumnInfo("customer_id", "INTEGER", true, 1),
                new ColumnInfo("product_id", "INTEGER", true, 2),
                new ColumnInfo("quantity", "INTEGER", true, 3),
                new ColumnInfo("amount", "REAL", true, 4),
                new ColumnInfo("ordered_at", "TEXT", true, 5),
            ],
            [
                [1, 1, 1, 2, 178.00, "2024-03-01"],
                [2, 2, 3, 1, 1299.00, "2024-03-15"],
                [3, 3, 2, 1, 359.00, "2024-04-09"],
                [4, 1, 4, 3, 447.00, "2024-05-22"],
                [5, 4, 5, 2, 438.00, "2024-06-11"],
                [6, 2, 1, 1, 89.00, "2024-07-04"],
                [7, 5, 6, 1, 699.00, "2024-08-27"],
                [8, 6, 2, 2, 718.00, "2024-10-16"],
            ]),
        new DemoTableSeed(
            "employees",
            [
                new ColumnInfo("id", "INTEGER", false, 0, IsPrimaryKey: true, IsIdentity: true),
                new ColumnInfo("name", "TEXT", false, 1),
                new ColumnInfo("department", "TEXT", true, 2),
                new ColumnInfo("salary", "REAL", true, 3),
                new ColumnInfo("manager_id", "INTEGER", true, 4),
            ],
            [
                [1, "周雅琴", "研发", 18500.00, null],
                [2, "吴迪", "研发", 14200.00, 1],
                [3, "郑小海", "市场", 12800.00, null],
                [4, "冯雪", "市场", 10600.00, 3],
                [5, "蒋涛", "研发", 15600.00, 1],
            ]),
    ];

    /// <summary>调试/自检用：把建表与样例语句拼成一段可读文本。</summary>
    public static string BuildScriptText()
    {
        var builder = new StringBuilder();
        foreach (var table in Tables)
        {
            builder.AppendLine(CreateTableSql(table));
            foreach (var insert in InsertStatements(table))
            {
                builder.AppendLine(insert);
            }
        }

        return builder.ToString();
    }
}
