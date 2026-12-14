using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 测试连接：链接与状态在内容区底部、分隔线之上；版本/当前用户/可写性等详情不内联展开，
/// 改为点状态文字在西北方位弹出 Flyout，失焦/点外部/Esc 自动关闭。失败时错误文本同样进弹窗。
/// </summary>
internal sealed partial class ConnectDialog
{
    private Button? _testButton;
    private readonly TextBlock _testSummary = new()
    {
        FontSize = 12,
        Foreground = Palette.Muted,
        TextDecorations = TextDecorations.Underline,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly TextBlock _testDriverVersion = new() { FontSize = 11, Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _testDriverFull = new() { FontSize = 11, Foreground = Palette.Faint, VerticalAlignment = VerticalAlignment.Center };
    private readonly List<(string Label, string? Value)> _detailRows = new();
    private Flyout? _detailFlyout;

    private Control BuildTestConnectionPanel()
    {
        _testButton = CreateLinkButton("测试连接", HorizontalAlignment.Left);
        _testButton.Click += async (_, _) => await TestConnectionFromUiAsync();

        _testSummary.PointerPressed += (_, args) =>
        {
            OpenDetailFlyout();
            args.Handled = true;
        };

        _providerBox.SelectionChanged += (_, _) => RefreshTestDriverFull();
        RefreshTestDriverFull();

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _testButton, _testSummary },
        };

        // 链接行距底部分隔线 12px（DG 实测：文字 y 648–658，分隔线 y 670）。
        return new Border
        {
            Padding = new Thickness(16, 0, 16, 12),
            Child = row,
        };
    }

    /// <summary>按当前 provider 刷新完整驱动只读行：版本 / 文件路径 / 内置来源取自真实程序集，取不到回落「未知」。</summary>
    private void RefreshTestDriverFull() => _testDriverFull.Text = DriverInfo.DescribeFull(ProviderId);

    private async Task TestConnectionFromUiAsync()
    {
        if (_testButton is { } button)
        {
            button.IsEnabled = false;
        }

        _detailRows.Clear();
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
        _detailRows.Clear();
        if (result.Ok)
        {
            _testSummary.Text = "连接成功";
            _testSummary.Foreground = Palette.Success;
            _detailRows.Add(("版本", result.Version));
            _detailRows.Add(("当前用户", result.User));
            _detailRows.Add(("可写", result.Writable));
            return;
        }

        _testSummary.Text = "连接失败";
        _testSummary.Foreground = Palette.Error;
        _detailRows.Add(("错误", result.Error));
    }

    /// <summary>在状态文字西北方位弹出详情 Flyout；无详情时不打开。</summary>
    private void OpenDetailFlyout()
    {
        if (_detailRows.Count == 0)
        {
            return;
        }

        // DG 结果面板 border 235–546（宽 312）；内容左起 251，值列 294，标签列 43；行 ink 564–576 / 582–592，行距 18。
        // 内容宽 278 + Flyout 左右内边距 17×2 = 312；标签 44；行距 1 使 ink 间距 18。
        var panel = new StackPanel { Spacing = 1, MinWidth = 278 };
        foreach (var (label, value) in _detailRows)
        {
            panel.Children.Add(BuildDetailLine(label, value));
        }

        _detailFlyout ??= new Flyout
        {
            Placement = PlacementMode.TopEdgeAlignedLeft,
        };
        _detailFlyout.Content = panel;
        _detailFlyout.ShowAt(_testSummary);
    }

    private static DockPanel BuildDetailLine(string label, string? value)
    {
        var line = new DockPanel { LastChildFill = true };
        var labelBlock = new TextBlock
        {
            Text = label,
            Width = 44,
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
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 234,
        });
        return line;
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
