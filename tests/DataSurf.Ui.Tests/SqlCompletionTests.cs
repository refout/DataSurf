using DataSurf.Editor;

namespace DataSurf.Ui.Tests;

/// <summary>SQL 补全三类候选：表名、列名（含别名）、关键字；按方言与 schema 过滤。</summary>
public sealed class SqlCompletionTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Schema =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["users"] = new[] { "id", "name", "email" },
            ["orders"] = new[] { "order_id", "total" },
        };

    private static Task<IReadOnlyList<CompletionItem>> CompleteAsync(string dialect, string text, int caret) =>
        new SqlCompletionProvider(Schema, dialect)
            .GetAsync(new CompletionRequest(text, caret, null, null), CancellationToken.None);

    [Fact]
    public async Task AfterFromSuggestsTableName()
    {
        var text = "select * from us";
        var items = await CompleteAsync("postgres", text, text.Length);

        Assert.Contains(items, item => item.Kind == "table" && item.Text == "users");
    }

    [Fact]
    public async Task WhereClauseSuggestsColumnFromTableInScope()
    {
        var text = "from users where email";
        var items = await CompleteAsync("postgres", text, text.Length);

        var email = items.FirstOrDefault(item => item.Kind == "column" && item.Text == "email");
        Assert.NotNull(email);
        Assert.Equal("users", email.Detail);
    }

    [Fact]
    public async Task PrefixSuggestsKeyword()
    {
        var items = await CompleteAsync("postgres", "sel", 3);

        Assert.Contains(items, item => item.Kind == "keyword" && item.Text == "select");
    }

    [Fact]
    public async Task NonPostgresDialectHidesPgSystemIdentifiers()
    {
        var pgItems = await CompleteAsync("postgres", "select pg_", 10);
        var mySqlItems = await CompleteAsync("mysql", "select pg_", 10);

        Assert.Contains(pgItems, item => item.Text.StartsWith("pg_", StringComparison.Ordinal));
        Assert.DoesNotContain(mySqlItems, item => item.Text.StartsWith("pg_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WhereClauseListsColumns()
    {
        var text = "from users where email";
        var items = await CompleteAsync("postgres", text, text.Length);

        Assert.Contains(items, static item => item.Kind == "column");
    }
}
