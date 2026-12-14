using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Core.Audit;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Workspace.Changeset;

/// <summary>
/// 变更集面板：把结构 / 数据编辑产生的待提交变更聚合成列表，支持查看预览、提交落库、
/// 撤销待提交改动。已提交部分只读展示审计留痕；已落库的变更不在面板内自动回滚，
/// 无法回滚时如实说明原因。
/// </summary>
internal sealed partial class ChangesetPanel : Window
{
    private readonly ChangesetModel _model = new();
    private readonly Func<IReadOnlyList<ChangeRecord>> _pendingSource;
    private readonly Func<Task<(bool Ok, string Message)>> _submitAsync;
    private readonly Func<ChangeRecord, (bool Ok, string Message)> _revertPending;
    private readonly Action<string> _report;

    private readonly ListBox _pendingList = new();
    private readonly ListBox _submittedList = new();
    private readonly TextBlock _summary = new();
    private readonly TextBlock _status = new();
    private readonly Button _submitButton;
    private readonly Button _revertButton;
    private readonly Button _previewButton;

    public ChangesetPanel(
        Func<IReadOnlyList<ChangeRecord>> pendingSource,
        Func<Task<(bool Ok, string Message)>> submitAsync,
        Func<ChangeRecord, (bool Ok, string Message)> revertPending,
        Action<string> report)
    {
        _pendingSource = pendingSource;
        _submitAsync = submitAsync;
        _revertPending = revertPending;
        _report = report;

        Title = Ui.T("Changeset");
        Width = 680;
        Height = 560;
        MinWidth = 520;
        MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Palette.Background;

        _summary.FontSize = 12;
        _summary.Foreground = Palette.TextStrong;
        _summary.Margin = new Thickness(12, 10, 12, 4);

        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;
        _status.Margin = new Thickness(12, 4, 12, 6);
        _status.TextTrimming = TextTrimming.CharacterEllipsis;

        _pendingList.Background = Brushes.Transparent;
        _submittedList.Background = Brushes.Transparent;
        _pendingList.SelectionChanged += (_, _) => SyncButtons();
        _submittedList.SelectionChanged += (_, _) => SyncButtons();

        _previewButton = MakeButton(Ui.T("Preview Selected"), () => PreviewSelected(), DgIcons.PreviewChanges());
        _submitButton = MakeButton(Ui.T("Submit All Pending"), () => _ = SubmitAllAsync());
        _revertButton = MakeButton(Ui.T("Revert Selected"), () => RevertSelected());

        var pendingLabel = SectionLabel(Ui.T("Pending In Memory"));
        var submittedLabel = SectionLabel(Ui.T("Submitted Read-Only"));

        var pendingHost = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(pendingLabel, Dock.Top);
        pendingHost.Children.Add(pendingLabel);
        pendingHost.Children.Add(_pendingList);

        var submittedHost = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(submittedLabel, Dock.Top);
        submittedHost.Children.Add(submittedLabel);
        submittedHost.Children.Add(_submittedList);

        var split = new Avalonia.Controls.Grid
        {
            RowDefinitions = new RowDefinitions("*,*"),
            Children = { pendingHost, submittedHost },
        };
        Avalonia.Controls.Grid.SetRow(pendingHost, 0);
        Avalonia.Controls.Grid.SetRow(submittedHost, 1);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(12, 8, 12, 0),
            Children = { _previewButton, _revertButton, _submitButton },
        };

