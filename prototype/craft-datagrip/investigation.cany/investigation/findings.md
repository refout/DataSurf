# Findings

- **fnd_1** DataGrip 主窗的 UI Automation 只暴露标题栏（窗口、标题栏、系统菜单和三个窗口按钮共 8 个节点），数据库资源管理器整棵树由自绘控件组成，UIA 读不到行文本和图标。 (Seen it; evidence: ev_e0de2fbbfa7bcdcce5995b958518ae8c097a62e56ff371aa529211fb5f7223e0)
