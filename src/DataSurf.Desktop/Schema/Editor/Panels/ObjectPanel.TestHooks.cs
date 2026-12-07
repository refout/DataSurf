using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Editor.Panels;

internal sealed partial class ObjectPanel : Border
{
    /// <summary>自检用：当前面板展示的对象名与类型，只读状态回读。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string CurrentNameForTest => _name;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string CurrentKindForTest => _kind;

    /// <summary>自检用：DDL 正文与选项状态；动作按钮不经过文件选择器时走这里。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal string CurrentDdlForTest => _ddl.Text ?? string.Empty;

    // 仅供测试/自检使用：产品代码不得调用。
    internal DdlEditorOptions DdlOptionsForTest => _ddlOptions;

    // 仅供测试/自检使用：产品代码不得调用。
    internal Task SaveDdlToPathForTestAsync(string path) => SaveDdlToPathAsync(path);

    // 仅供测试/自检使用：产品代码不得调用。
    internal void OpenInConsoleForTest()
    {
        if (!string.IsNullOrWhiteSpace(_ddl.Text))
        {
            OpenDdlRequested?.Invoke(_ddl.Text);
        }
    }

}
