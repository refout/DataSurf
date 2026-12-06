namespace DataSurf.Desktop.Schema.Editor.Database;
/// <summary>
/// DDL 编辑器选项：对应 DataGrip DDL 预览窗格顶部的选项行。
/// 纯状态收口在这里，不碰剪贴板、文件与会话；重置、隐藏、切换都走同一组方法。
/// </summary>
internal sealed class DdlEditorOptions
{
    private const bool DefaultIncludeSchema = true;
    private const bool DefaultQuoteIdentifiers = true;
    private const bool DefaultIncludeComments = true;
    private const bool DefaultIncludeIndexes = true;

    public bool IncludeSchema { get; set; } = DefaultIncludeSchema;

    public bool QuoteIdentifiers { get; set; } = DefaultQuoteIdentifiers;

    public bool IncludeComments { get; set; } = DefaultIncludeComments;

    public bool IncludeIndexes { get; set; } = DefaultIncludeIndexes;

    /// <summary>选项行本身是否可见；隐藏后只留 DDL 正文与动作按钮。</summary>
    public bool OptionsVisible { get; set; } = true;

    public static DdlEditorOptions Default() => new();

    /// <summary>重置回出厂选项，并把选项行恢复为可见。</summary>
    public void ResetToDefaults()
    {
        IncludeSchema = DefaultIncludeSchema;
        QuoteIdentifiers = DefaultQuoteIdentifiers;
        IncludeComments = DefaultIncludeComments;
        IncludeIndexes = DefaultIncludeIndexes;
        OptionsVisible = true;
    }

    /// <summary>隐藏选项行（保留当前选项值，不重置）。</summary>
    public void HideOptions() => OptionsVisible = false;

    /// <summary>切换选项行可见性。</summary>
    public void ToggleOptionsVisibility() => OptionsVisible = !OptionsVisible;
}
