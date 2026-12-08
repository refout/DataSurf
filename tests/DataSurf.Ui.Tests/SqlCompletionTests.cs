using DataSurf.Desktop.Editors;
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

    [Fact]
    public async Task AliasQualifierResolvesToTableColumns()
    {
        var text = "select * from users u where u.";
        var items = await CompleteAsync("postgres", text, text.Length);

        Assert.Contains(items, static item => item.Kind == "column" && item.Text == "email");
        Assert.DoesNotContain(items, static item => item.Kind == "column" && item.Text == "order_id");
    }

    [Fact]
    public async Task CteNameIsSuggested()
    {
        var text = "with recent as (select id from users) select * from re";
        var items = await CompleteAsync("postgres", text, text.Length);

        Assert.Contains(items, static item => item.Kind == "cte" && item.Text == "recent");
    }

    [Fact]
    public async Task DisconnectedStillSuggestsKeywordsWithoutTables()
    {
        var provider = new SqlCompletionProvider(
            new Dictionary<string, IReadOnlyList<string>>(),
            "postgres",
            connected: false);

        var items = await provider.GetAsync(new CompletionRequest("sel", 3, null, null), CancellationToken.None);

        Assert.False(provider.HasSchema);
        Assert.Contains(items, static item => item.Kind == "keyword" && item.Text == "select");
        Assert.DoesNotContain(items, static item => item.Kind == "table");
    }

    [Fact]
    public async Task TypedColumnShowsTypeNameInDetail()
    {
        var typed = new Dictionary<string, IReadOnlyList<EditorColumn>>(StringComparer.OrdinalIgnoreCase)
        {
            ["users"] = new[] { new EditorColumn("id", "bigint"), new EditorColumn("name", "text") },
        };
        var provider = new SqlCompletionProvider(Schema, "postgres", typed);

        var items = await provider.GetAsync(
            new CompletionRequest("from users where id", "from users where id".Length, null, null),
            CancellationToken.None);

        var id = items.FirstOrDefault(static item => item.Text == "id");
        Assert.NotNull(id);
        Assert.Equal("bigint", id!.Detail);
    }

    [Fact]
    public void InlineAssistantSuggestsColumnsKeywordsAndFunctions()
    {
        var assistant = new SqlInlineAssistant("users", () => new[] { "id", "name" });

        var items = assistant.Complete(string.Empty, 0);

        Assert.Contains(items, static item => item.Kind == "column");
        Assert.Contains(items, static item => item.Kind == "keyword");
        Assert.Contains(items, static item => item.Kind == "function");
    }
}
