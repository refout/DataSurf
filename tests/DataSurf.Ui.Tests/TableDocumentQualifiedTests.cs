using DataSurf.Abstractions;
using DataSurf.Desktop.Schema.Editor.Table;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 表文档限定名规则：schema 为空（SQLite/main、无默认模式的库）时必须退化为裸表名，
/// 不能拼成 ""."table" 这类空 schema 限定名；重载结果集时旧行/旧列先清空再重建。
/// </summary>
public sealed class TableDocumentQualifiedTests
{
    [Fact]
    public void EmptySchemaYieldsBareTableNameForSqlite()
    {
        var dialect = SqlDialects.For("sqlite");

        Assert.Equal("\"ds_smoke2_probe\"", TableDocument.QualifiedName(dialect, string.Empty, "ds_smoke2_probe"));
        Assert.Equal("\"ds_smoke2_probe\"", TableDocument.QualifiedName(dialect, null, "ds_smoke2_probe"));
    }

    [Theory]
    [InlineData("postgres", "\"demo\".\"ds_smoke2_probe\"")]
    [InlineData("mysql", "`datasurf_probe`.`ds_smoke2_probe`")]
    [InlineData("sqlserver", "[dbo].[ds_smoke2_probe]")]
    public void NonEmptySchemaIsQualifiedPerDialect(string provider, string expected)
    {
        var dialect = SqlDialects.For(provider);
        var schema = provider switch
        {
            "postgres" => "demo",
            "mysql" => "datasurf_probe",
            _ => "dbo",
        };

        Assert.Equal(expected, TableDocument.QualifiedName(dialect, schema, "ds_smoke2_probe"));
    }
}
