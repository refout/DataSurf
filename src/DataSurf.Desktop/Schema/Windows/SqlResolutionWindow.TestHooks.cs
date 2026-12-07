using Avalonia.Controls;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class SqlResolutionWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static SqlResolutionWindow ForTest(ResolutionScope scope, Action<ResolutionScope> onSave) =>
        new(scope, onSave);

    // 仅供测试/自检使用：产品代码不得调用。
    internal ResolutionScope ScopeForTest => _scope;

    // 仅供测试/自检使用：产品代码不得调用。
    internal string LastStatusForTest => _status.Text ?? string.Empty;

    /// <summary>自检切换文件作用域开关。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SetFileScopeForTest(bool enabled)
    {
        _fileScope.IsChecked = enabled;
        _scope.UseFileScope = enabled;
    }

    /// <summary>自检切换某条 schema 路径开关。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void TogglePathForTest(string schema)
    {
        _scope.Toggle(schema);
        RefreshPaths();
    }

    /// <summary>自检触发保存回调。</summary>
    // 仅供测试/自检使用：产品代码不得调用。
    internal void SaveForTest() => SaveScope();

}
