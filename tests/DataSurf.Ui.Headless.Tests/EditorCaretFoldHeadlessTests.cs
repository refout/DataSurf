using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Folding;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Settings;
using DataSurf.Desktop.Editors.Gutter;
using DataSurf.Desktop.Shell.Chrome;

namespace DataSurf.Ui.Headless.Tests;

/// <summary>
/// #28 光标色与折叠标记三态回归：光标画刷取 <see cref="Palette.Accent"/>；折叠标记常态框线取
/// <see cref="Palette.Muted"/>、常态底取 <see cref="Palette.GutterBackground"/>，悬停框线/字形笔取
/// <see cref="Palette.TextStrong"/>、悬停底取 <see cref="Palette.RowHover"/>；标记命中区即其
/// <see cref="Control.Bounds"/>。深色与浅色两套口径分别断言，既有断言只收紧不放宽。
/// </summary>
public sealed class EditorCaretFoldHeadlessTests
{
    private const string FoldableSql = "select 1;\nbegin\n  select 2;\nend;\n";

    private sealed record PaletteState(
        string CaretColor,
        string FoldMarkerBrush,
        string FoldMarkerBackground,
        string FoldHoverBrush,
        string FoldHoverBackground);

    [Fact]
    public async Task DarkTheme_CaretAndFoldMarkersMapToPalette()
    {
        var state = await DispatchShellAsync(dark: true);

        Assert.Equal("#3574F0", state.CaretColor);
        Assert.Equal("#9A9EA6", state.FoldMarkerBrush);
        Assert.Equal("#26282D", state.FoldMarkerBackground);
        Assert.Equal("#DFE1E5", state.FoldHoverBrush);
        Assert.Equal("#232528", state.FoldHoverBackground);
        Assert.NotEqual(state.FoldMarkerBrush, state.FoldHoverBrush);
        Assert.NotEqual(state.FoldMarkerBackground, state.FoldHoverBackground);
    }

    [Fact]
    public async Task LightTheme_CaretAndFoldMarkersMapToPalette()
    {
        var state = await DispatchShellAsync(dark: false);

        Assert.Equal("#2F6FEB", state.CaretColor);
        Assert.Equal("#5F6672", state.FoldMarkerBrush);
        Assert.Equal("#ECEEF1", state.FoldMarkerBackground);
        Assert.Equal("#16191D", state.FoldHoverBrush);
        Assert.Equal("#F2F6FC", state.FoldHoverBackground);
        Assert.NotEqual(state.FoldMarkerBrush, state.FoldHoverBrush);
        Assert.NotEqual(state.FoldMarkerBackground, state.FoldHoverBackground);
    }

    [Fact]
    public async Task FoldMarker_IsCenteredInFixedSlot_WithHitBounds()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var editor = new TextEditor { Text = FoldableSql };
                var foldingManager = FoldingManager.Install(editor.TextArea);
                for (var i = 0; i < editor.TextArea.LeftMargins.Count; i++)
                {
                    if (editor.TextArea.LeftMargins[i] is FoldingMargin existing && existing is not CompactFoldingMargin)
                    {
                        var compact = new CompactFoldingMargin { FoldingManager = foldingManager };
                        editor.TextArea.LeftMargins.RemoveAt(i);
                        editor.TextArea.LeftMargins.Insert(i, compact);
                        break;
                    }
                }

                var endOffset = editor.Document.Text.Length;
                foldingManager.UpdateFoldings(new[] { new NewFolding(0, Math.Max(endOffset, 1)) }, -1);

                var window = new Window { Content = editor };
                window.Show();
                window.Measure(new Size(640, 320));
                window.Arrange(new Rect(0, 0, 640, 320));
                Dispatcher.UIThread.RunJobs();

                var margin = editor.TextArea.LeftMargins.OfType<CompactFoldingMargin>().FirstOrDefault();
                var markers = margin?.MarkersForTest ?? Array.Empty<Control>();
                var first = markers.FirstOrDefault();
                return new
                {
                    MarkerCount = markers.Count,
                    MarkerWidth = first?.Bounds.Width ?? 0,
                    MarkerHeight = first?.Bounds.Height ?? 0,
                    MarginWidth = margin?.DesiredSize.Width ?? 0,
                    NormalBrush = BrushHex(margin?.FoldingMarkerBrush),
                    HoverBrush = BrushHex(margin?.SelectedFoldingMarkerBrush),
                };
            },
            CancellationToken.None);

        Assert.True(report.MarkerCount > 0, "BEGIN/END 块应至少挂出一个折叠标记");
        Assert.Equal(Tokens.EditorFoldingMarginWidth, report.MarginWidth, 3);
        Assert.Equal(Tokens.EditorFoldingMarginWidth, report.MarkerWidth, 3);
        Assert.Equal(Tokens.EditorFoldingMarginWidth, report.MarkerHeight, 3);
        Assert.Equal("#9A9EA6", report.NormalBrush);
        Assert.Equal("#DFE1E5", report.HoverBrush);
    }

    [Fact]
    public async Task CaretBrush_IsPaletteAccent_AndDiffersBodyCode()
    {
        var report = await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                settings.FoldingEnabled = true;
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.SetEditorTextForTest(FoldableSql);
                    window.ApplySettingsForTest();
                    var caret = window.CaretBrushForTest;
                    return new
                    {
                        Window = window,
                        IsAccent = ReferenceEquals(Palette.Accent, caret),
                        CaretHex = BrushHex(caret),
                        CodeHex = BrushHex(Palette.Code),
                    };
                }
                finally
                {
                    window.Close();
                    ThemeManager.Apply(true);
                }
            },
            CancellationToken.None);

        Assert.True(report.IsAccent, "光标画刷未取 Palette.Accent");
        Assert.NotEqual(report.CaretHex, report.CodeHex);
    }

    private static async Task<PaletteState> DispatchShellAsync(bool dark)
    {
        return await HeadlessFixture.Session.Dispatch(
            () =>
            {
                EnsureTheme();
                var settings = UiSettings.CreateDefault();
                settings.FoldingEnabled = true;
                var host = new SessionHost(Array.Empty<IProviderFactory>());
                var window = new ShellWindow(host, settings);
                try
                {
                    window.SetEditorTextForTest(FoldableSql);
                    window.ApplySettingsForTest();
                    if (dark)
                    {
                        window.ApplyDarkThemeForTest();
                    }
                    else
                    {
                        window.ApplyLightThemeForTest();
                    }

                    var parsed = Parse(window.ParityEditorStateForTest());
                    return new PaletteState(
                        parsed["caretColor"],
                        parsed["foldMarkerBrush"],
                        parsed["foldMarkerBackground"],
                        parsed["foldHoverBrush"],
                        parsed["foldHoverBackground"]);
                }
                finally
                {
                    window.Close();
                    ThemeManager.Apply(true);
                }
            },
            CancellationToken.None);
    }

    private static Dictionary<string, string> Parse(string state)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in state.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = line.IndexOf('=');
            if (separator > 0)
            {
                result[line[..separator]] = line[(separator + 1)..];
            }
        }

        return result;
    }

    private static string BrushHex(IBrush? brush) =>
        brush is SolidColorBrush solid
            ? $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}"
            : "none";

    private static void EnsureTheme()
    {
        if (Application.Current!.Styles.Count == 0)
        {
            Application.Current.Styles.Add(new FluentTheme());
            Application.Current.Styles.Add(
                new StyleInclude(new Uri("avares://AvaloniaEdit/"))
                {
                    Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
                });
        }
    }
}
