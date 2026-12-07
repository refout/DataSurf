using DataSurf.Core.Settings;
using DataSurf.Desktop.Workspace.Bookmarks;
using DataSurf.Desktop.Workspace.Favorites;
using DataSurf.Desktop.Workspace.Search;

namespace DataSurf.Ui.Tests;

public class WorkspaceWs4ModelTests
{
    private static SearchEntry Object(string title, string container) =>
        new("对象", title, container + " · 表", () => { }) { Container = container };

    [Fact]
    public void ScopeWholeDatabaseKeepsEveryEntry()
    {
        var entry = Object("t1", "demo");
        var ok = SearchContextModel.InScope(SearchScope.WholeDatabase, entry, new SearchScopeContext(), out _);

        Assert.True(ok);
    }

    [Fact]
    public void ScopeCurrentSchemaFiltersByContainer()
    {
        var context = new SearchScopeContext { CurrentSchema = "demo" };

        Assert.True(SearchContextModel.InScope(SearchScope.CurrentSchema, Object("t1", "demo"), context, out _));
        Assert.False(SearchContextModel.InScope(SearchScope.CurrentSchema, Object("t2", "public"), context, out _));
    }

    [Fact]
    public void ScopeMissingContextReportsHintAndReturnsEmpty()
    {
        var entry = Object("t1", "demo");

        Assert.False(SearchContextModel.InScope(SearchScope.CurrentSchema, entry, new SearchScopeContext(), out var hint));
        Assert.NotNull(hint);
    }

    [Fact]
    public void TextContextClassifiesCommentStringAndPlain()
    {
        const string sample = "-- active flag\nselect active, 'active' from t where active = 1;";
        var cases = new (SearchTextContext Context, int Expected)[]
        {
            (SearchTextContext.Anywhere, 4),
            (SearchTextContext.InComments, 1),
            (SearchTextContext.InStringLiterals, 1),
            (SearchTextContext.ExceptComments, 3),
            (SearchTextContext.ExceptStringLiterals, 3),
            (SearchTextContext.ExceptCommentsAndStringLiterals, 2),
        };

        foreach (var (context, expected) in cases)
        {
            var matches = SearchContextModel.FilterOccurrences(sample, "active", context);
            Assert.Equal(expected, matches.Count);
        }
    }

    [Fact]
    public void BookmarkTypeCreateRenameColorGroupAndProtectDefault()
    {
        var model = new BookmarkTypeModel();
        var created = model.Create("自检", "#123456", "分组一");

        Assert.NotNull(created);
        Assert.True(model.Rename(created!.Id, "改名"));
        Assert.True(model.SetColor(created.Id, "#654321"));
        Assert.True(model.SetGroup(created.Id, "分组二"));
        Assert.False(model.Delete(BookmarkTypeRecord.DefaultId));
        Assert.True(model.Delete(created.Id));
    }

    [Fact]
    public void BookmarkTypeAssignsEntryTypeAndColor()
    {
        var model = new BookmarkTypeModel();
        var created = model.Create("ws4 待办", "#D6AE58", "标记")!;
        var entry = new BookmarkEntry("行内", "x", 1, "select 1");

        var assigned = model.AssignType(entry, created.Id);

        Assert.Equal(created.Id, assigned.TypeId);
        Assert.Equal("#D6AE58", assigned.TypeColor);
        Assert.Equal("标记", assigned.Group);
    }

    [Fact]
    public void FavoriteTargetRoundTripsThroughRef()
    {
        var target = new FavoriteTarget(FavoriteKind.Table, "demo", "t1", "t1");

        var decoded = FavoriteTarget.Decode(target.Ref);

        Assert.NotNull(decoded);
        Assert.Equal(target.Kind, decoded!.Kind);
        Assert.Equal(target.Container, decoded.Container);
        Assert.Equal(target.Name, decoded.Name);
    }

    [Fact]
    public void FavoritesModelAddDeduplicateRemoveAndPersist()
    {
        var path = Path.Combine(Path.GetTempPath(), "ds-ws4-fav-" + Guid.NewGuid().ToString("N") + ".json");
        var settings = new UiSettings(path);
        var model = new FavoritesModel(settings);
        var target = new FavoriteTarget(FavoriteKind.Table, "demo", "t1", "t1");

        Assert.True(model.Add(target));
        Assert.True(model.Contains(FavoriteKind.Table, "demo", "t1"));
        Assert.False(model.Add(target));
        Assert.True(model.Remove(target));
        Assert.Empty(model.All);

        File.Delete(path);
    }
}
