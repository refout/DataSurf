using DataSurf.Abstractions;
using DataSurf.Core.Actions;
using DataSurf.Core.Sql;
using DataSurf.Core.Schema.Ddl;

namespace DataSurf.Core.Tests;

public sealed class B5Struct2Tests
{
    private static ColumnInfo[] SampleColumns() =>
    [
        new ColumnInfo("id", "bigint", false, 1, IsPrimaryKey: true, IsIdentity: true),
        new ColumnInfo("name", "text", true, 2),
        new ColumnInfo("amount", "numeric(10,2)", false, 3),
    ];

    [Fact]
    public void ScriptTemplatesProduceFourDialectAwareTemplates()
    {
        var templates = SqlScriptTemplates.All(
            SqlDialects.For("postgres"), "public", "users", SampleColumns());

        Assert.Equal(
            "select \"id\", \"name\", \"amount\" from \"public\".\"users\";",
            templates["select"]);
        Assert.Equal(
            "insert into \"public\".\"users\" (\"name\", \"amount\")\nvalues (null, 0);",
            templates["insert"]);
        Assert.Equal(
            "update \"public\".\"users\" set \"name\" = null, \"amount\" = 0 where \"id\" = 0;",
            templates["update"]);
        Assert.Equal("delete from \"public\".\"users\" where \"id\" = 0;", templates["delete"]);
    }

    [Fact]
    public void ScriptTemplatesHonorDialectQuoting()
    {
        var mysql = SqlScriptTemplates.All(SqlDialects.For("mysql"), "db", "users", SampleColumns());
        Assert.Contains("`db`.`users`", mysql["select"]);

        var mssql = SqlScriptTemplates.All(SqlDialects.For("sqlserver"), "db", "users", SampleColumns());
        Assert.Contains("[db].[users]", mssql["select"]);
    }

    [Fact]
    public void ExtractorReadsFromAndJoinTablesWithAliases()
    {
        const string sql = "select u.id, o.total from public.users u join orders o on u.id = o.user_id";
        var references = TableReferenceExtractor.Extract(sql);

        Assert.Equal(2, references.Count);
        Assert.Equal("public", references[0].Schema);
        Assert.Equal("users", references[0].Table);
        Assert.Equal("u", references[0].Alias);
        Assert.Equal("orders", references[1].Table);
        Assert.Equal("o", references[1].Alias);
    }

    [Fact]
    public void AliasIntroducerAddsAliasAndRewritesReferences()
    {
        const string sql = "select users.id from users";
        var plan = AliasIntroducer.Introduce(sql);

        Assert.Single(plan.Entries);
        Assert.Equal("users", plan.Entries[0].Reference.Table);
        Assert.Equal("u", plan.Entries[0].Alias);
        Assert.Contains("u.id", plan.RewrittenSql);
        Assert.Contains("users u", plan.RewrittenSql);
    }

    [Fact]
    public void AliasIntroducerHandlesQuotedIdentifiers()
    {
        const string sql = "select \"users\".\"id\" from \"users\"";
        var plan = AliasIntroducer.Introduce(sql);

        Assert.Single(plan.Entries);
        Assert.Contains("u.", plan.RewrittenSql);
    }

    [Fact]
    public void AliasIntroducerKeepsExistingAlias()
    {
        const string sql = "select u.id from users u";
        var plan = AliasIntroducer.Introduce(sql);

        Assert.Empty(plan.Entries);
        Assert.Equal(sql, plan.RewrittenSql);
    }

    [Fact]
    public void FunctionExtractProducesThreeDialectBodies()
    {
        var routines = FunctionExtract.ExtractAll("select * from t", "my fn!");

        Assert.Equal(3, routines.Count);
        Assert.Equal("my_fn", routines[0].Name);
        Assert.Contains("create or replace function my_fn()", routines[0].Definition);
        Assert.Contains("create procedure my_fn()", routines[1].Definition);
        Assert.Contains("create procedure my_fn", routines[2].Definition);
    }

    [Fact]
    public void NamedQueryStoreRoundTripPersistsAndLists()
    {
        var folder = Path.Combine(Path.GetTempPath(), "datasurf-nq-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var store = new NamedQueryStore(Path.Combine(folder, "named-queries.json"));

        store.Save(new NamedQuery(string.Empty, "活跃用户", "按状态过滤", "select * from users", "postgres"));

        var loaded = store.List();
        Assert.Single(loaded);
        Assert.StartsWith("nq-", loaded[0].Id);
        Assert.Equal("活跃用户", loaded[0].Name);
        Assert.Equal("select * from users", loaded[0].Sql);
    }

    [Fact]
    public void ParameterEditModelScansThreePlaceholderStylesAndBinds()
    {
        const string sql = "select * from t where a = $1 and b = ? and c = @p0";
        var model = new ParameterEditModel(sql);

        Assert.Equal(3, model.Entries.Count);
        model.SetValue("$1", "42");
        model.SetValue(1, "alice");

        Assert.Contains("42", model.BoundSql());
        var parameters = model.Parameters();
        Assert.Equal(42L, parameters[0]);
        Assert.Equal("alice", parameters[1]);
        Assert.Null(parameters[2]);
    }

    [Fact]
    public void DialectSwitchResolvesOverrideAndProbe()
    {
        Assert.Equal("mysql", DialectSwitch.Resolve("postgres", "mysql"));
        Assert.Equal("postgres", DialectSwitch.Resolve("postgres", null));
        Assert.True(DialectSwitch.IsKnown("sqlserver"));
        Assert.False(DialectSwitch.IsKnown("sqlite"));
        Assert.Equal("select version();", DialectSwitch.ProbeStatement("mysql"));
        Assert.Equal("select @@version;", DialectSwitch.ProbeStatement("sqlserver"));
    }
}
