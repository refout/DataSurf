using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using DataSurf.Abstractions;
using DataSurf.Core.Connections.Metadata;

namespace DataSurf.Desktop.Connections.Dialog;

internal sealed partial class ConnectDialog : Window
{
    /// <summary>自检用：切到指定分类页。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowPageForTest(int index) => _nav.Select(Math.Clamp(index, 0, _pages.Length - 1));

    /// <summary>自检用：跑一次测试连接，回传结果供日志断言，并把结果刷到结果区。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<TestConnectionResult> RunTestConnectionForTestAsync()
    {
        var result = await TestConnectionAsync();
        RenderTestResult(result);
        return result;
    }

    /// <summary>自检用：把探针连接信息填进服务器组字段。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void PrefillProbeForTest(string host, string port, string database, string user, string password)
    {
        _host.Text = host;
        _port.Text = port;
        _database.Text = database;
        _user.Text = user;
        _password.Text = password;
    }

    /// <summary>自检用：给探针草稿一个不与本机已保存连接重名的名字。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RenameForTest(string name) => _name.Text = name;

    /// <summary>自检用：分页数量。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int PageCountForTest => _pages.Length;

    /// <summary>自检用：取指定分页宿主。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Control PageHostForTest(int index) => _pages[Math.Clamp(index, 0, _pages.Length - 1)];

    /// <summary>自检用：顶部页签条。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal PageTabStrip NavForTest => _nav;

    /// <summary>自检用：底部按钮条所在的分隔边框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Border FooterBorderForTest => _footerBorder;

    /// <summary>自检用：测试连接链接所在面板。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Border TestPanelForTest => _testPanel;

    /// <summary>自检用：确定/取消/应用按钮条。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Button> FooterButtonsForTest => new[] { _okButton, _cancelButton, _applyButton };

    /// <summary>自检用：General 底部驱动只读行文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? DriverRowTextForTest => _driverRow.Text;

    /// <summary>自检用：JDBC URL 右端展开按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button? UrlExpandButtonForTest => _urlExpandButton;

    /// <summary>自检用：按当前草稿构造连接配置（不校验落盘）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ConnectionProfile? ProfileForTest() => BuildProfile();

    /// <summary>自检用：按既有 profile 回填本页全部字段（对标编辑已保存连接的回填路径）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void PrefillProfileForTest(ConnectionProfile profile) => Prefill(profile);

    /// <summary>自检用：Advanced 属性表当前键值。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyDictionary<string, string> PropertiesForTest() => ReadProperties();

    /// <summary>自检用：往属性表加一行。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void AddPropertyRowForTest(string key, string value) => AddPropertyRow(key, value);

    /// <summary>自检用：底部确定按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button OkButtonForTest => _okButton;

    /// <summary>自检用：底部取消按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button CancelButtonForTest => _cancelButton;

    /// <summary>自检用：底部应用按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Button ApplyButtonForTest => _applyButton;

    /// <summary>自检用：顶部名称输入框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox NameBoxForTest => _name;

    /// <summary>自检用：主机输入框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox HostFieldForTest => _host;

    /// <summary>自检用：端口输入框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox PortFieldForTest => _port;

    /// <summary>自检用：库名下拉（可手填）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ComboBox DatabaseFieldForTest => _database;

    /// <summary>自检用：用户名输入框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox UserFieldForTest => _user;

    /// <summary>自检用：密码输入框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox PasswordFieldForTest => _password;

    /// <summary>自检用：认证方式下拉选中下标。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal int AuthMethodIndexForTest => _authMethod.SelectedIndex;

    /// <summary>自检用：认证方式下拉框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ComboBox AuthMethodBoxForTest => _authMethod;

    /// <summary>自检用：JDBC URL 多行域。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox JdbcUrlFieldForTest => _jdbcUrl;

    /// <summary>自检用：Options 页只读连接勾选框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal CheckBox ReadOnlyForTest => _readOnly;

