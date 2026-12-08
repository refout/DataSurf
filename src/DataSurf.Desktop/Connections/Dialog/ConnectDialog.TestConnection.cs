using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 测试连接：独立结果区回显版本、当前用户、可写性；失败时原样显示底层错误文本。
/// </summary>
internal sealed partial class ConnectDialog
{
    private Button? _testButton;
    private readonly TextBlock _testSummary = new() { FontSize = 12, Foreground = Palette.Muted };
    private readonly TextBlock _testDriverVersion = new() { FontSize = 11, Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _testRows = new() { Spacing = 4 };

    private Control BuildTestConnectionPanel()
    {
        _testButton = new Button { Content = "测试连接", MinWidth = 88, Height = 32, MinHeight = 32, Padding = new Thickness(12, 0) };
        _testButton.Click += async (_, _) => await TestConnectionFromUiAsync();

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _testButton, _testDriverVersion, _testSummary },
        };

        return new Border
        {
            Padding = new Thickness(16, 12),
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel { Spacing = 8, Children = { header, _testRows } },
        };
    }

    private async Task TestConnectionFromUiAsync()
    {
        if (_testButton is { } button)
        {
            button.IsEnabled = false;
        }

        _testRows.Children.Clear();
        _testSummary.Text = "正在连接…";
        _testSummary.Foreground = Palette.Muted;
        try
        {
            var result = await TestConnectionAsync();
            RenderTestResult(result);
        }
        finally
        {
            if (_testButton is { } enabledButton)
            {
                enabledButton.IsEnabled = true;
            }
        }
    }

    private async Task<TestConnectionResult> TestConnectionAsync()
    {
        var profile = BuildProfile();
        if (profile is null)
        {
            return new TestConnectionResult(false, null, null, null, _error.Text);
        }

        if (_openSession is null)
        {
            return new TestConnectionResult(false, null, null, null, "未提供连接宿主，无法测试连接");
        }

        try
        {
            await using var session = await _openSession(profile);
            var version = await ProbeScalarAsync(session, ConnectionProbe.VersionSql(profile.ProviderId));
            var user = await ProbeScalarAsync(session, ConnectionProbe.UserSql(profile.ProviderId));
            var writable = session.ReadOnly ? "只读会话" : "可写会话";
            return new TestConnectionResult(true, version ?? "未提供", user ?? "未提供", writable, null);
        }
        catch (Exception ex)
        {
            return new TestConnectionResult(false, null, null, null, ex.Message);
        }
    }

    private static async Task<string?> ProbeScalarAsync(IDbSession session, string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return null;
        }

        var result = await session.ExecuteAsync(sql, CancellationToken.None);
        return result.Rows.Count > 0 && result.Rows[0].Length > 0
            ? Convert.ToString(result.Rows[0][0], CultureInfo.InvariantCulture)
            : null;
    }

    private void RenderTestResult(TestConnectionResult result)
    {
        _testRows.Children.Clear();
        if (result.Ok)
        {
            _testSummary.Text = "连接成功";
            _testSummary.Foreground = Palette.Success;
            AddTestRow("版本", result.Version);
            AddTestRow("当前用户", result.User);
            AddTestRow("可写", result.Writable);
            return;
        }

        _testSummary.Text = "连接失败";
        _testSummary.Foreground = Palette.Error;
        _testRows.Children.Add(new TextBox
        {
            IsReadOnly = true,
            Text = result.Error,
            FontFamily = Palette.MonoFont,
            TextWrapping = TextWrapping.Wrap,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
        });
    }

    private void AddTestRow(string label, string? value)
    {
        var line = new DockPanel { LastChildFill = true };
        var labelBlock = new TextBlock
        {
            Text = label,
            Width = 80,
            FontSize = 12,
            Foreground = Palette.Muted,
            VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(labelBlock, Dock.Left);
        line.Children.Add(labelBlock);
        line.Children.Add(new TextBlock
        {
            Text = value ?? "未提供",
            FontSize = 12,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
        });
        line.Margin = new Avalonia.Thickness(0, 4, 0, 0);
        _testRows.Children.Add(line);
    }

    internal sealed record TestConnectionResult(bool Ok, string? Version, string? User, string? Writable, string? Error);
}

/// <summary>按 provider 选探针 SQL；不支持的库返回 null，结果区显示“未提供”。</summary>
internal static class ConnectionProbe
{
    public static string? VersionSql(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "select version()",
        "mysql" => "select version()",
        "sqlserver" or "mssql" => "select @@version",
        "sqlite" => "select sqlite_version()",
        _ => null,
    };

    public static string? UserSql(string providerId) => providerId.ToLowerInvariant() switch
    {
        "postgres" or "postgresql" => "select current_user",
        "mysql" => "select current_user()",
        "sqlserver" or "mssql" => "select SUSER_SNAME()",
        _ => null,
    };
}
