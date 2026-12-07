using DataSurf.Desktop.Workspace.Bookmarks;
using DataSurf.Desktop.Workspace.Search;
using DataSurf.Desktop.Workspace.Switcher;

namespace DataSurf.Ui.Tests;

public sealed class NavModelsTests
{
    [Theory]
    [InlineData('a', 'A')]
    [InlineData('z', 'Z')]
    [InlineData('M', 'M')]
    public void MnemonicNormalizesToUpper(char input, char expected)
    {
        Assert.Equal(expected, BookmarkMnemonic.Normalize(input));
        Assert.True(BookmarkMnemonic.IsLetter(input));
    }

    [Theory]
    [InlineData('0')]
    [InlineData('ä')]
    [InlineData(' ')]
    public void MnemonicRejectsNonLetters(char input)
    {
        Assert.False(BookmarkMnemonic.IsLetter(input));
    }

    [Fact]
    public void SwitcherSelectionWrapsAround()
    {
        Assert.Equal(0, SwitcherSelection.Wrap(3, 2, 1));
        Assert.Equal(2, SwitcherSelection.Wrap(3, 0, -1));
        Assert.Equal(-1, SwitcherSelection.Wrap(0, 0, 1));
    }

    [Fact]
    public void GroupNavigatorFindsGroupBoundaries()
    {
        var kinds = new[] { "命令", "命令", "对象", "文档", "对象" };

        Assert.Equal(new[] { 0, 2, 3 }, PaletteGroupNavigator.GroupStarts(kinds));
    }

    [Fact]
    public void GroupNavigatorMovesAdjacentGroup()
    {
        var kinds = new[] { "命令", "命令", "对象", "文档" };

        Assert.Equal(2, PaletteGroupNavigator.MoveToGroup(kinds, 0, forward: true));
        Assert.Equal(2, PaletteGroupNavigator.MoveToGroup(kinds, 3, forward: false));
    }

    [Fact]
    public void GroupNavigatorSingleGroupKeepsIndex()
    {
        var kinds = new[] { "命令", "命令" };

        Assert.Equal(1, PaletteGroupNavigator.MoveToGroup(kinds, 1, forward: true));
    }
}
