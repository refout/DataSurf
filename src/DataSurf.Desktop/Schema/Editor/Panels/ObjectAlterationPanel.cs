using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;

namespace DataSurf.Desktop.Schema.Editor.Panels;

/// <summary>面板打开后默认落到哪一组变更动作。</summary>
internal enum AlterPanelMode
{
    Comment,
    AddCheck,
    AddUnique,
    DropForeignKey,
    DropPrimaryKey,
    ToggleConstraint,
}

/// <summary>
/// 对象变更操作面板：注释写回、约束启停、外键/主键摘除。
/// DDL 先在预览区生成，执行前走 <see cref="DropConfirmWindow"/> 式确认，
/// 执行后由 <see cref="AlterationRunner"/> 回读目录验证；面板本身不拼语句。
/// </summary>
internal sealed class ObjectAlterationPanel : Window
{
    private readonly IDbSession _session;
    private readonly ObjectRef _reference;
    private readonly AlterPanelMode _mode;

    private readonly TextBox _comment = new();
    private readonly ListBox _constraints = new();
    private readonly TextBox _constraintName = new();
    private readonly TextBox _columns = new();
    private readonly TextBox _expression = new();
    private readonly TextBox _preview = new();
    private readonly TextBlock _status = new();
    private readonly Button _execute = new();

    private ObjectAlterationPanel(Window? owner, IDbSession session, ObjectRef reference, AlterPanelMode mode)
    {
        _session = session;
        _reference = reference;
        _mode = mode;

        Title = "对象变更 · " + reference.Name;
        Width = 720;
        Height = 560;
        MinWidth = 560;
        MinHeight = 420;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _preview.IsReadOnly = true;
        _preview.AcceptsReturn = true;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Foreground = Palette.Code;
        _preview.Background = Palette.Background;
        _preview.BorderThickness = new Thickness(1);
        _preview.BorderBrush = Palette.Border;
        _preview.TextWrapping = TextWrapping.NoWrap;

        _status.TextWrapping = TextWrapping.Wrap;
        _status.FontSize = 11;
        _status.Foreground = Palette.Muted;

        _constraintName.PlaceholderText = "约束名，如 ds_probe_uniq";
        _columns.PlaceholderText = "列名，逗号分隔";
        _expression.PlaceholderText = "CHECK 表达式，如 amount >= 0";

        BuildLayout();
        _ = LoadConstraintsAsync();
        RefreshPreview();
    }

    /// <summary>打开面板；owner 为空时按无主窗口弹出。</summary>
    public static ObjectAlterationPanel Show(Window? owner, IDbSession session, ObjectRef reference, AlterPanelMode mode)
    {
        var panel = new ObjectAlterationPanel(owner, session, reference, mode);
        if (owner is null)
        {
            panel.Show();
        }
        else
        {
            panel.Show(owner);
        }

        return panel;
    }

    /// <summary>自检用：当前预览区的 DDL 正文。</summary>
    internal string PreviewDdlForTest => _preview.Text ?? string.Empty;

    /// <summary>自检用：最近一次执行状态明细。</summary>
    internal string StatusForTest => _status.Text ?? string.Empty;

    private void BuildLayout()
    {
        var header = new TextBlock
        {
            Text = SchemaActions.QuoteQualified(_session.Dialect, _reference.Container, _reference.Name),
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            Margin = new Thickness(0, 0, 0, 10),
        };

        var commentRow = Labeled("表注释", _comment);
        var constraintList = new Border
        {
            Background = Palette.SurfaceAlt,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6),
            Child = _constraints,
            MinHeight = 120,
        };

        var form = new StackPanel { Spacing = 6, Children = { constraintList } };
        if (_mode is AlterPanelMode.AddCheck or AlterPanelMode.AddUnique or AlterPanelMode.DropForeignKey
            or AlterPanelMode.DropPrimaryKey or AlterPanelMode.ToggleConstraint)
        {
            form.Children.Add(Labeled("约束名", _constraintName));
            form.Children.Add(Labeled("参与列", _columns));
        }

        if (_mode == AlterPanelMode.AddCheck)
        {
            form.Children.Add(Labeled("CHECK 表达式", _expression));
        }

