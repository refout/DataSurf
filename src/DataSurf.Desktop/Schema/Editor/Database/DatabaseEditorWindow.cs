using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using DataSurf.Abstractions;
using AvaloniaGrid = Avalonia.Controls.Grid;

namespace DataSurf.Desktop.Schema.Editor.Database;

internal sealed class DatabaseDraft
{
    public string Name { get; set; } = string.Empty;

    public string OriginalName { get; set; } = string.Empty;

    public string Comment { get; set; } = string.Empty;

    public string OriginalComment { get; set; } = string.Empty;

    public string Owner { get; set; } = string.Empty;

    public string OriginalOwner { get; set; } = string.Empty;

    public string Tablespace { get; set; } = string.Empty;

    public string OriginalTablespace { get; set; } = string.Empty;

    public bool Template { get; set; }

    public bool OriginalTemplate { get; set; }

    public bool AllowConnections { get; set; } = true;

    public bool OriginalAllowConnections { get; set; } = true;

    public List<GrantDraft> Grants { get; } = new();
}

internal sealed class GrantDraft
{
    public string Grantee { get; set; } = string.Empty;

    public string Privileges { get; set; } = "CONNECT";

    public string OriginalPrivileges { get; set; } = string.Empty;
}

/// <summary>
/// DataGrip 的 Create / Modify Database 对话框。界面和对象编辑分开：
/// 这是一个纯属性对话框，没有表结构树，字段顺序与 DataGrip 的数据库页一致。
/// </summary>
internal sealed partial class DatabaseEditorWindow : Window
{
    private static readonly string[] AllowedPrivileges =
    {
        "CONNECT", "CREATE", "TEMPORARY", "TEMP", "ALL", "ALL PRIVILEGES",
    };

    private readonly IDbSession _session;
    private readonly bool _create;
    private readonly string _provider;
    private readonly DatabaseDraft _draft = new();
    private readonly Action<string>? _openInConsole;

    private readonly ComboBox _owner = new();
    private readonly ComboBox _tablespace = new();
    private readonly TextBox _name = new();
    private readonly TextBox _comment = new();
    private readonly CheckBox _template = new();
    private readonly CheckBox _allowConnections = new();
    private readonly StackPanel _grants = new();
    private readonly TextEditor _preview = new();
    private readonly SqlLineColorizer _colorizer = new();
    private readonly TextBlock _error = new();
    private readonly Button _ok = new();
    private AvaloniaGrid _body = null!;
    private GridSplitter _splitter = null!;
    private Border _previewPanel = null!;

    private bool _busy;
    private bool _previewVisible = true;
    private bool _loaded;

