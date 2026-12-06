using DataSurf.Core.Settings;

namespace DataSurf.Core.Tests;

/// <summary>P4-1 新增设置字段的落盘与回读往返。</summary>
public sealed class Settings1PersistenceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "datasurf-settings1-" + Guid.NewGuid().ToString("N"));

    public Settings1PersistenceTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_folder, "ui.json");

    [Fact]
    public void NewP4SettingsRoundTripThroughFile()
    {
        var settings = UiSettings.Load(FilePath);
        settings.UiFontSize = 14;
        settings.ToolWindowFont = "JetBrains Mono";
        settings.EditorFontFamily = "Consolas";
        settings.EditorLineHeight = 1.8;
        settings.EditorLigatures = true;
        settings.CursorStyle = "block";
        settings.CursorBlink = false;
        settings.FoldingEnabled = false;
        settings.SmartCompletion = false;
        settings.SmartBrackets = false;
        settings.SmartQuotes = false;
        settings.DriverDirectory = "C:\\drivers\\pg";
        settings.DefaultSchema = "reporting";
        settings.DefaultDialect = "mysql";
        settings.SchemaSearchPath = "public,audit";
        settings.TransactionMode = "manual";
        settings.ConfirmBeforeExecute = true;
        settings.ValueEditorWrap = false;
        settings.ValueEditorMaxLines = 50;
        settings.NullDisplay = "<NULL>";
        settings.BinaryDisplay = "base64";
        settings.LogDirectory = "C:\\logs\\datasurf";
        settings.ExportDiagnostics = true;
        settings.ShortcutOverrides["execute.statement"] = "Ctrl+E";
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.False(loaded.LoadFailed);
        Assert.Equal(14, loaded.UiFontSize);
        Assert.Equal("JetBrains Mono", loaded.ToolWindowFont);
        Assert.Equal("Consolas", loaded.EditorFontFamily);
        Assert.Equal(1.8, loaded.EditorLineHeight, 3);
        Assert.True(loaded.EditorLigatures);
        Assert.Equal("block", loaded.CursorStyle);
        Assert.False(loaded.CursorBlink);
        Assert.False(loaded.FoldingEnabled);
        Assert.False(loaded.SmartCompletion);
        Assert.False(loaded.SmartBrackets);
        Assert.False(loaded.SmartQuotes);
        Assert.Equal("C:\\drivers\\pg", loaded.DriverDirectory);
        Assert.Equal("reporting", loaded.DefaultSchema);
        Assert.Equal("mysql", loaded.DefaultDialect);
        Assert.Equal("public,audit", loaded.SchemaSearchPath);
        Assert.Equal("manual", loaded.TransactionMode);
        Assert.True(loaded.ConfirmBeforeExecute);
        Assert.False(loaded.ValueEditorWrap);
        Assert.Equal(50, loaded.ValueEditorMaxLines);
        Assert.Equal("<NULL>", loaded.NullDisplay);
        Assert.Equal("base64", loaded.BinaryDisplay);
        Assert.Equal("C:\\logs\\datasurf", loaded.LogDirectory);
        Assert.True(loaded.ExportDiagnostics);
        Assert.Equal("Ctrl+E", loaded.ShortcutOverrides["execute.statement"]);
    }

    [Fact]
    public void NewSettingsFallBackToDefaultsOnCorruptFile()
    {
        File.WriteAllText(FilePath, "{ broken");

        var loaded = UiSettings.Load(FilePath);

        Assert.True(loaded.LoadFailed);
        Assert.Equal(12, loaded.UiFontSize);
        Assert.Equal(1.5, loaded.EditorLineHeight, 3);
        Assert.True(loaded.CursorBlink);
        Assert.True(loaded.FoldingEnabled);
        Assert.True(loaded.SmartCompletion);
        Assert.True(loaded.SmartBrackets);
        Assert.True(loaded.SmartQuotes);
        Assert.Equal("auto", loaded.TransactionMode);
        Assert.True(loaded.ValueEditorWrap);
        Assert.Equal(20, loaded.ValueEditorMaxLines);
        Assert.Equal("NULL", loaded.NullDisplay);
        Assert.Equal("hex", loaded.BinaryDisplay);
        Assert.Empty(loaded.ShortcutOverrides);
    }

    [Fact]
    public void ClampLineHeightAndMaxLines()
    {
        var settings = UiSettings.Load(FilePath);
        settings.EditorLineHeight = 99;
        settings.ValueEditorMaxLines = 9999;
        settings.Save();

        var loaded = UiSettings.Load(FilePath);

        Assert.Equal(2.5, loaded.EditorLineHeight, 3);
        Assert.Equal(200, loaded.ValueEditorMaxLines);
    }
}
