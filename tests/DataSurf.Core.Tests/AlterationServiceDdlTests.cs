using DataSurf.Abstractions;
using DataSurf.Core.Schema.Ddl;

namespace DataSurf.Core.Tests;

/// <summary>变更 DDL 生成：方言引号、约束类型与外键引用子句。</summary>
public class AlterationServiceDdlTests
{
    private static readonly ISqlDialect Postgres = SqlDialects.For("postgres");
    private static readonly ISqlDialect MySql = SqlDialects.For("mysql");

    [Fact]
    public void CommentOnPostgresEmitsCommentStatement()
    {
        var statements = AlterationService.CommentOnTable(Postgres, "public", "t", "hello");
        Assert.Single(statements);
        Assert.Equal("comment on table \"public\".\"t\" is 'hello';", statements[0]);
    }

    [Fact]
    public void CommentOnMySqlEmitsAlterComment()
    {
        var statements = AlterationService.CommentOnTable(MySql, "public", "t", "hello");
        Assert.Single(statements);
        Assert.Equal("alter table `public`.`t` comment 'hello';", statements[0]);
    }

    [Fact]
    public void AddCheckConstraintBuildsAlterTable()
    {
        var statements = AlterationService.AddConstraint(
            Postgres, "public", "t", AlterConstraintKind.Check, "ck", ["id"], "id >= 0");
        Assert.Single(statements);
        Assert.Equal("alter table \"public\".\"t\" add constraint \"ck\" check (id >= 0);", statements[0]);
    }

    [Fact]
    public void AddForeignKeyReferencesTarget()
    {
        var statements = AlterationService.AddConstraint(
            Postgres, "public", "c", AlterConstraintKind.ForeignKey, "fk",
            ["parent_id"], null, "\"public\".\"t\"", ["id"]);
        Assert.Single(statements);
        Assert.Equal(
            "alter table \"public\".\"c\" add constraint \"fk\" foreign key (\"parent_id\") references \"public\".\"t\" (\"id\");",
            statements[0]);
    }

    [Fact]
    public void DropConstraintUsesDropConstraintOnPostgres()
    {
        var sql = AlterationService.DropConstraint(Postgres, "public", "t", "ck", AlterConstraintKind.Check);
        Assert.Equal("alter table \"public\".\"t\" drop constraint \"ck\";", sql);
    }

    [Fact]
    public void DropForeignKeyUsesDropForeignKeyOnMySql()
    {
        var sql = AlterationService.DropConstraint(MySql, "public", "t", "fk", AlterConstraintKind.ForeignKey);
        Assert.Equal("alter table `public`.`t` drop foreign key `fk`;", sql);
    }
}