    private DatabaseEditorWindow(
        IDbSession session,
        bool create,
        string database,
        Action<string>? openInConsole)
    {
        _session = session;
        _create = create;
        _provider = session.Descriptor.Id;
        _openInConsole = openInConsole;
        _draft.Name = database;
        _draft.OriginalName = database;

        Title = create ? "新建数据库" : "修改数据库";
        Width = 760;
        Height = 610;
        MinWidth = 760;
        MinHeight = 610;
        CanResize = true;
        Background = Palette.Background;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _name.FontSize = 12;
        _name.Height = 28;
        _name.MinHeight = 28;
        _name.Padding = new Thickness(6, 0, 6, 0);
        _name.TextChanged += (_, _) =>
        {
            _draft.Name = _name.Text ?? string.Empty;
            UpdatePreview();
        };

        _comment.FontSize = 12;
        _comment.Height = 52;
        _comment.MinHeight = 52;
        _comment.Padding = new Thickness(6, 4, 6, 4);
        _comment.AcceptsReturn = true;
        _comment.TextWrapping = TextWrapping.Wrap;
        _comment.VerticalContentAlignment = VerticalAlignment.Top;
        _comment.TextChanged += (_, _) =>
        {
            _draft.Comment = _comment.Text ?? string.Empty;
            UpdatePreview();
        };

        _template.Content = "Template";
        _template.FontSize = 12;
        _template.IsCheckedChanged += (_, _) =>
        {
            _draft.Template = _template.IsChecked == true;
            UpdatePreview();
        };
        _allowConnections.Content = "Allow Connections";
        _allowConnections.FontSize = 12;
        _allowConnections.IsChecked = true;
        _allowConnections.IsCheckedChanged += (_, _) =>
        {
            _draft.AllowConnections = _allowConnections.IsChecked != false;
            UpdatePreview();
        };

        _owner.FontSize = 12;
        _owner.Height = 28;
        _owner.MinHeight = 28;
        _owner.IsEditable = true;
        _owner.SelectionChanged += (_, _) => SetOwner(_owner.SelectedItem as string ?? _owner.Text);
        _owner.LostFocus += (_, _) => SetOwner(_owner.Text);

        _tablespace.FontSize = 12;
        _tablespace.Height = 28;
        _tablespace.MinHeight = 28;
        _tablespace.IsEditable = true;
        _tablespace.SelectionChanged += (_, _) => SetTablespace(_tablespace.SelectedItem as string ?? _tablespace.Text);
        _tablespace.LostFocus += (_, _) => SetTablespace(_tablespace.Text);

        _preview.IsReadOnly = true;
        _preview.ShowLineNumbers = false;
        _preview.FontFamily = FontFamily.Parse(Palette.MonoFont);
        _preview.FontSize = 12;
        _preview.Background = Palette.SurfaceAlt;
        _preview.Foreground = Palette.Code;
        _preview.Padding = new Thickness(8, 6, 8, 6);
        _preview.TextArea.TextView.LineTransformers.Add(_colorizer);

        _error.FontSize = 11;
        _error.Foreground = Palette.Error;
        _error.TextWrapping = TextWrapping.Wrap;
        _error.VerticalAlignment = VerticalAlignment.Center;
        _error.Margin = new Thickness(12, 0, 12, 0);
        _error.IsVisible = false;

        var root = new DockPanel { Background = Palette.Background };
        root.Children.Add(BuildFooter());
        root.Children.Add(BuildContent());
        Content = root;
        KeyDown += OnKeyDown;
    }

    /// <summary>打开新建数据库对话框，返回用户是否确认提交。</summary>
    /// <param name="owner">所属窗口。</param>
    /// <param name="session">当前会话。</param>
    /// <param name="openInConsole">确认后把 DDL 送回控制台的回调，可为空。</param>
    /// <returns>确认提交为 <see langword="true"/>，取消为 <see langword="false"/>。</returns>
    public static async Task<bool> ShowCreateAsync(
        Window owner,
        IDbSession session,
        Action<string>? openInConsole = null)
    {
        var window = new DatabaseEditorWindow(session, true, string.Empty, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    /// <summary>打开编辑既有数据库对话框，返回用户是否确认提交。</summary>
    /// <param name="owner">所属窗口。</param>
    /// <param name="session">当前会话。</param>
    /// <param name="database">要编辑的数据库名。</param>
    /// <param name="openInConsole">确认后把 DDL 送回控制台的回调，可为空。</param>
    /// <returns>确认提交为 <see langword="true"/>，取消为 <see langword="false"/>。</returns>
    public static async Task<bool> ShowModifyAsync(
        Window owner,
        IDbSession session,
        string database,
        Action<string>? openInConsole = null)
    {
        var window = new DatabaseEditorWindow(session, false, database, openInConsole);
        await window.InitializeAsync();
        return await window.ShowDialog<bool>(owner);
    }

    internal static async Task<DatabaseEditorWindow> CreateForDebugAsync(
        IDbSession session,
        bool create,
        string database)
    {
        var window = new DatabaseEditorWindow(session, create, database, null);
        await window.InitializeAsync();
        return window;
    }

    internal void SeedSampleForDebug()
    {
        _name.Text = "sales_archive";
        _comment.Text = "销售归档库";
        _template.IsChecked = false;
        _allowConnections.IsChecked = true;
    }
}
