using DataSurf.Core.Settings;
using DataSurf.Desktop.Shell.Settings.Models;

namespace DataSurf.Ui.Tests;

/// <summary>P4-1 键位目录、冲突检测与草稿新字段往返。</summary>
public sealed class Settings1KeymapTests
{
    [Fact]
    public void FindConflictsGroupsDuplicateShortcuts()
    {
        var entries = new[]
        {
            ("editor.a", "Ctrl+E"),
            ("editor.b", "Ctrl+E"),
            ("editor.c", "Ctrl+K"),
        };

        var conflicts = KeymapCatalog.FindConflicts(entries);

        Assert.Single(conflicts);
        Assert.Equal("Ctrl+E", conflicts[0].Shortcut);
        Assert.Equal(2, conflicts[0].ActionIds.Count);
    }

    [Fact]
    public void FindConflictsIgnoresEmptyShortcuts()
    {
        var entries = new[]
        {
            ("editor.a", string.Empty),
            ("editor.b", "   "),
        };

        Assert.Empty(KeymapCatalog.FindConflicts(entries));
    }

    [Fact]
    public void NormalizeTrimsAndCapitalizesParts()
    {
        Assert.Equal("Ctrl+E", KeymapCatalog.Normalize(" ctrl + e "));
        Assert.Equal("Ctrl+Shift+K", KeymapCatalog.Normalize("ctrl+shift+k"));
    }

    [Fact]
    public void ResolvePrefersOverrideOverSchemeDefault()
    {
        var overrides = new Dictionary<string, string> { ["execute.statement"] = "Ctrl+E" };

        var resolved = KeymapCatalog.Resolve("default", "execute.statement", overrides);

        Assert.Equal("Ctrl+E", resolved);
    }

    [Fact]
    public void ResolveFallsBackToSchemeDefault()
    {
        var defaultScheme = KeymapCatalog.Resolve("default", "execute.statement",
            new Dictionary<string, string>());
        var ideaScheme = KeymapCatalog.Resolve("idea", "execute.statement",
            new Dictionary<string, string>());

        Assert.Equal("F5", defaultScheme);
        Assert.Equal("Ctrl+Enter", ideaScheme);
    }

    [Fact]
    public void SuggestFreePrefersShiftVariantWhenFree()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Ctrl+E" };

        Assert.Equal("Ctrl+Shift+E", KeymapCatalog.SuggestFree("Ctrl+E", taken));
    }

    [Fact]
    public void SuggestFreeFallsBackToAltWhenShiftTaken()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Ctrl+E", "Ctrl+Shift+E" };

        Assert.Equal("Alt+E", KeymapCatalog.SuggestFree("Ctrl+E", taken));
    }

    [Fact]
    public void SuggestFreeReturnsEmptyWhenAllVariantsTaken()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Ctrl+E", "Ctrl+Shift+E", "Alt+E", "Ctrl+Alt+E",
        };

        Assert.Equal(string.Empty, KeymapCatalog.SuggestFree("Ctrl+E", taken));
    }

    [Fact]
    public void ConflictCarriesFreeSuggestion()
    {
        var entries = new[]
        {
            ("editor.a", "Ctrl+E"),
            ("editor.b", "Ctrl+E"),
            ("editor.c", "Ctrl+K"),
        };

        var conflicts = KeymapCatalog.FindConflicts(entries);

        Assert.Single(conflicts);
        Assert.Equal("Ctrl+Shift+E", conflicts[0].Suggestion);
    }

    [Fact]
    public void DraftCapturesAndAppliesNewFields()
    {
        var settings = new UiSettings(string.Empty)
        {
            UiFontSize = 14,
            ToolWindowFont = "JetBrains Mono",
            EditorFontFamily = "Consolas",
            EditorLineHeight = 1.8,
            EditorLigatures = true,
            CursorStyle = "block",
            CursorBlink = false,
            FoldingEnabled = false,
            SmartCompletion = false,
            SmartBrackets = false,
            SmartQuotes = false,
            DriverDirectory = "C:\\drivers",
            DefaultSchema = "reporting",
            DefaultDialect = "mysql",
            SchemaSearchPath = "public,audit",
            TransactionMode = "manual",
            ConfirmBeforeExecute = true,
            ValueEditorWrap = false,
            ValueEditorMaxLines = 50,
            NullDisplay = "<NULL>",
            BinaryDisplay = "base64",
            LogDirectory = "C:\\logs",
            ExportDiagnostics = true,
        };
        settings.ShortcutOverrides["execute.statement"] = "Ctrl+E";

        var draft = Draft.Capture(settings);
        var restored = new UiSettings(string.Empty);
        Draft.ApplyTo(restored, draft);

        Assert.Equal(14, restored.UiFontSize);
        Assert.Equal("JetBrains Mono", restored.ToolWindowFont);
        Assert.Equal("Consolas", restored.EditorFontFamily);
        Assert.Equal(1.8, restored.EditorLineHeight, 3);
        Assert.True(restored.EditorLigatures);
        Assert.Equal("block", restored.CursorStyle);
        Assert.False(restored.CursorBlink);
        Assert.False(restored.FoldingEnabled);
        Assert.False(restored.SmartCompletion);
        Assert.False(restored.SmartBrackets);
        Assert.False(restored.SmartQuotes);
        Assert.Equal("C:\\drivers", restored.DriverDirectory);
        Assert.Equal("reporting", restored.DefaultSchema);
        Assert.Equal("mysql", restored.DefaultDialect);
        Assert.Equal("public,audit", restored.SchemaSearchPath);
        Assert.Equal("manual", restored.TransactionMode);
        Assert.True(restored.ConfirmBeforeExecute);
        Assert.False(restored.ValueEditorWrap);
        Assert.Equal(50, restored.ValueEditorMaxLines);
        Assert.Equal("<NULL>", restored.NullDisplay);
        Assert.Equal("base64", restored.BinaryDisplay);
        Assert.Equal("C:\\logs", restored.LogDirectory);
        Assert.True(restored.ExportDiagnostics);
        Assert.Equal("Ctrl+E", restored.ShortcutOverrides["execute.statement"]);
    }
}
