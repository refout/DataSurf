using Avalonia.Media;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 数据源对话框对标 DataGrip 2026.3 的复刻常量。取证口径见 docs/connect-dialog-parity-table.md；
/// 反编译源码与参考图像素量测都未能证实的像素值，标 TODO(evidence)，不拿目测值填死。
/// </summary>
internal static class ConnectDialogParity
{
    // 证据：对照表 §1 · DatabaseConfigEditorImpl:211（ev_b6989cb5…）；OnePixelSplitter(false, 0.3F)。
    public const double LeftPaneRatio = 0.3;

    // 证据：对照表 §1 · DatabaseConfigEditorImpl:200（ev_b6989cb5…）；右栏 BorderLayout(0, 5)，垂直 gap 5。
    public const double RightPaneGap = 5;

    // 证据：docs/evidence/reference-measurements.txt（measure-reference.ps1，参考图 f2e7cb93 980×749）。
    // 选中行底色采样四点均为 208,223,254。
    public static readonly Color SelectionBackground = Color.FromRgb(208, 223, 254);

    // 参考图选中文字约 #2B2F36（任务书实测口径）；量测脚本未分离文字与图标像素，
    // 文字色进一步分位值仍 TODO(evidence)。
    public static readonly Color SelectionText = Color.FromRgb(0x2B, 0x2F, 0x36);

    // 证据：对照表 §4.1 · DynamicJdbcUrlEditor:494-496（ev_18d87695…）；区块垂直间距 getVSpacing()=12。
    public const double SectionVSpacing = 12;

    // 证据：对照表 §4.1 · AbstractLayout:10-11,43-46（ev_7667089c…）；平台网格默认 hgap 10 / vgap 5。
    public const double DefaultHGap = 10;
    public const double DefaultVGap = 5;

    // TODO(evidence)：图标基准 16×16（DataSourceSidePanel:320，ev_73b0b1cc…）已确证来源，尺寸取 16。
    public const int ListIconSize = 16;

    // TODO(evidence)：下列像素在源码无常量（对照表附录 B），待运行时量测回填：
    // 图标栏宽 45、列表宽 248、左栏总宽 294、列表行高 27/22、标签列宽 69、标签起点 x=302、
    // 内容区左界 x=371、内容区宽 593、主机框宽 436、组间 24、区块间 44–61。当前按结构与平台默认实现。
}
