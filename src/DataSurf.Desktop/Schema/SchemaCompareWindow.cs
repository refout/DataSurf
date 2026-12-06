using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Abstractions;
using DataSurf.Core;
using DataSurf.Core.Connections;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema;
/// <summary>
/// 结构比较：选两条已保存连接，按“仅左 / 仅右 / 不同”列差异，
/// 生成从左到右的迁移脚本；界面不提供执行按钮。
/// </summary>
internal sealed class SchemaCompareWindow : Window
{
    private readonly SessionHost _host;
    private readonly IReadOnlyList<SavedConnection> _connections;
    private readonly ComboBox _left = new() { Width = 220 };
    private readonly ComboBox _right = new() { Width = 220 };
    private readonly TextBlock _summary = new() { FontSize = 12, Foreground = Palette.Muted };
    private readonly TextBlock _error = new() { FontSize = 11, Foreground = Palette.Error, IsVisible = false };
    private readonly ListBox _list = new() { Height = 220 };
    private readonly TextBox _script = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        FontFamily = FontFamily.Parse(Palette.MonoFont),
        FontSize = 12,
        TextWrapping = TextWrapping.NoWrap,
        Height = 220,
    };
    private readonly Action<string> _sendToEditor;

    public SchemaCompareWindow(SessionHost host, Action<string> sendToEditor)
    {
        _host = host;
        _sendToEditor = sendToEditor;
        _connections = ConnectionStore.Default.List();

        Title = "比较结构";
        Width = 900;
        Height = 640;
        MinHeight = 520;
        CanResize = true;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var names = _connections.Select(static connection => connection.Name).ToArray();
        _left.ItemsSource = names;
        _right.ItemsSource = names;
        _left.SelectedIndex = names.Length > 0 ? 0 : -1;
        _right.SelectedIndex = names.Length > 1 ? 1 : -1;

        var compare = new Button { Content = "比较", MinWidth = 88, IsDefault = true };
        compare.Click += async (_, _) => await CompareAsync();
        var export = new Button { Content = "导出 SQL", MinWidth = 88 };
        export.Click += async (_, _) => await ExportAsync();
        var toEditor = new Button { Content = "送入编辑器", MinWidth = 96 };
        toEditor.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_script.Text))
            {
                _sendToEditor(_script.Text);
                Close();
            }
        };
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var body = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "左", FontSize = 12, Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center },
                        _left,
                        new TextBlock { Text = "右", FontSize = 12, Foreground = Palette.Muted, VerticalAlignment = VerticalAlignment.Center },
                        _right,
                        compare,
                    },
                },
                _summary,
                _error,
                new Border
                {
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Child = _list,
                },
                new TextBlock { Text = "迁移脚本（左 → 右，只展示不执行）", FontSize = 12, Foreground = Palette.Muted },
                new Border
                {
                    BorderBrush = Palette.Border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Child = _script,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { export, toEditor, close },
                },
            },
        };

        Content = new ScrollViewer { Content = body, Margin = new Thickness(16) };
    }

    private async Task CompareAsync()
    {
        _error.IsVisible = false;
        _list.ItemsSource = null;
        _script.Text = string.Empty;
        _summary.Text = "读取两侧结构…";

        if (_left.SelectedIndex < 0 || _right.SelectedIndex < 0)
        {
            Fail("两侧都要选一条连接");
            return;
        }

        var leftConnection = _connections[_left.SelectedIndex];
        var rightConnection = _connections[_right.SelectedIndex];
        if (!leftConnection.ProviderId.Equals(rightConnection.ProviderId, StringComparison.OrdinalIgnoreCase))
        {
            Fail("两侧 provider 不同，只能比较同一 provider 的库");
            return;
        }

        try
        {
            var leftProfile = ConnectionStore.Default.ToProfile(leftConnection.Id);
            var rightProfile = ConnectionStore.Default.ToProfile(rightConnection.Id);
            await using var leftSession = await _host.OpenAsync(leftProfile, CancellationToken.None);
            await using var rightSession = await _host.OpenAsync(rightProfile, CancellationToken.None);
            var leftSnapshot = await SchemaCompare.SnapshotAsync(leftSession, CancellationToken.None);
            var rightSnapshot = await SchemaCompare.SnapshotAsync(rightSession, CancellationToken.None);
            var (differences, script) = SchemaCompare.Compare(leftSnapshot, rightSnapshot, leftConnection.ProviderId);

            _list.ItemsSource = differences
                .Select(difference => difference.Direction switch
                {
                    SchemaDiffKind.LeftOnly => "仅左侧有 · " + difference.Schema + "." + difference.Object,
                    SchemaDiffKind.RightOnly => "仅右侧有 · " + difference.Schema + "." + difference.Object,
                    _ => "两侧不同 · " + difference.Schema + "." + difference.Object,
                })
                .ToArray();
            _summary.Text = "仅左侧 " + differences.Count(d => d.Direction == SchemaDiffKind.LeftOnly)
                            + " 项，仅右侧 " + differences.Count(d => d.Direction == SchemaDiffKind.RightOnly)
                            + " 项，两侧不同 " + differences.Count(d => d.Direction == SchemaDiffKind.Changed) + " 项";
            _script.Text = string.IsNullOrWhiteSpace(script)
                ? "-- 没有需要生成的语句"
                : script;

            if (differences.Count > 0)
            {
                _list.ItemsSource = differences
                    .Select(difference => difference.Direction switch
                    {
                        SchemaDiffKind.LeftOnly => "仅左侧有 · " + difference.Schema + "." + difference.Object,
                        SchemaDiffKind.RightOnly => "仅右侧有 · " + difference.Schema + "." + difference.Object,
                        _ => "两侧不同 · " + difference.Schema + "." + difference.Object + "：" + string.Join("；", difference.Details),
                    })
                    .ToArray();
            }
        }
        catch (ProviderException ex)
        {
            Fail(ex.Message);
        }
    }

    private async Task ExportAsync()
    {
        if (string.IsNullOrWhiteSpace(_script.Text))
        {
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出迁移脚本",
            SuggestedFileName = "migration.sql",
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
        await File.WriteAllTextAsync(path, _script.Text);
        _summary.Text = "已导出：" + path;
    }

    private void Fail(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
        _summary.Text = string.Empty;
    }
}
