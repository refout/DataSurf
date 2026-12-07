using Avalonia.Controls;
using DataSurf.Core.Settings;

namespace DataSurf.Desktop.Shell.Settings;

/// <summary>
/// 页面上下文：页面只经这里读写草稿与策略、登记设置行、取共享构件与脏标记回调，
/// 不直接持有宿主注册表与外壳控件；后续新页按同一上下文接入。
/// </summary>
internal sealed class SettingsPageContext
{
    private readonly SettingsWindowHost _host;

    internal SettingsPageContext(SettingsWindowHost host) => _host = host;

    /// <summary>开窗时的草稿副本，页面改动先落这里，Apply 才写回偏好存储。</summary>
    internal Draft Draft => _host.Draft;

    /// <summary>策略设置：被策略锁定的字段禁用并挂来源徽标。</summary>
    internal PolicySettings Policy => _host.Policy;

    /// <summary>既有数据目录，不新开第二套存储。</summary>
    internal string DataFolder => _host.DataFolder;

    /// <summary>所属外壳窗口，供弹窗类按钮挂宿主。</summary>
    internal Window Owner => _host.Owner;

    /// <summary>标记草稿相对开窗时被改动，触发 Apply 按钮可用。</summary>
    internal void MarkDirty() => _host.MarkDirty();

    internal ComboBox Choice(string[] items, int selected) => SettingsWindowHost.Choice(items, selected);

    internal CheckBox Check(string label, bool isChecked) => SettingsWindowHost.Check(label, isChecked);

    internal TextBox TextBoxInput(string value) => SettingsWindowHost.TextBoxInput(value);

    internal Border Card(string title, params Control[] rows) => SettingsWindowHost.Card(title, rows);

    internal Control Page(params Control[] cards) => SettingsWindowHost.Page(cards);

    internal Border RegisterRow(
        string pageKey,
        string label,
        Control field,
        string? lockKey,
        string[] keywords,
        string? hint = null) =>
        _host.RegisterRow(pageKey, label, field, lockKey, keywords, hint);

    internal Control RegisterCheck(string pageKey, CheckBox box, string[] keywords) =>
        _host.RegisterCheck(pageKey, box, keywords);

    /// <summary>外观页密度下拉引用，供尚未迁出的网格页行高下拉反向同步选中项。</summary>
    internal ComboBox? DensityField { get => _host.DensityField; set => _host.DensityField = value; }

    /// <summary>网格页行高下拉引用，供外观页密度下拉反向同步选中项。</summary>
    internal ComboBox? GridRowHeightField { get => _host.GridRowHeightField; set => _host.GridRowHeightField = value; }
}
