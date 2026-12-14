using Avalonia.Media;

namespace DataSurf.Desktop.Connections.Dialog;

/// <summary>
/// 数据源对话框对标 DataGrip 2026.3 的复刻常量。取证口径见 docs/connect-dialog-parity-table.md；
/// 反编译源码与参考图像素量测都未能证实的像素值，标待证标记，不拿目测值填死。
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

    // 证据：intellij.platform.resources.jar · themes/expUI/expUI_light.theme.json；
    // ui.*.selectionForeground = Gray1，Gray1 = #000000（浅色主题色板第 9 行），List 段未覆盖该键。
    public static readonly Color SelectionText = Color.FromRgb(0x00, 0x00, 0x00);

    // 证据：对照表 §4.1 · DynamicJdbcUrlEditor:494-496（ev_18d87695…）；区块垂直间距 getVSpacing()=12。
    public const double SectionVSpacing = 12;

    // 证据：对照表 §4.1 · AbstractLayout:10-11,43-46（ev_7667089c…）；平台网格默认 hgap 10 / vgap 5。
    public const double DefaultHGap = 10;
    public const double DefaultVGap = 5;

    // 证据：DataSourceSidePanel:320（ev_73b0b1cc…）图标基准 16×16，列表行按该基准取 16。
    public const int ListIconSize = 16;

    // ---- 下列像素均为截图量测值（tools/measure_connect_dialog.py 输出，见对照表附录 D），
    // 不是反编译源码常量；源码侧标签宽取 preferred width 动态测宽（ev_ef540f48…），
    // 列表宽取 getItemWidth() preferred width（ev_73b0b1cc…），无常量可回填。

    // 标签列共享固定宽 88（DG 实拍标签右缘 364、字段左界 379，标签列从内容左缘起约 84–88px）；
    // 超长标签行走 WideLabelRow 按 preferred 宽度放开，不再写死 64。
    public const double LabelColumnWidth = 88;

    // 标签与控件之间的右内边距 15px（DG 实测间距 15px；源码 innerLabelBorder = Borders.emptyLeft(10)，ev_ef540f48…）。
    public const double LabelRightInset = 15;

    // 单行控件内部高中位数 26px（field_interior_height_median）。
    public const double FieldInteriorHeight = 26;

    // 矮框（多行域 / 提示行）内部高 21px（right_fields[7]/[8].interior_height）。
    public const double CompactFieldInteriorHeight = 21;

    // 同行窄字段（端口 / 保存）宽 92、右缘贴内容区右界 964（right_fields[3]/[6].second_field）。
    public const double SecondFieldWidth = 92;

    // 同行主字段（主机 / 密码）宽 435（right_fields[3]/[6].main_field.width）。
    public const double MainFieldWidth = 435;

    // 图标栏宽 45（参考图图标轨暗像素列 12/40，栏体到约 45；截图量测）。
    public const double RailWidth = 45;

    // 列表列宽 248、左栏总宽 293（45 + 248；截图量测，源码为动态 preferred width）。
    public const double ListPanelWidth = 248;

    public const double LeftPaneWidth = RailWidth + ListPanelWidth;

    // 列表数据行高约 25px（left_list_row_gaps 24.5–25.0；源码未设 rowHeight）。
    public const double ListRowHeight = 25;

    // 分组标题文字灰 #6C707E（参考图量测口径）；条目名称随选中态取 SelectionText。
    public static readonly Color GroupTitleText = Color.FromRgb(0x6C, 0x70, 0x7E);
}
