using DataSurf.Core.Results.GridParity;
using DataSurf.Desktop.Grid.View;
using DataSurf.Desktop.Shell.Settings.Models;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// 列头菜单派发可达性与键位目录实名回归：规格里的可点项逐个接到真实分支，
/// 派发集合与键位表都不残留旧推测键，也不挂未证实的透视项占位。
/// <see cref="ResultGridView"/> 静态成员必须经 <see cref="HeadlessFixture.Session"/> 调度线程读取，
/// 避免类型静态初始化绑到 xUnit 池线程，导致既有 UI 测试跨线程失败。
/// </summary>
public sealed class ResultGridViewHeaderMenuWiringHeadlessTests
{
    private static readonly string[] DeprecatedAndUnverifiedKeys =
    [
        "ResetColumnWidth",
        "ClearSort",
        "AddToSort",
        "AddToOrderByAscending",
        "AddToOrderByDescending",
        "FitColumnWidth",
        "FitColumnWidthToViewport",
        "HighlightLanguage",
        "LocalFilter",
        "PivotValues",
    ];

    [Fact]
    public async Task 可点菜单项全部已接线且已接线分支都落在菜单规格内()
    {
        var specLeaves = ColumnHeaderMenuItem.AllLeaves
            .Select(static item => item.Key)
            .ToHashSet(StringComparer.Ordinal);

        var wired = await HeadlessFixture.Session.Dispatch(
            () => ResultGridView.WiredHeaderMenuKeys.ToHashSet(StringComparer.Ordinal),
            CancellationToken.None);

        // 置灰未落地项不挂点击处理器，不在已接线集合内；其余叶子必须逐个可达。
        foreach (var leaf in ColumnHeaderMenuItem.AllLeaves.Where(static item => item.Enabled))
        {
            Assert.Contains(leaf.Key, wired);
        }

        // 已接线分支不得悬空指向规格之外的键。
        Assert.Empty(wired.Except(specLeaves));
    }

    [Fact]
    public async Task 派发集合与键位表不含旧推测键和未证实透视项()
    {
        var wired = await HeadlessFixture.Session.Dispatch(
            () => ResultGridView.WiredHeaderMenuKeys.ToHashSet(StringComparer.Ordinal),
            CancellationToken.None);

        foreach (var key in wired)
        {
            Assert.DoesNotContain(key, DeprecatedAndUnverifiedKeys);
        }

        var catalogIds = KeymapCatalog.Actions.Select(static action => action.Id).ToArray();
        foreach (var key in DeprecatedAndUnverifiedKeys)
        {
            Assert.DoesNotContain(key, catalogIds);
        }
    }

    [Fact]
    public void 键位目录收录改名后的官方实名且默认键位保持不变()
    {
        var byId = KeymapCatalog.Actions
            .ToDictionary(static action => action.Id, StringComparer.Ordinal);

        Assert.True(byId.ContainsKey("action.ResetColumnsWidth"));
        Assert.True(byId.ContainsKey("action.Console.TableResult.ColumnSortReset"));
        Assert.True(byId.ContainsKey("action.Console.TableResult.ColumnSortAddAsc"));
        Assert.True(byId.ContainsKey("action.Console.TableResult.ColumnSortAddDesc"));

        Assert.Equal("Ctrl+Alt+Shift+Left", byId["action.ResetColumnsWidth"].SchemeDefaults[0]);
        Assert.Equal("Ctrl+Alt+Shift+Backspace", byId["action.Console.TableResult.ColumnSortReset"].SchemeDefaults[0]);
        Assert.Equal("Alt+Click", byId["action.Console.TableResult.ColumnSortAddAsc"].SchemeDefaults[0]);
        Assert.Equal("Alt+Double Click", byId["action.Console.TableResult.ColumnSortAddDesc"].SchemeDefaults[0]);
    }
}
