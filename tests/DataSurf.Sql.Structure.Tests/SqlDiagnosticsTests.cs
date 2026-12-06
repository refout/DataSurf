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

    [Fact]
    public void MisspelledKeywordIsWarningWithSuggestion()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users wheer id = 1;", Schema);

        var single = Assert.Single(diagnostics);
        Assert.Equal(SqlDiagnosticSeverity.Warning, single.Severity);
        Assert.Equal("wheer", single.Word);
        Assert.Equal("where", single.Suggestion);
    }

    [Fact]
    public void CteNameIsNotReportedAsMissingTable()
    {
        var diagnostics = SqlDiagnostics.Run(
            "with recent as (select id from users) select * from recent;",
            Schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void DerivedScopeSkipsColumnCheck()
    {
        var diagnostics = SqlDiagnostics.Run(
            "select * from (select id from users) t where t.usr_id = 1;",
            Schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void WarningsDoNotHideErrors()
    {
        var diagnostics = SqlDiagnostics.Run("select * from users wheer nsme = '1';", Schema);

        Assert.Equal(2, diagnostics.Count);
        Assert.Single(diagnostics, static d => d.Severity == SqlDiagnosticSeverity.Warning);
        Assert.Single(diagnostics, static d => d.Severity == SqlDiagnosticSeverity.Error);
    }

    [Fact]
    public void QuotedIdentifiersAreNotFlagged()
    {
        var diagnostics = SqlDiagnostics.Run("select \"id\", \"order\" from users where \"name\" = 'x';", Schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void SchemaQualifiedAndJoinedTablesStayClean()
    {
        var schema = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["users"] = new[] { "id", "name", "email", "status", "is_active", "created_at" },
            ["orders"] = new[] { "id", "user_id", "amount" }
        };

        var diagnostics = SqlDiagnostics.Run(
            "select u.id, o.amount from public.users u join orders o on o.user_id = u.id where u.status = 'active';",
            schema);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void AggregatesAreNotTreatedAsColumns()
    {
        var diagnostics = SqlDiagnostics.Run("select count(*), now() from users;", Schema);

        Assert.Empty(diagnostics);
    }
}
