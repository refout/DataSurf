namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 切换器：汇总当前打开的页签与树里已加载的对象，浮层上下键移动、回车打开。
/// 不另造工具窗口切换器——DataSurf 的真实可切宿主就是页签与已加载对象。
/// </summary>
internal sealed partial class ShellWindow
{
    private readonly SwitcherOverlay _switcher = new();

    private void OpenSwitcher()
    {
        _switcher.SetItems(BuildSwitcherItems());
        _switcher.Open();
    }

    private void SwitcherMove(int delta)
    {
        if (!_switcher.IsOpen)
        {
            OpenSwitcher();
        }

        _switcher.Move(delta);
    }

    private void SwitcherForward() => SwitcherMove(1);

    private void SwitcherBackward() => SwitcherMove(-1);

    private IEnumerable<SwitcherItem> BuildSwitcherItems()
    {
        for (var i = 0; i < _docOrder.Count; i++)
        {
            var index = i;
            var doc = _docOrder[i];
            var title = doc is QueryDocument query ? query.Title : ((TableDocument)doc).Key;
            yield return new SwitcherItem(title, "页签", () => ShowDocument(index), IsDocumentModified(doc));
        }

        foreach (var reference in _tree.LoadedObjects())
        {
            var target = reference;
            yield return new SwitcherItem(target.Name, target.Container + " · " + target.Kind, () =>
            {
                if (target.Kind is "table" or "view")
                {
                    OpenTable(target.Container, target.Name);
                }
                else
                {
                    ShowDefinition(target);
                }
            });
        }
    }

    internal int SwitcherCountForTest => _switcher.CountForTest;

    internal string SwitcherSelectedTitleForTest => _switcher.SelectedTitleForTest;

    internal void OpenSwitcherForTest() => OpenSwitcher();

    internal void SwitcherMoveForTest(int delta) => SwitcherMove(delta);
}
