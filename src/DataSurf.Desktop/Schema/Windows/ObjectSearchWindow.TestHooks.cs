using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Windows;

internal sealed partial class ObjectSearchWindow : Window
{
    // 仅供测试/自检使用：产品代码不得调用。
    internal static ObjectSearchWindow ForTest(ShellWindow shell, IDbSession session, NavigationHistory history) =>
        new(shell, session, history);

    // 仅供测试/自检使用：产品代码不得调用。
    internal IReadOnlyList<ObjectSearchEntry> ShownForTest => _shown;

    // 仅供测试/自检使用：产品代码不得调用。
    internal ObjectSearchEntry? LastOpenedForTest { get; private set; }

    // 仅供测试/自检使用：产品代码不得调用。
    internal bool IsClosedForTest => _closed;

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task LoadForTestAsync() => await LoadAsync();

    // 仅供测试/自检使用：产品代码不得调用。
    internal int SetQueryForTest(string text)
    {
        _query.Text = text;
        ApplyFilter();
        return _shown.Count;
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void SelectForTest(ObjectSearchEntry entry)
    {
        var index = -1;
        for (var i = 0; i < _shown.Count; i++)
        {
            if (ReferenceEquals(_shown[i], entry))
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            _list.SelectedIndex = index;
        }
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal void CloseForTest()
    {
        _closed = true;
        Close();
    }

    // 仅供测试/自检使用：产品代码不得调用。
    internal async Task<TableDocument?> ActivateForTestAsync() => await ActivateCurrentAsync();

}
