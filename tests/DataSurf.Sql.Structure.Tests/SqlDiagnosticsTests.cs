namespace DataSurf.Sql.Structure.Tests;

public sealed class SqlDiagnosticsTests
{
    private static readonly Dictionary<string, IReadOnlyList<string>> Schema = new(StringComparer.OrdinalIgnoreCase)
    {
        ["users"] = new[] { "id", "name", "email", "status", "is_active", "created_at" }
    };

    [Fact]
    public void FlagsMisspelledColumnWithSuggestion()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users where nsme = '111';", Schema);

        var single = Assert.Single(diagnostics);
        Assert.Equal("nsme", single.Word);
        Assert.Equal("name", single.Suggestion);
    }

    [Fact]
    public void AcceptsWrongLetterOrder()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users wheer nsme = '1';", Schema);

        Assert.All(diagnostics, d => Assert.NotEqual("wheer", d.Suggestion));
        Assert.Equal("where", Spelling.Suggest("wheer", Spelling.Keywords));
    }

    [Fact]
    public void CleanStatementHasNoDiagnostics()
    {
        var diagnostics = SqlDiagnostics.Run("select id, name from users where status = 'active';", Schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void QualifiedColumnIsCheckedButQualifierIsNot()
    {
        var diagnostics = SqlDiagnostics.Run("select u.usr_id from users u;", Schema);

        var single = Assert.Single(diagnostics);
        Assert.Equal("usr_id", single.Word);
    }

    [Fact]
    public void FunctionCallIsNotTreatedAsColumn()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users where created_at > now();", Schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void UnknownTableIsReported()
    {
        var diagnostics = SqlDiagnostics.Run("select * from orders;", Schema);

        var single = Assert.Single(diagnostics);
        Assert.Equal("orders", single.Word);
    }

    [Fact]
    public void StringLiteralsAreIgnored()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users where name = 'nsme is fine here';", Schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void UnclosedBracketIsReportedWithoutSchema()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users where (id = 1;", Schema);

        var single = Assert.Single(diagnostics);
        Assert.Contains("左括号", single.Message);
    }
}
