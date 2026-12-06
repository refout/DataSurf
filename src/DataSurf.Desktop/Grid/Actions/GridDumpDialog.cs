using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core.Sql;

namespace DataSurf.Desktop.Grid.Actions;

/// <summary>
/// 网格 dump 对话框：把选中行导出为按方言生成的 INSERT 语句（标识符引用、NULL、日期/二进制类型各按方言），
/// 可复制到剪贴板或存成 .sql 文件；不执行任何语句。
/// </summary>
internal sealed class GridDumpDialog : Window
{
    private readonly TextBox _body;
    private readonly TextBlock _summary;

    private GridDumpDialog(string title, IReadOnlyList<string> statements)
    {
        Title = "导出 INSERT · " + title;
        Width = 720;
        Height = 560;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _summary = new TextBlock
        {
            FontSize = 11,
            Foreground = Palette.Muted,
            Margin = new Thickness(16, 12, 16, 4),
            Text = statements.Count + " 条 INSERT 语句",
        };

        _body = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            FontSize = 12,
            Background = Palette.Surface,
            Foreground = Palette.Text,
            Margin = new Thickness(16, 4, 16, 8),
            Text = string.Join(Environment.NewLine, statements),
        };

        var copy = new Button { Content = "复制", MinWidth = 88 };
        copy.Click += async (_, _) => await ClipboardText.SetAsync(this, _body.Text ?? string.Empty);
        var save = new Button { Content = "保存文件", MinWidth = 96 };
        save.Click += async (_, _) => await SaveFileAsync();
        var close = new Button { Content = "关闭", MinWidth = 80, IsCancel = true };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16),
            Children = { copy, save, close },
        };

        var root = new DockPanel();
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(_summary);
        root.Children.Add(_body);
        Content = root;
    }

    public static void Show(Window owner, string title, IReadOnlyList<string> statements) =>
        new GridDumpDialog(title, statements).Show(owner);

    /// <summary>按方言为选中行生成 INSERT 语句；列清单跳过标识/计算列。</summary>
    public static IReadOnlyList<string> BuildStatements(
        QueryResult result,
        IReadOnlyList<int> rows,
        string? schema,
        string table,
        SqlDialect dialect,
        bool skipGenerated,
        bool skipComputed)
    {
        var keep = Enumerable.Range(0, result.Columns.Count)
            .Where(index => !ResultColumnOptionsWindow.ShouldSkip(
                result.Columns[index],
                skipComputed,
                skipGenerated))
            .ToArray();
        return CopyAsSql.InsertMany(schema, table, result, rows, keep, dialect);
    }

    internal static GridDumpDialog ForTest(IReadOnlyList<string> statements) => new("probe", statements);

    internal string? BodyForTest => _body.Text;

    private async Task SaveFileAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "保存 INSERT 脚本",
            DefaultExtension = "sql",
            FileTypeChoices = [new FilePickerFileType("SQL 脚本") { Patterns = ["*.sql"] }],
        });
        if (file is null)
        {
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(_body.Text ?? string.Empty);
    }
}
