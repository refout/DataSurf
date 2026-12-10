using Avalonia;
using Avalonia.Themes.Fluent;
using DataSurf.Core.Localization;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Chrome;
using DataSurf.Desktop.Shell.Settings;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// P4-1 数据编辑器与查看器页对话框级回归：网格字号、行高、值编辑器自动换行 / 最大行数、
/// NULL 显示、二进制显示经真实控件回写草稿，Apply 后落盘且重开仍在；未 Apply 改动随 Cancel 丢弃；
/// 恢复默认只作用当前页草稿。
/// </summary>
public sealed class SettingsDataEditorPageHeadlessTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ds-settings-data-editor-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task DataEditorControlsWriteDraftAndPersistOnApply()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.Load(path);
                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.Show();
                    dialog.SelectPageForTest(SettingsWindow.GridExportPageKey);
                    dialog.SetGridRowHeightForTest(36);
                    dialog.SetGridFontSizeForTest(14);
                    dialog.SetValueEditorWrapForTest(false);
                    dialog.SetValueEditorMaxLinesForTest(50);
                    dialog.SetNullDisplayForTest("∅");
                    dialog.SetBinaryDisplayForTest("base64");

                    var draft = dialog.DraftForTest;
                    var applyOk = dialog.ApplyForTest();
                    var reloaded = UiSettings.Load(path);

                    return (
                        ApplyOk: applyOk,
                        DraftRowHeight: draft.GridRowHeight,
                        DraftFontSize: draft.GridFontSize,
                        DraftWrap: draft.ValueEditorWrap,
                        DraftMaxLines: draft.ValueEditorMaxLines,
                        DraftNull: draft.NullDisplay,
                        DraftBinary: draft.BinaryDisplay,
                        ReloadedRowHeight: reloaded.GridRowHeight,
                        ReloadedFontSize: reloaded.GridFontSize,
                        ReloadedWrap: reloaded.ValueEditorWrap,
                        ReloadedMaxLines: reloaded.ValueEditorMaxLines,
                        ReloadedNull: reloaded.NullDisplay,
                        ReloadedBinary: reloaded.BinaryDisplay);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.True(snapshot.ApplyOk);
        Assert.Equal(36, snapshot.DraftRowHeight);
        Assert.Equal(14, snapshot.DraftFontSize, 3);
        Assert.False(snapshot.DraftWrap);
        Assert.Equal(50, snapshot.DraftMaxLines);
        Assert.Equal("∅", snapshot.DraftNull);
        Assert.Equal("base64", snapshot.DraftBinary);

        Assert.Equal(36, snapshot.ReloadedRowHeight);
        Assert.Equal(14, snapshot.ReloadedFontSize, 3);
        Assert.False(snapshot.ReloadedWrap);
        Assert.Equal(50, snapshot.ReloadedMaxLines);
        Assert.Equal("∅", snapshot.ReloadedNull);
        Assert.Equal("base64", snapshot.ReloadedBinary);
    }

    [Fact]
    public async Task CancelDiscardsUnappliedDataEditorChanges()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.Load(path);
                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.GridExportPageKey);
                    dialog.SetGridRowHeightForTest(36);
                    dialog.SetGridFontSizeForTest(11);
                    dialog.SetValueEditorWrapForTest(false);
                    dialog.SetValueEditorMaxLinesForTest(100);
                    dialog.SetNullDisplayForTest("NIL");
                    dialog.SetBinaryDisplayForTest("decimal");
                    // 不调 ApplyForTest：草稿不落盘，等价于 Cancel 丢弃。

                    var reloaded = UiSettings.Load(path);
                    return (
                        ReloadedRowHeight: reloaded.GridRowHeight,
                        ReloadedFontSize: reloaded.GridFontSize,
                        ReloadedWrap: reloaded.ValueEditorWrap,
                        ReloadedMaxLines: reloaded.ValueEditorMaxLines,
                        ReloadedNull: reloaded.NullDisplay,
                        ReloadedBinary: reloaded.BinaryDisplay);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(28, snapshot.ReloadedRowHeight);
        Assert.Equal(12, snapshot.ReloadedFontSize, 3);
        Assert.True(snapshot.ReloadedWrap);
        Assert.Equal(20, snapshot.ReloadedMaxLines);
        Assert.Equal("NULL", snapshot.ReloadedNull);
        Assert.Equal("hex", snapshot.ReloadedBinary);
    }

    [Fact]
    public async Task ResetDataEditorRestoresCurrentPageDefaults()
    {
        var path = Path.Combine(_folder, "ui.json");
        var snapshot = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = new UiSettings(path)
                {
                    GridRowHeight = 36,
                    GridFontSize = 14,
                    ValueEditorWrap = false,
                    ValueEditorMaxLines = 100,
                    NullDisplay = "NIL",
                    BinaryDisplay = "decimal",
                };
                settings.Save();

                var dialog = new SettingsWindow(settings, () => { });
                try
                {
                    dialog.SelectPageForTest(SettingsWindow.GridExportPageKey);
                    dialog.SetGridRowHeightForTest(36);
                    dialog.SetNullDisplayForTest("NIL");
                    dialog.ResetCurrentPageForTest();

                    var draft = dialog.DraftForTest;
                    return (
                        DraftRowHeight: draft.GridRowHeight,
                        DraftFontSize: draft.GridFontSize,
                        DraftWrap: draft.ValueEditorWrap,
                        DraftMaxLines: draft.ValueEditorMaxLines,
                        DraftNull: draft.NullDisplay,
                        DraftBinary: draft.BinaryDisplay);
                }
                finally
                {
                    dialog.Close();
                    RestoreGlobalState();
                }
            },
            CancellationToken.None);

        Assert.Equal(28, snapshot.DraftRowHeight);
        Assert.Equal(12, snapshot.DraftFontSize, 3);
        Assert.True(snapshot.DraftWrap);
        Assert.Equal(20, snapshot.DraftMaxLines);
        Assert.Equal("NULL", snapshot.DraftNull);
        Assert.Equal("hex", snapshot.DraftBinary);
    }

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
        }
    }

    /// <summary>
    /// 还原 Apply 过程改动的全局语言与主题，避免无头共享会话状态串到后续用例。
    /// </summary>
    private static void RestoreGlobalState()
    {
        LocalizationService.Instance.Apply(Languages.ZhCn);
        ThemeManager.Apply(true);
    }
}
