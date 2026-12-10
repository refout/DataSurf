using System.Data;
using DataSurf.Abstractions;

namespace DataSurf.Providers.SqlServer.Tests;

/// <summary>
/// 列元数据序号回归：核对 <see cref="SqlServerCatalogMap.Column"/> 的读取序号与
/// <see cref="SqlServerCatalogSql.Columns"/> 的 select 列序一致；重点覆盖无默认值约束、
/// 无扩展属性注释的列，这类目录字段为 NULL 时映射不得抛空值异常。
/// </summary>
public class SqlServerColumnOrdinalTests
{
    /// <summary>
    /// 注释与默认值均为 NULL 的列：映射过程不抛异常，两者落 null；<c>is_computed</c>
    /// 直接反映到 <see cref="ColumnInfo.IsGenerated"/>，存储口径保持未知。
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void ColumnMap_NullCommentAndDefault_DoNotThrow_AndGeneratedMatchesComputed(
        bool isComputed,
        bool expectedGenerated)
    {
        using var reader = Table(
            ("name", typeof(string), "remark"),
            ("type", typeof(string), "nvarchar(64)"),
            ("nullable", typeof(bool), true),
            ("ordinal", typeof(int), 3),
            ("pk", typeof(bool), false),
            ("identity", typeof(bool), false),
            ("computed", typeof(bool), isComputed),
            ("comment", typeof(string), DBNull.Value),
            ("default", typeof(string), DBNull.Value)).CreateDataReader();

        Assert.True(reader.Read());
        var column = SqlServerCatalogMap.Column(reader);

        Assert.Null(column.Comment);
        Assert.Null(column.DefaultValue);
        Assert.Equal((bool?)expectedGenerated, column.IsGenerated);
        Assert.Null(column.GeneratedKind);
    }

    private static DataTable Table(params (string Name, Type Type, object Value)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type, _) in columns)
        {
            table.Columns.Add(name, type);
        }

        var row = table.NewRow();
        foreach (var (name, _, value) in columns)
        {
            row[name] = value;
        }

        table.Rows.Add(row);
        return table;
    }
}