    /// <summary>自检用：库名下拉当前候选。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> DatabaseItemsForTest =>
        _database.ItemsSource?.Cast<string>().ToArray() ?? Array.Empty<string>();

    /// <summary>自检用：展开库名下拉，截图核对候选。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenDatabaseDropDownForTest() => _database.IsDropDownOpen = true;

    /// <summary>自检用：驱动程序下拉框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ComboBox ProviderBoxForTest => _providerBox;

    /// <summary>自检用：连接类型分段按钮组内的全部按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Button> SegmentedButtonsForTest =>
        _connectionTypeSwitch?.GetVisualDescendants().OfType<Button>().ToArray() ?? Array.Empty<Button>();

    /// <summary>自检用：切到「仅 URL」连接类型，让 URL 行进入可视树。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowUrlOnlyForTest()
    {
        _connectionTypeIndex = 1;
        UpdateConnectionTypeVisibility();
    }

    /// <summary>自检用：URL 行当前是否可见。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool UrlRowVisibleForTest => _jdbcRow?.IsVisible == true;

    /// <summary>自检用：高级页当前属性行（键、值、是否已设置、是否用户定义）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<(string Key, string Value, bool IsSet, bool IsUserDefined)> AdvancedRowsForTest() =>
        _properties.Select(property =>
        {
            var key = property.KeyBox?.Text ?? property.Key;
            var value = property.ValueBox.Text ?? property.Value;
            var isSet = property.IsUserDefined || !string.IsNullOrWhiteSpace(value);
            return (key, value, isSet, property.IsUserDefined);
        }).ToArray();

    /// <summary>自检用：按当前排序选中高级页指定行。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectAdvancedRowForTest(int index)
    {
        var sorted = _properties.ToList();
        sorted.Sort(CompareProperties);
        if (index >= 0 && index < sorted.Count)
        {
            SelectProperty(sorted[index]);
        }
    }

    /// <summary>自检用：按关键字选中高级页指定行（不依赖排序后的下标）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectAdvancedRowForTest(string key)
    {
        var property = _properties.FirstOrDefault(item =>
            CurrentKey(item).Trim().Equals(key, StringComparison.OrdinalIgnoreCase));
        if (property is not null)
        {
            SelectProperty(property);
        }
    }

    /// <summary>自检用：就地改写高级页指定行的值。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetAdvancedValueForTest(int index, string value)
    {
        var sorted = _properties.ToList();
        sorted.Sort(CompareProperties);
        if (index >= 0 && index < sorted.Count)
        {
            sorted[index].ValueBox.Text = value;
        }
    }

    /// <summary>自检用：删除高级页当前选中行。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RemoveSelectedAdvancedRowForTest() => RemoveSelectedProperty();

    /// <summary>自检用：高级页底部属性描述区当前文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? AdvancedDescriptionForTest => _propertyDescription?.Text;

    /// <summary>自检用：选中第一条能取到驱动说明的属性行，便于截图渲染描述区。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectFirstDocumentedPropertyForTest()
    {
        foreach (var property in _properties)
        {
            var key = CurrentKey(property).Trim();
            if (ConnectionMetadataCatalog.Default.TryGetDescription(ProviderId, key, out _))
            {
                SelectProperty(property);
                UpdateLayout();
                return;
            }
        }
    }

    /// <summary>自检用：读取 VM options 文本。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? VmOptionsForTest => _vmOptions.Text;

    /// <summary>自检用：按 id 选 provider。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectProviderForTest(string providerId)
    {
        for (var i = 0; i < _providers.Count; i++)
        {
            if (_providers[i].Id.Equals(providerId, StringComparison.OrdinalIgnoreCase))
            {
                _providerBox.SelectedIndex = i;
                return;
            }
        }
    }