        var body = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true };
        DockPanel.SetDock(_summary, Dock.Top);
        body.Children.Add(_summary);
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        DockPanel.SetDock(_status, Dock.Bottom);
        body.Children.Add(_status);
        body.Children.Add(split);
        Content = body;

        Loaded += (_, _) => Refresh();
    }



    internal void Refresh()
    {
        _model.LoadPending(_pendingSource());
        _model.LoadSubmitted(AuditStore.Default);
        _pendingList.ItemsSource = _model.Pending.Select(Row).ToArray();
        _submittedList.ItemsSource = _model.Submitted.Select(Row).ToArray();
        _summary.Text = Ui.T("Changeset Summary", _model.Pending.Count, _model.Submitted.Count);
        SyncButtons();
    }



    private static TextBlock SectionLabel(string text) => new()
    {
        Text = text,
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        Foreground = Palette.Muted,
        Margin = new Thickness(12, 6, 12, 2),
    };

    private static Button MakeButton(string content, Action onClick, Control? icon = null) => new Button
    {
        Content = icon is null
            ? content
            : new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    icon,
                    new TextBlock
                    {
                        Text = content,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    },
                },
            },
        FontSize = 12,
        Padding = new Thickness(10, 5),
        Margin = new Thickness(0, 0, 0, 0),
    }.WithClick(onClick);

    private void PreviewSelected()
    {
        var record = SelectedRecord();
        if (record is null)
        {
            return;
        }

        new InfoWindow(Ui.T("Changeset Preview"), record.Display, string.IsNullOrWhiteSpace(record.SqlPreview)
            ? Ui.T("No Previewable Statement")
            : record.SqlPreview).ShowDialog(this);
    }

    private async Task<(bool Ok, string Message)> SubmitAllAsync()
    {
        if (_model.Pending.Count == 0)
        {
            _status.Text = Ui.T("No Pending Changes");
            return (false, Ui.T("No Pending Changes"));
        }

        var (ok, message) = await _submitAsync();
        _status.Text = message;
        _report(message);
        if (ok)
        {
            _model.ClearPending();
        }

        Refresh();
        return (ok, message);
    }

    private (bool Ok, string Message) RevertSelected()
    {
        var record = SelectedRecord();
        if (record is null)
        {
            return (false, Ui.T("Select A Change First"));
        }

        if (record.Stage == ChangeStage.Submitted)
        {
            var explanation = Ui.T("Submitted Cannot Roll Back");
            _status.Text = explanation;
            return (false, explanation);
        }

        var (ok, message) = _revertPending(record);
        _status.Text = message;
        _report(message);
        if (ok)
        {
            _model.RemovePending(record.Id);
        }

        Refresh();
        return (ok, message);
    }

    private ChangeRecord? SelectedRecord()
    {
        if (_pendingList.SelectedItem is DockPanel { Tag: ChangeRecord pending })
        {
            return pending;
        }

        if (_submittedList.SelectedItem is DockPanel { Tag: ChangeRecord submitted })
        {
            return submitted;
        }

        return null;
    }

    private void SyncButtons()
    {
        var hasSelection = SelectedRecord() is not null;
        _previewButton.IsEnabled = hasSelection;
        _revertButton.IsEnabled = hasSelection;
        _submitButton.IsEnabled = _model.Pending.Count > 0;
    }

    private static Control Row(ChangeRecord record)
    {
        var dot = new Avalonia.Controls.Shapes.Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = record.Stage == ChangeStage.Pending ? Palette.Warning : Palette.Success,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var title = new TextBlock
        {
            Text = record.Display,
            FontSize = 12,
            Foreground = Palette.Text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var meta = new TextBlock
        {
            Text = record.Stage == ChangeStage.Pending
                ? Ui.T("Pending Status")
                : record.At.ToString("MM-dd HH:mm:ss") + " · " + record.Status + Ui.T("Affected Suffix", record.Affected),
            FontSize = 11,
            Foreground = Palette.Faint,
            Margin = new Thickness(6, 2, 0, 0),
        };

        var content = new StackPanel { Children = { title, meta }, Margin = new Thickness(6, 2, 0, 2) };
        var panel = new DockPanel { Tag = record, LastChildFill = true };
        DockPanel.SetDock(dot, Dock.Left);
        panel.Children.Add(dot);
        panel.Children.Add(content);
        ToolTip.SetTip(panel, record.SqlPreview);
        return panel;
    }
}

/// <summary>按钮点击的链式小扩展，避免每个按钮重复订阅事件。</summary>
internal static class ButtonExtensions
{
    public static Button WithClick(this Button button, Action onClick)
    {
        button.Click += (_, _) => onClick();
        return button;
    }
}
