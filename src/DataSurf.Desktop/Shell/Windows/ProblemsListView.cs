using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Desktop.Localization;
using DataSurf.Sql.Structure;

namespace DataSurf.Desktop.Shell.Windows;

/// <summary>
/// 问题列表工具窗：把编辑器覆盖层（<see cref="Editors.SqlDiagnosticOverlay"/>）上的诊断
/// 汇总成一行一条的列表，列出严重级别 / 位置 / 消息；双击或回车跳到编辑器对应偏移。
/// 列表项全部显式构造 TextBlock，不走绑定表达式或 DisplayMemberBinding，AOT/裁剪安全。
/// </summary>
internal sealed class ProblemsListView : Window
{
    private readonly ListBox _list = new();
    private readonly TextBlock _status = new();
    private readonly Action<SqlDiagnostic> _onJump;
    private readonly List<SqlDiagnostic> _diagnostics = new();

    public ProblemsListView(Action<SqlDiagnostic> onJump)
    {
        _onJump = onJump;

        Title = Ui.T("Problems");
        Width = 760;
        Height = 420;
        MinWidth = 480;
        MinHeight = 260;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _status.FontSize = 11;
        _status.Foreground = Palette.Faint;
        _status.Margin = new Thickness(12, 8, 12, 4);
        _status.TextTrimming = TextTrimming.CharacterEllipsis;

        _list.DoubleTapped += (_, _) => JumpSelected();
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                JumpSelected();
            }
        };

        var body = new DockPanel();
        DockPanel.SetDock(_status, Dock.Top);
        body.Children.Add(_status);
        body.Children.Add(_list);
        Content = body;
    }

    /// <summary>用最新诊断集合重建列表；位置文案由外壳按编辑器文档算好传入。</summary>
    public void Reload(IReadOnlyList<SqlDiagnostic> diagnostics, Func<SqlDiagnostic, string?> locationLabel)
    {
        _diagnostics.Clear();
        _diagnostics.AddRange(diagnostics);

        var rows = diagnostics
            .Select(diagnostic => BuildRow(diagnostic, locationLabel(diagnostic)))
            .ToArray();
        _list.ItemsSource = rows;
        _status.Text = diagnostics.Count == 0
            ? Ui.T("No Diagnostics")
            : Ui.T("Diagnostics Count", diagnostics.Count);
    }

    private Control BuildRow(SqlDiagnostic diagnostic, string? location)
    {
        var severity = new TextBlock
        {
            Text = diagnostic.Severity == SqlDiagnosticSeverity.Warning ? Ui.T("Warning") : Ui.T("Error"),
            Foreground = diagnostic.Severity == SqlDiagnosticSeverity.Warning ? Palette.Muted : Palette.Error,
            Width = 56,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var loc = new TextBlock
        {
            Text = location ?? string.Empty,
            Width = 88,
            Foreground = Palette.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var message = new TextBlock
        {
            Text = diagnostic.Message,
            Foreground = Palette.Text,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(4, 2, 4, 2),
            Children = { severity, loc, message },
        };
        row.Tag = diagnostic;
        return row;
    }

    private void JumpSelected()
    {
        if (_list.SelectedItem is not Control { Tag: SqlDiagnostic diagnostic })
        {
            return;
        }

        _onJump(diagnostic);
    }

    private SqlDiagnostic? SelectedDiagnostic() =>
        _list.SelectedItem is Control { Tag: SqlDiagnostic diagnostic } ? diagnostic : null;

    /// <summary>自检回读：当前列表条数。</summary>
    internal int CountForTest => _diagnostics.Count;

    /// <summary>自检回读：当前选中的诊断。</summary>
    internal SqlDiagnostic? SelectedForTest => SelectedDiagnostic();

    /// <summary>自检：选中第一条并触发跳转。</summary>
    internal void JumpFirstForTest()
    {
        if (_diagnostics.Count == 0)
        {
            return;
        }

        _list.SelectedIndex = 0;
        JumpSelected();
    }
}