    /// <summary>自检用：收起 SSH/SSL 分组，避免测试连接被隧道校验拦截。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void CollapseTransportForTest()
    {
        _useSsh.IsChecked = false;
        _useSsl.IsChecked = false;
    }

    /// <summary>自检用：把指定分页滚动到底部，便于截取全页下半。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ScrollPageToEndForTest(int page)
    {
        if (_pages[Math.Clamp(page, 0, _pages.Length - 1)] is ScrollViewer viewer)
        {
            viewer.ScrollToEnd();
        }
    }

    /// <summary>自检用：常规分页宿主（布局对齐断言读 Bounds 用）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Control GeneralPageForTest => _pages[0];

    /// <summary>自检用：左栏草稿列表的直接子项（分组标题与条目行）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Control> DraftRowsForTest() => _draftListHost.Children.ToArray();

    /// <summary>自检用：保活勾选框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal CheckBox KeepAliveEnableBox => _keepAliveEnable;

    /// <summary>自检用：保活超时时长框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox KeepAliveTimeoutField => _keepAliveTimeout;

    /// <summary>自检用：自动断开勾选框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal CheckBox AutoCloseEnableBox => _autoCloseEnable;

    /// <summary>自检用：自动断开超时时长框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox AutoCloseTimeoutField => _autoCloseTimeout;

    /// <summary>自检用：左栏工具条图标按钮（新增/复制/删除/设置/外链）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Button> RailToolButtonsForTest =>
        new[] { _addDraftButton, _duplicateDraftButton, _deleteDraftButton }
            .Where(button => button is not null)
            .ToArray()!;