        var previewBox = new Border
        {
            Background = Palette.Background,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6),
            Child = new ScrollViewer { Content = _preview, MinHeight = 110 },
        };

        var execute = _execute;
        execute.Content = "执行";
        execute.MinWidth = 96;
        execute.Click += async (_, _) => await ExecuteAsync();
        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Children = { execute, close },
        };

        var root = new DockPanel { Margin = new Thickness(16, 14, 16, 16) };
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_status);

        var body = new StackPanel
        {
            Spacing = 10,
            Children = { header, commentRow, form, previewBox },
        };
        root.Children.Add(body);
        Content = root;
    }

    private static StackPanel Labeled(string label, Control input)
    {
        var caption = new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Faint, Margin = new Thickness(0, 2, 0, 2) };
        return new StackPanel { Spacing = 2, Children = { caption, input } };
    }

    private async Task LoadConstraintsAsync()
    {
        try
        {
            var constraints = await AlterationService.ReadConstraintsAsync(
                _session, _reference.Container, _reference.Name, CancellationToken.None);
            _constraints.Items.Clear();
            foreach (var row in constraints)
            {
                _constraints.Items.Add(row.Name + "  ·  " + row.Kind + (row.Definition.Length > 0 ? "  ·  " + row.Definition : string.Empty));
            }

            if (constraints.Count == 0)
            {
                _constraints.Items.Add("（没有可读的约束）");
            }
        }
        catch (ProviderException ex)
        {
            _constraints.Items.Add("读取约束失败：" + ex.Message);
        }

        try
        {
            _comment.Text = await AlterationService.ReadTableCommentAsync(
                _session, _reference.Container, _reference.Name, CancellationToken.None) ?? string.Empty;
        }
        catch (ProviderException)
        {
            // 注释读不到不阻塞约束操作。
        }
    }

    private void RefreshPreview()
    {
        var statements = BuildStatements();
        _preview.Text = statements.Count == 0 ? "-- 在左侧选择变更动作后生成 DDL" : string.Join("\n", statements);
    }

    private IReadOnlyList<string> BuildStatements()
    {
        var name = (_constraintName.Text ?? string.Empty).Trim();
        switch (_mode)
        {
            case AlterPanelMode.Comment:
                return AlterationService.CommentOnTable(_session.Dialect, _reference.Container, _reference.Name, _comment.Text);
            case AlterPanelMode.AddCheck:
                return AlterationService.AddConstraint(
                    _session.Dialect, _reference.Container, _reference.Name,
                    AlterConstraintKind.Check, name, ParseColumns(), _expression.Text);
            case AlterPanelMode.AddUnique:
                return AlterationService.AddConstraint(
                    _session.Dialect, _reference.Container, _reference.Name,
                    AlterConstraintKind.Unique, name, ParseColumns());
            case AlterPanelMode.DropForeignKey:
            case AlterPanelMode.DropPrimaryKey:
                return name.Length == 0
                    ? Array.Empty<string>()
                    : new[] { AlterationService.DropConstraint(_session.Dialect, _reference.Container, _reference.Name, name, null) };
            default:
                return Array.Empty<string>();
        }
    }

    private IReadOnlyList<string> ParseColumns() =>
        (_columns.Text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task ExecuteAsync()
    {
        _execute.IsEnabled = false;
        try
        {
            var confirmed = await DropConfirmWindow.ShowAsync(
                this,
                "确认执行结构变更",
                "即将对 " + _reference.Name + " 执行下列 DDL：",
                _reference.Name,
                _preview.Text ?? string.Empty);
            if (!confirmed)
            {
                _status.Text = "已取消";
                return;
            }

            var name = (_constraintName.Text ?? string.Empty).Trim();
            AlterRunOutcome outcome;
            switch (_mode)
            {
                case AlterPanelMode.Comment:
                    outcome = await AlterationRunner.ApplyCommentAsync(_session, _reference, _comment.Text ?? string.Empty, CancellationToken.None);
                    break;
                case AlterPanelMode.AddCheck:
                    outcome = await AlterationRunner.AddConstraintAsync(
                        _session, _reference, AlterConstraintKind.Check, name,
                        ParseColumns(), _expression.Text, null, null, CancellationToken.None);
                    break;
                case AlterPanelMode.AddUnique:
                    outcome = await AlterationRunner.AddConstraintAsync(
                        _session, _reference, AlterConstraintKind.Unique, name,
                        ParseColumns(), null, null, null, CancellationToken.None);
                    break;
                case AlterPanelMode.DropForeignKey:
                case AlterPanelMode.DropPrimaryKey:
                    outcome = await AlterationRunner.DropConstraintAsync(
                        _session, _reference, name, null, CancellationToken.None);
                    break;
                default:
                    outcome = new AlterRunOutcome(false, "该动作请在自检链路中执行", Array.Empty<ConstraintRow>(), null);
                    break;
            }

            _status.Text = (outcome.Succeeded ? "✔ " : "✘ ") + outcome.Detail;
        }
        catch (ProviderException ex)
        {
            _status.Text = "✘ 执行失败：" + ex.Message;
        }
        finally
        {
            _execute.IsEnabled = true;
            _ = LoadConstraintsAsync();
        }
    }
}
