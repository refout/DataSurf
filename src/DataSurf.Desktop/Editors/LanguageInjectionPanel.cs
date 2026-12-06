using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DataSurf.Abstractions;
using DataSurf.Core.Schema;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Editors;

/// <summary>
/// 语言注入面板：为列/单元格指定内容语言（SQL / JSON / XML / 纯文本），
/// 标记持久化到 <see cref="UiSettings.ColumnLanguageTags"/> 并影响网格与编辑器高亮；
/// 另提供子查询包装与表达式翻转两个文本变换。复用现有 <c>SetColumnLanguage</c> 标记通道。
/// </summary>
internal sealed class LanguageInjectionPanel : Window
{
    private readonly IDbSession _session;
    private readonly ObjectRef _reference;
    private readonly UiSettings _settings;
    private readonly Action<string, string>? _applyMarker;

    private readonly ComboBox _columns = new();
    private readonly ComboBox _languages = new();
    private readonly TextBox _expression = new();
    private readonly TextBox _transformed = new();
    private readonly TextBlock _status = new();

    private LanguageInjectionPanel(
        Window? owner,
        IDbSession session,
        ObjectRef reference,
        UiSettings settings,
        Action<string, string>? applyMarker)
    {
        _session = session;
        _reference = reference;
        _settings = settings;
        _applyMarker = applyMarker;

        Title = "语言注入 · " + reference.Name;
        Width = 560;
        Height = 520;
        MinWidth = 440;
        MinHeight = 400;
        Background = Palette.Surface;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        foreach (var language in ExpressionTransforms.InjectionLanguages)
        {
            _languages.Items.Add(language);
        }

        _transformed.IsReadOnly = true;
        _transformed.AcceptsReturn = true;
        _transformed.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _transformed.FontSize = 12;
        _transformed.Foreground = Palette.Code;
        _transformed.Background = Palette.Background;
        _transformed.BorderThickness = new Thickness(1);
        _transformed.BorderBrush = Palette.Border;

        BuildLayout();
        _ = LoadColumnsAsync();
    }

    /// <summary>打开注入面板。</summary>
    public static LanguageInjectionPanel Show(
        Window? owner,
        IDbSession session,
        ObjectRef reference,
        UiSettings settings,
        Action<string, string>? applyMarker = null)
    {
        var panel = new LanguageInjectionPanel(owner, session, reference, settings, applyMarker);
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

    /// <summary>自检用：某列当前持久化的语言标记；未标记返回空串。</summary>
    internal string InjectedLanguageForTest(string column) =>
        _settings.ColumnLanguageTags.TryGetValue(ObjectTagKeys.LanguageColumn(_reference.Name, column), out var language)
            ? language
            : string.Empty;

    private void BuildLayout()
    {
        var header = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(_reference.Container)
                ? _reference.Name
                : _reference.Container + "." + _reference.Name,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextStrong,
            Margin = new Thickness(0, 0, 0, 10),
        };

        var columnRow = Labeled("列", _columns);
        var languageRow = Labeled("内容语言", _languages);

        var inject = new Button { Content = "注入语言", MinWidth = 110 };
        inject.Click += (_, _) => Inject();
        var uninject = new Button { Content = "取消注入", MinWidth = 110 };
        uninject.Click += (_, _) => Uninject();

        var markerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 12),
            Children = { inject, uninject },
        };

        var subquery = new Button { Content = "转成子查询", MinWidth = 110 };
        subquery.Click += (_, _) => _transformed.Text = ExpressionTransforms.ToSubquery(_expression.Text);
        var flip = new Button { Content = "翻转表达式", MinWidth = 110 };
        flip.Click += (_, _) => _transformed.Text = ExpressionTransforms.Flip(_expression.Text);
        var transformActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 6),
            Children = { subquery, flip },
        };

        var close = new Button { Content = "关闭", IsCancel = true, MinWidth = 80 };
        close.Click += (_, _) => Close();

        var root = new DockPanel { Margin = new Thickness(16, 14, 16, 16) };
        DockPanel.SetDock(close, Dock.Bottom);
        root.Children.Add(close);

        var body = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                header,
                columnRow,
                languageRow,
                markerActions,
                Labeled("表达式", _expression),
                transformActions,
                Labeled("变换结果", _transformed),
                _status,
            },
        };
        root.Children.Add(body);
        Content = root;
    }

    private static StackPanel Labeled(string label, Control input)
    {
        var caption = new TextBlock { Text = label, FontSize = 11, Foreground = Palette.Faint, Margin = new Thickness(0, 2, 0, 2) };
        return new StackPanel { Spacing = 2, Children = { caption, input } };
    }

    private async Task LoadColumnsAsync()
    {
        try
        {
            var columns = await _session.GetColumnsAsync(_reference.Container, _reference.Name, CancellationToken.None);
            _columns.Items.Clear();
            foreach (var column in columns)
            {
                _columns.Items.Add(column.Name);
            }

            if (_columns.Items.Count > 0)
            {
                _columns.SelectedIndex = 0;
            }
        }
        catch (ProviderException ex)
        {
            _status.Text = "读取列失败：" + ex.Message;
        }
    }

    private string? SelectedColumn => _columns.SelectedItem as string;

    private void Inject()
    {
        var column = SelectedColumn;
        var language = _languages.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(column) || string.IsNullOrWhiteSpace(language))
        {
            _status.Text = "请先选择列与内容语言";
            return;
        }

        _settings.ColumnLanguageTags[ObjectTagKeys.LanguageColumn(_reference.Name, column)] = language;
        _settings.Save();
        _applyMarker?.Invoke(column, language);
        _status.Text = "已标记 " + column + " → " + language;
    }

    private void Uninject()
    {
        var column = SelectedColumn;
        if (string.IsNullOrWhiteSpace(column))
        {
            _status.Text = "请先选择列";
            return;
        }

        _settings.ColumnLanguageTags.Remove(ObjectTagKeys.LanguageColumn(_reference.Name, column));
        _settings.Save();
        _applyMarker?.Invoke(column, string.Empty);
        _status.Text = "已取消 " + column + " 的语言标记";
    }
}