    /// <summary>自检用：侧栏图标轨五类入口按钮。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Button> RailEntryButtonsForTest =>
        this.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("dlg-icon"))
            .ToArray();

    /// <summary>自检用：对话框内全部链接按钮（注释/模板/复制 From）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Button> LinkButtonsForTest =>
        this.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("dlg-link"))
            .ToArray();

    /// <summary>自检用：选项分页宿主。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Control OptionsPageForTest => _pages[1];

    /// <summary>自检用：当前选中草稿。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal DataSourceDraft? SelectedDraftForTest => _selectedDraft;

    /// <summary>自检用：新增一条空白草稿，便于构造多条列表行做悬停/选中回归。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void AddDraftForTest() => AddDraft();

    /// <summary>自检用：初始化脚本所在行的网格（标签列 + 编辑区列）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal Avalonia.Controls.Grid? StartupScriptRowForTest =>
        _startupScript.GetVisualAncestors()
            .OfType<Avalonia.Controls.Grid>()
            .FirstOrDefault(candidate => candidate.Children.Contains(_startupScript));

    /// <summary>自检用：初始化脚本标签列的设定宽度（标签 preferred 宽度 + 右内边距）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double StartupScriptLabelColumnWidthForTest =>
        StartupScriptRowForTest?.ColumnDefinitions[0].Width.Value ?? 0;

    /// <summary>自检用：布局完成后把初始化脚本编辑区滚动进视口，复核多行编辑区未被下边缘裁切。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ScrollStartupScriptIntoViewForTest()
    {
        if (_pages[1] is not ScrollViewer scroll || _startupScript is not { } field)
        {
            return;
        }

        if (scroll.Content is not Visual content)
        {
            return;
        }

        var transform = field.TransformToVisual(content);
        if (transform is not { HasInverse: true } matrix)
        {
            return;
        }

        var top = matrix.Transform(new Point(0, 0)).Y;
        scroll.Offset = new Vector(0, Math.Max(0, top - 24));
    }

    // ---------------- Advanced 段（仅尾部追加，既有钩子未重排） ----------------

    /// <summary>自检用：底部错误提示当前文案；无错误时为空。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? ErrorTextForTest => _error.Text;

    /// <summary>自检用：展开测试连接详情 Flyout（失败时错误文案在弹窗内）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenDetailFlyoutForTest() => OpenDetailFlyout();

    /// <summary>自检用：把错误文案写到内联错误提示区（离屏 RTB 捕不到 Flyout 弹窗，取证用）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowInlineErrorForTest(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    /// <summary>自检用：当前属性表重复（不区分大小写）的非空键清单。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> DuplicatePropertyKeysForTest() => DuplicatePropertyKeys();

    // ===== P4-2 General 补项自检钩子（本段仅尾部追加，不重排 Options/SSH-SSL/Schemas/Advanced 既有钩子）=====

    /// <summary>自检用：注释输入框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal TextBox CommentFieldForTest => _comment;

    /// <summary>自检用：注释行当前是否展开。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool CommentRowVisibleForTest => _commentRow.IsVisible;

    /// <summary>自检用：当前草稿颜色标记；「无」对应 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? ColorTagForTest => _selectedDraft?.ColorTag;

    /// <summary>自检用：顶部颜色下拉框。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal ComboBox ColorBoxForTest => _colorBox;

    /// <summary>自检用：底部错误提示文本；无可见提示时返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? ErrorMessageForTest => _error.IsVisible ? _error.Text : null;

    /// <summary>自检用：展开注释行（等价点击「添加注释」链接）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ShowCommentRowForTest() => ShowCommentRow();

    /// <summary>自检用：等价点击取消按钮，以 null 结果关闭，丢弃未 Apply 的改动。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void RequestCancelForTest() => Close(null);

    // ===== P4-2 Options 补项自检钩子（本段仅尾部追加，不重排 General/SSH-SSL/Schemas/Advanced 既有钩子）=====

    /// <summary>自检用：内省组受控控件清单（按驱动能力置灰）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<Control> IntrospectionControlsForTest => IntrospectionControls;

    /// <summary>自检用：内省组受控控件是否全部处于可用态。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IntrospectionControlsEnabledForTest => IntrospectionControls.All(control => control.IsEnabled);

    /// <summary>自检用：当前驱动不支持内省选项的只读提示是否可见。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IntrospectionUnsupportedHintVisibleForTest => _introspectionUnsupportedHint.IsVisible;

    // ===== #62 拖拽排序与驱动信息自检钩子（本段仅尾部追加，不重排既有钩子）=====

    /// <summary>自检用：左栏草稿当前顺序的连接名清单（与内存中 <c>_drafts</c> 顺序一致）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<string> DraftOrderForTest() =>
        _drafts.Select(draft => draft.Profile.Name).ToArray();

    /// <summary>自检用：当前选中草稿的连接名；无选中返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? SelectedDraftNameForTest => _selectedDraft?.Profile.Name;

    /// <summary>自检用：按草稿 id 把源草稿拖到目标草稿位置（等价拖拽落点）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void ReorderDraftForTest(string sourceId, string targetId)
    {
        var source = _drafts.FirstOrDefault(draft => draft.Id.Equals(sourceId, StringComparison.OrdinalIgnoreCase));
        var target = _drafts.FirstOrDefault(draft => draft.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase));
        if (source is not null && target is not null)
        {
            ReorderDraft(source.Id, target);
        }
    }

    /// <summary>自检用：按草稿连接名取草稿 id；找不到返回 null。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? DraftIdForTest(string name) =>
        _drafts.FirstOrDefault(draft => draft.Profile.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Id;

    /// <summary>自检用：当前 provider 的真实驱动元数据快照（版本 / 文件路径 / 内置来源，取不到为 null）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal DriverInfoDescriptor DriverInfoForTest => DriverInfo.Resolve(ProviderId);

    /// <summary>自检用：底部完整驱动只读行文案。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string? DriverFullRowForTest => _testDriverFull.Text;

    /// <summary>自检回读：只读连接复选框字号（DIP，外壳固定常量，不挂 IDE 缩放槽）。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal double ReadOnlyCheckboxFontSizeForTest => _readOnly.FontSize;
}
