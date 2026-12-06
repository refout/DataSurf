using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DataSurf.Core.Diagnostics;

namespace DataSurf.Desktop.Shell;
/// <summary>
/// 导出诊断包：列清包里有什么，用户逐项剔除；勾了语句要先看风险提示才让导出。
/// </summary>
internal sealed class DiagnosticsWindow : Window
{
    private readonly CheckBox _logs = new() { Content = "最近 200 条日志", IsChecked = true };
    private readonly CheckBox _connections = new() { Content = "连接配置（密码字段留空）", IsChecked = true };
    private readonly CheckBox _settings = new() { Content = "界面设置", IsChecked = true };
    private readonly CheckBox _localStore = new() { Content = "本地库结构版本与文件清单", IsChecked = true };
    private readonly CheckBox _statements = new();
    private readonly TextBlock _warning = new();
    private readonly TextBlock _result = new();

    public DiagnosticsWindow()
    {
        Title = "导出诊断包";
        Width = 560;
        Height = 460;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        var count = DiagnosticsPackage.StatementCount();
        _statements.Content = "附加最近 " + count + " 条语句原文（默认不含）";

        _warning.Text = "语句原文可能包含表名、字段值等业务信息，导出前请确认接收方；结果集任何情况下都不包含。";
        _warning.FontSize = 11;
        _warning.Foreground = Palette.Error;
        _warning.TextWrapping = TextWrapping.Wrap;
        _warning.IsVisible = false;
        _warning.Margin = new Thickness(0, 6, 0, 0);

        _statements.IsCheckedChanged += (_, _) => _warning.IsVisible = _statements.IsChecked == true;

        _result.FontSize = 11;
        _result.Foreground = Palette.Muted;
        _result.TextWrapping = TextWrapping.Wrap;

        var heading = new TextBlock
        {
            Text = "诊断包内容",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
        };

        var hint = new TextBlock
        {
            Text = "版本 " + AppInfo.Version + " · 符号 " + AppInfo.SymbolsId + " · 不含语句原文与结果值",
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(0, 4, 0, 12),
        };

        var cancel = new Button { Content = "取消", MinWidth = 80 };
        cancel.Click += (_, _) => Close();

        var export = new Button { Content = "导出…", MinWidth = 80 };
        export.Click += async (_, _) => await ExportAsync();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
            Children = { cancel, export },
        };

        var options = new StackPanel
        {
            Children =
            {
                heading,
                hint,
                _logs,
                _connections,
                _settings,
                _localStore,
                _statements,
                _warning,
            },
        };

        var body = new DockPanel { Margin = new Thickness(18, 16, 18, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        DockPanel.SetDock(_result, Dock.Bottom);
        body.Children.Add(_result);
        body.Children.Add(options);

        Content = body;
    }

    private async Task ExportAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "保存诊断包",
            SuggestedFileName = "datasurf-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
            DefaultExtension = "zip",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("ZIP") { Patterns = new[] { "*.zip" } },
            },
        });

        if (file is null)
        {
            return;
        }

        try
        {
            var path = file.TryGetLocalPath()
                       ?? Path.Combine(Path.GetTempPath(), file.Name);
            var options = new DiagnosticsOptions(
                _logs.IsChecked == true,
                _connections.IsChecked == true,
                _settings.IsChecked == true,
                _localStore.IsChecked == true,
                _statements.IsChecked == true);
            var result = DiagnosticsPackage.Export(path, options, "desktop");
            _result.Text = "已导出：" + result.Path + "（" + result.Bytes + " B）\n" + string.Join("\n", result.Items);
            _result.Foreground = Palette.Success;
        }
        catch (Exception ex)
        {
            _result.Text = "导出失败：" + ex.Message;
            _result.Foreground = Palette.Error;
        }
    }
}
