using DataSurf.Core.Values;
using DataSurf.Desktop.Grid.View;
using DataSurf.Desktop.Shell.Settings.Models;

namespace DataSurf.Ui.Tests;

/// <summary>
/// 布尔快捷输入接线回归：Space 与首字母键进键位帮助目录；快捷目标到待提交值的映射
/// 保持 true / false / NULL / DEFAULT 四态不变，generated / computed 不改值。
/// </summary>
public sealed class GridBooleanCellTests
{
    [Theory]
    [InlineData("grid.bool.toggle", "Space")]
    [InlineData("grid.bool.true", "T")]
    [InlineData("grid.bool.false", "F")]
    [InlineData("grid.bool.null", "N")]
    [InlineData("grid.bool.default", "D")]
    [InlineData("grid.bool.generated", "G")]
    [InlineData("grid.bool.computed", "C")]
    public void BooleanQuickKeysAreInCatalog(string id, string shortcut)
    {
        var action = KeymapCatalog.Actions.FirstOrDefault(item => item.Id == id);
        Assert.NotNull(action);
        Assert.Equal("Keymap Group Grid", action!.Group);
        Assert.Equal(shortcut, KeymapCatalog.Resolve("default", id, new Dictionary<string, string>()));
    }

    [Fact]
    public void QuickTargetMapsToPendingValue()
    {
        Assert.Equal(true, ResultGridView.QuickTargetToPending(BooleanQuickTarget.True));
        Assert.Equal(false, ResultGridView.QuickTargetToPending(BooleanQuickTarget.False));
        Assert.Null(ResultGridView.QuickTargetToPending(BooleanQuickTarget.Null));
        Assert.Same(DefaultCellValue.Instance,
            ResultGridView.QuickTargetToPending(BooleanQuickTarget.Default));
        Assert.Null(ResultGridView.QuickTargetToPending(BooleanQuickTarget.Unsupported));
    }
}
