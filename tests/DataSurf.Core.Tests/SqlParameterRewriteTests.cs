using DataSurf.Core.Actions;

namespace DataSurf.Core.Tests;

public class SqlParameterRewriteTests
{
    private const string Sample = "select id from users where id = 42 and name = 'alice' and score = 3.5";

    [Fact]
    public void Postgres_UsesDollarPositionals()
    {
        var result = SqlParameterRewrite.Parameterize(Sample, "postgres");

        Assert.Equal(
            "select id from users where id = $1 and name = $2 and score = $3",
            result.Sql);
        Assert.Equal(["42", "'alice'", "3.5"], result.Literals);
        Assert.Equal(3, result.PlaceholderCount);
    }

    [Fact]
    public void MySql_UsesQuestionMarks()
    {
        var result = SqlParameterRewrite.Parameterize(Sample, "mysql");

        Assert.Equal(
            "select id from users where id = ? and name = ? and score = ?",
            result.Sql);
        Assert.Equal(3, result.PlaceholderCount);
    }

    [Fact]
    public void SqlServer_UsesZeroBasedAtNames()
    {
        var result = SqlParameterRewrite.Parameterize(Sample, "sqlserver");

        Assert.Equal(
            "select id from users where id = @p0 and name = @p1 and score = @p2",
            result.Sql);
    }

    [Fact]
    public void Ansi_UsesOneBasedAtNames()
    {
        var result = SqlParameterRewrite.Parameterize(Sample, "sqlite");

        Assert.Equal(
            "select id from users where id = @p1 and name = @p2 and score = @p3",
            result.Sql);
    }

    [Fact]
    public void StringLiteralWithQuestionMark_NotExtraPlaceholder()
    {
        var sql = "select * from t where note = 'a?b' and flag = 7";

        var result = SqlParameterRewrite.Parameterize(sql, "mysql");

        Assert.Equal("select * from t where note = ? and flag = ?", result.Sql);
        Assert.Equal(["'a?b'", "7"], result.Literals);
        Assert.Equal(2, result.PlaceholderCount);
    }

    [Fact]
    public void Unparameterize_QuestionMarkInsideString_IsNotPlaceholder()
    {
        var sql = "select * from t where note = 'a?b'";

        var result = SqlParameterRewrite.Unparameterize(sql);

        Assert.Equal(sql, result.Sql);
        Assert.Equal(0, result.PlaceholderCount);
    }

    [Fact]
    public void CommentLiteral_IsNotExtracted()
    {
        var sql = "-- 123 不算参数\nselect 8";

        var result = SqlParameterRewrite.Parameterize(sql, "postgres");

        Assert.Equal("-- 123 不算参数\nselect $1", result.Sql);
        Assert.Equal(["8"], result.Literals);
    }

    [Fact]
    public void RoundTrip_RestoresOriginalLiterals()
    {
        var parameterized = SqlParameterRewrite.Parameterize(Sample, "postgres");

        var restored = SqlParameterRewrite.Unparameterize(parameterized.Sql, parameterized.Literals);

        Assert.Equal(Sample, restored.Sql);
    }

    [Fact]
    public void UnparameterizeWithoutValues_EmitsSampleLiterals()
    {
        var result = SqlParameterRewrite.Unparameterize("where id = $1 and name = @p2");

        Assert.Equal("where id = 0 and name = '<value>'", result.Sql);
        Assert.Equal(2, result.PlaceholderCount);
    }
}
