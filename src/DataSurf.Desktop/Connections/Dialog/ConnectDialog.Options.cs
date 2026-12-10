using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using DataSurf.Abstractions;
using DataSurf.Desktop.Localization;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// Options 分页：按 DataSourceOptionsPanel 五组结构复刻（ev_b3f586e3…）。
/// 连接组：只读、模式切换、时区、保活/自动断开超时、单库模式、连接模式、初始化脚本；
/// 内省组：自动同步、内省级别、源加载、会话模板、过时告警、跟踪命名空间、预内省、外部模型数据；
/// 其他组：代码风格。文档未展开的 DbOptionProvider 扩展项与平台面板（连接前步骤、会话模板面板）本轮不置占位。
/// </summary>
internal sealed partial class ConnectDialog
{
    private readonly TextBox _startupScript = Multiline(string.Empty, Ui.T("Options Startup Script Placeholder"));
    private readonly ComboBox _introspection = new()
    {
        ItemsSource = new[] { "默认", "当前 Schema", "全部" },
        SelectedIndex = 0,
    };
    private readonly ComboBox _idleDisconnect = new()
    {
        ItemsSource = new[] { "从不", "300 秒", "600 秒", "1800 秒", "3600 秒" },
        SelectedIndex = 0,
    };

    // 连接组（DataSourceOptionsPanel.kt:199-206）
    private readonly ComboBox _schemaControl = new()
    {
        ItemsSource = new[]
        {
            Ui.T("Options Schema Control Auto"),
            Ui.T("Options Schema Control Manual"),
            Ui.T("Options Schema Control Disabled"),
        },
        SelectedIndex = 0,
    };
    private readonly CheckBox _keepAliveEnable = new() { Content = Ui.T("Options Keep Alive Label"), FontSize = 12 };
    private readonly TextBox _keepAliveTimeout = new() { Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly CheckBox _autoCloseEnable = new() { Content = Ui.T("Options Auto Disconnect Label"), FontSize = 12 };
    private readonly TextBox _autoCloseTimeout = new() { Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly CheckBox _singleDatabaseMode = new() { Content = Ui.T("Options Single Database Mode"), FontSize = 12 };
    private readonly ComboBox _connectionMode = new()
    {
        ItemsSource = new[]
        {
            Ui.T("Options Connection Mode Single"),
            Ui.T("Options Connection Mode Multiple"),
            Ui.T("Options Connection Mode Separate"),
        },
        SelectedIndex = 0,
    };

    // 内省组（DataSourceOptionsPanel.kt:209-215）
    private readonly CheckBox _autoSync = new() { Content = Ui.T("Options Auto Sync"), FontSize = 12 };
    private readonly ComboBox _introspectionLevel = new()
    {
        ItemsSource = new[]
        {
            Ui.T("Options Level Auto"),
            Ui.T("Options Level 1"),
            Ui.T("Options Level 2"),
            Ui.T("Options Level 3"),
        },
        SelectedIndex = 0,
    };
    private readonly ComboBox _sourceLoading = new()
    {
        ItemsSource = new[]
        {
            Ui.T("Options Source All"),
            Ui.T("Options Source All Excl System"),
            Ui.T("Options Source None"),
        },
        SelectedIndex = 2, // 兜底 SourceLoading.NO_SOURCES
    };
    private readonly ComboBox _sessionTemplate = new()
    {
        ItemsSource = new[] { Ui.T("Options Session Template None") },
        SelectedIndex = 0,
    };
    private readonly CheckBox _warnOutdated = new() { Content = Ui.T("Options Warn Outdated"), FontSize = 12 };
    private readonly CheckBox _trackNamespaces = new() { Content = Ui.T("Options Track Namespaces"), FontSize = 12 };
    private readonly CheckBox _useMiniCat = new() { Content = Ui.T("Options Pre Introspected"), FontSize = 12 };
    private readonly TextBox _externalModelData = new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    // 其他组（DataSourceOptionsPanel.kt:217-223）
    private readonly ComboBox _codeStyle = new()
    {
        ItemsSource = Array.Empty<string>(),
        SelectedIndex = -1,
    };

    /// <summary>当前驱动不提供架构内省选项时展示的只读提示。</summary>
    private readonly TextBlock _introspectionUnsupportedHint = Note(Ui.T("Options Introspection Unsupported Hint"));

    private ScrollViewer BuildOptionsPage() => Page(
        Section(Ui.T("Options Group Connection")),
        _readOnly,
        Row(Ui.T("Options Switch Schema Label"), _schemaControl),
        Row(Ui.T("Time Zone"), _timeZone),
        TimedToggle(_keepAliveEnable, _keepAliveTimeout),
        TimedToggle(_autoCloseEnable, _autoCloseTimeout),
        _singleDatabaseMode,
        Row(Ui.T("Options Connection Mode Label"), _connectionMode),
        Pair(Ui.T("Connect Timeout"), _connectTimeout, Ui.T("Command Timeout"), _commandTimeout, 150),
        WideLabelRow(Ui.T("Options Startup Script Label"), _startupScript),
        Section(Ui.T("Options Group Introspection")),
        _autoSync,
        Row(Ui.T("Options Introspection Level Label"), _introspectionLevel),
        Row(Ui.T("Options Source Loading Label"), _sourceLoading),
        Row(Ui.T("Options Session Template Label"), _sessionTemplate),
        _warnOutdated,
        _trackNamespaces,
        _useMiniCat,
        PathRow(Ui.T("Options External Data Label"), _externalModelData),
        Row(Ui.T("Default Schema"), _defaultSchema),
        Pair(Ui.T("Introspection Scope"), _introspection, Ui.T("Idle Disconnect"), _idleDisconnect, 150),
        _introspectionUnsupportedHint,
        Section(Ui.T("Options Group Other")),
        Row(Ui.T("Options Code Style Label"), _codeStyle),
        _optionsReadOnly,
        _autocommit,
        _allowAgent);

    /// <summary>保活/自动断开：勾选框 + 时长输入框 + 秒后缀；时长框 18 列宽口径（columns(18)）。</summary>
    private static Control TimedToggle(CheckBox enable, TextBox timeout)
    {
        var suffix = new TextBlock
        {
            Text = Ui.T("Options Seconds Suffix"),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Palette.Muted,
            Margin = new Thickness(4, 0, 0, 0),
        };
        // 未勾选时时长框跟随禁用，避免在未启用保活/自动断开时还能编辑超时值。
        timeout.IsEnabled = enable.IsChecked == true;
        enable.IsCheckedChanged += (_, _) => timeout.IsEnabled = enable.IsChecked == true;
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { enable, timeout, suffix },
        };
    }

    private static string IntrospectionValue(int index) => index switch
    {
        1 => "schema",
        2 => "all",
        _ => "default",
    };

    private static int IntrospectionIndex(string? scope) => scope?.ToLowerInvariant() switch
    {
        "schema" => 1,
        "all" => 2,
        _ => 0,
    };

    private static int? IdleDisconnectValue(int index) => index switch
    {
        1 => 300,
        2 => 600,
        3 => 1800,
        4 => 3600,
        _ => null,
    };

    private static int IdleDisconnectIndex(int? seconds) => seconds switch
    {
        300 => 1,
        600 => 2,
        1800 => 3,
        3600 => 4,
        _ => 0,
    };

    private static string SchemaControlValue(int index) => index switch
    {
        1 => "manual",
        2 => "disabled",
        _ => "auto",
    };

    private static int SchemaControlIndex(string? value) => value?.ToLowerInvariant() switch
    {
        "manual" => 1,
        "disabled" => 2,
        _ => 0,
    };

    private static string ConnectionModeValue(int index) => index switch
    {
        1 => "multiple",
        2 => "separate",
        _ => "single",
    };

    private static int ConnectionModeIndex(string? value) => value?.ToLowerInvariant() switch
    {
        "multiple" => 1,
        "separate" => 2,
        _ => 0,
    };

    private static string IntrospectionLevelValue(int index) => index switch
    {
        1 => "1",
        2 => "2",
        3 => "3",
        _ => "auto",
    };

    private static int IntrospectionLevelIndex(string? value) => value switch
    {
        "1" => 1,
        "2" => 2,
        "3" => 3,
        _ => 0,
    };

    private static string SourceLoadingValue(int index) => index switch
    {
        0 => "all",
        1 => "allExclSystem",
        _ => "none",
    };

    private static int SourceLoadingIndex(string? value) => value?.ToLowerInvariant() switch
    {
        "all" => 0,
        "allexclsystem" => 1,
        _ => 2,
    };

    private static int? TimeoutSeconds(TextBox box) =>
        int.TryParse(box.Text, out var seconds) && seconds > 0 ? seconds : null;

    /// <summary>
    /// 当前驱动是否提供架构/元数据内省选项：声明 Metadata 或 SchemaBrowse 的关系库支持；
    /// 键值型驱动不模拟架构内省，相关选项置灰并给出只读提示。
    /// </summary>
    private bool SupportsIntrospection =>
        CurrentProvider?.Has(Capabilities.Metadata) == true
        || CurrentProvider?.Has(Capabilities.SchemaBrowse) == true;

    /// <summary>依赖架构内省的选项控件；非内省驱动统一置灰，通用连接项不在此列。</summary>
    private IReadOnlyList<Control> IntrospectionControls => new Control[]
    {
        _schemaControl,
        _singleDatabaseMode,
        _autoSync,
        _introspectionLevel,
        _sourceLoading,
        _sessionTemplate,
        _warnOutdated,
        _trackNamespaces,
        _useMiniCat,
        _externalModelData,
        _introspection,
        _defaultSchema,
    };

    /// <summary>按当前驱动能力刷新内省组选项的禁用态与只读提示。</summary>
    private void ApplyOptionsAvailability()
    {
        var supported = SupportsIntrospection;
        foreach (var control in IntrospectionControls)
        {
            control.IsEnabled = supported;
        }

        _introspectionUnsupportedHint.IsVisible = !supported;
    }
}
