using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Ddl;

/// <summary>
/// DDL 预览窗：普通定义预览与两段 DDL 比较复用同一个窗口，
/// 复制、另存为、在控制台打开三个入口也只挂这一处。只读展示，不在窗内执行 DDL。
/// </summary>
internal sealed class DdlPreviewWindow : Window
{
    private readonly Action<string>? _openInConsole;
    private string _currentText;

    private DdlPreviewWindow(string title, string subtitle, string currentText, Action<string>? openInConsole)
    {
        Title = title;
        Width = 760;
        Height = 560;
        MinWidth = 520;
        MinHeight = 360;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _currentText = currentText;
        _openInConsole = openInConsole;

        var header = new TextBlock
        {
            Text = subtitle,
            FontSize = 12,
            Foreground = Palette.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };

        var copy = new Button { Content = "复制", MinWidth = 88 };
        copy.Click += async (_, _) => await CopyAsync();
        var save = new Button { Content = "另存为…", MinWidth = 88 };
        save.Click += async (_, _) => await SaveAsync();
        var open = new Button { Content = "在控制台打开", MinWidth = 110 };
        open.Click += (_, _) => OpenInConsole();
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { copy, save, open, close },
        };

        var root = new DockPanel { Margin = new Thickness(16, 14, 16, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        root.Children.Add(new StackPanel { Children = { header, BodyPlaceholder } });

        Content = root;
    }

    /// <summary>比较模式先占位，工厂方法装配后替换。</summary>
    internal Control BodyPlaceholder { get; private set; } = new Panel();

    /// <summary>普通 DDL 预览。</summary>
    public static DdlPreviewWindow ForDdl(string title, string subtitle, string ddl, Action<string>? openInConsole)
    {
        var window = new DdlPreviewWindow(title, subtitle, ddl, openInConsole);
        var body = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            FontFamily = FontFamily.Parse(Palette.MonoFont),
            FontSize = 12,
            Foreground = Palette.Code,
            Background = Palette.Background,
            BorderThickness = new Thickness(1),
            BorderBrush = Palette.Border,
            TextWrapping = TextWrapping.NoWrap,
            MinHeight = 280,
            Text = ddl,
        };
        window.BodyPlaceholder = body;
        ReplaceBody(window, body);
        return window;
    }

    /// <summary>两段 DDL 比较：左侧与右侧定义并排语义由 <see cref="DiffView"/> 逐行着色。</summary>
    public static DdlPreviewWindow ForDiff(
        string leftTitle,
        string leftDdl,
        string rightTitle,
        string rightDdl,
        Action<string>? openInConsole)
    {
        var combined = leftDdl + Environment.NewLine + Environment.NewLine + rightDdl;
        var window = new DdlPreviewWindow("比较 DDL", leftTitle + "  ↔  " + rightTitle, combined, openInConsole);
        var diff = SchemaDdlDiff.Compare(leftDdl, rightDdl);
        var view = new DiffView(diff);
        window.BodyPlaceholder = view;
        ReplaceBody(window, view);
        return window;
    }

    /// <summary>自检用：当前窗口展示的 DDL 正文。</summary>
    internal string CurrentDdlForTest => _currentText;

    private static void ReplaceBody(DdlPreviewWindow window, Control body)
    {
        if (window.Content is not DockPanel root)
        {
            return;
        }

        if (root.Children.FirstOrDefault(static child => child is StackPanel) is StackPanel host)
        {
            host.Children.RemoveAt(1);
            host.Children.Add(body);
        }
    }

    private async Task CopyAsync()
    {
        await ClipboardText.SetAsync(this, _currentText);
    }

    private async Task SaveAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "保存 DDL",
            SuggestedFileName = "definition.sql",
            DefaultExtension = "sql",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("SQL") { Patterns = new[] { "*.sql" } },
            },
        });

        if (file is null)
        {
            return;
        }

        var path = file.TryGetLocalPath() ?? Path.Combine(Path.GetTempPath(), file.Name);
        await File.WriteAllTextAsync(path, _currentText);
    }

    private void OpenInConsole()
    {
        if (!string.IsNullOrWhiteSpace(_currentText))
        {
            _openInConsole?.Invoke(_currentText);
        }

        Close();
    }
}
