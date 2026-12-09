using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Styling;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Shell.Settings;

internal sealed partial class SettingsWindow
{
    internal const string AppearancePageKey = "Appearance";
    internal const string EditorPageKey = "Editor";
    internal const string DataSourcesPageKey = "Data Sources";
    internal const string SqlExecutionPageKey = "SQL Execution";
    internal const string GridExportPageKey = "Grid & Export";
    internal const string KeymapPageKey = "Keymap";
    internal const string DiagnosticsPageKey = "Diagnostics";

    internal static readonly SettingPage[] Pages =
    {
        new(AppearancePageKey, "Appearance", "palette",
            new[] { "theme", "color", "density", "font size", "tool window font", "language" },
            "Appearance Page Description"),
        new(EditorPageKey, "Editor", "type",
            new[] { "font", "font size", "line height", "ligatures", "caret", "folding", "brackets", "quotes", "completion", "line numbers", "inspections", "spelling" },
            "Editor Page Description"),
        new(DataSourcesPageKey, "Data Sources", "database",
            new[] { "connection", "driver directory", "schema", "dialect", "resolution scope", "datasource" },
            "Data Sources Page Description"),
        new(SqlExecutionPageKey, "SQL Execution", "flash",
            new[] { "rows", "limit", "timeout", "transaction", "auto-commit", "manual", "confirm" },
            "SQL Execution Page Description"),
        new(GridExportPageKey, "Grid & Export", "table",
            new[] { "row height", "grid", "value editor", "wrap", "null", "binary", "export", "format", "encoding" },
            "Grid Export Page Description"),
        new(KeymapPageKey, "Keymap", "key",
            new[] { "keymap", "scheme", "shortcut", "conflict", "reset" },
            "Keymap Page Description"),
        new(DiagnosticsPageKey, "Diagnostics", "activity",
            new[] { "log", "level", "log directory", "diagnostics export", "timezone", "restore", "lock", "policy", "config pack" },
            "Diagnostics Page Description"),
    };

    private void BuildNavigation()
    {
        _nav.Width = 240;
        _nav.Background = Palette.SurfaceAlt;
        _nav.BorderThickness = new Thickness(0);
        _nav.Padding = new Thickness(8, 4);
        _nav.ItemsSource = Pages;
        _nav.ItemTemplate = new FuncDataTemplate<SettingPage>((page, _) =>
        {
            if (page is null)
            {
                return new Panel();
            }

            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    Icons.View(page.Icon, 16, Palette.Muted),
                    new TextBlock
                    {
                        Text = Ui.T(page.Title),
                        FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
        }, supportsRecycling: true);
        _nav.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(ListBoxItem.MinHeightProperty, 32d),
                new Setter(ListBoxItem.PaddingProperty, new Thickness(12, 8)),
                new Setter(Avalonia.Controls.Primitives.TemplatedControl.FontSizeProperty, 12d),
            },
        });
        _nav.SelectionChanged += (_, _) =>
        {
            if (_nav.SelectedItem is SettingPage page)
            {
                ShowPage(page.Key);
            }
        };
        _nav.SelectedIndex = 0;
    }

    /// <summary>左侧树节点目录：标题、图标、搜索关键词与页说明。</summary>
    internal sealed record SettingPage(string Key, string Title, string Icon, string[] Keywords, string Description);
}
