using System.Text.Json.Serialization;

namespace AnswerSheetStudio.Models;

public sealed class FaceIdSettings
{
    [Prop("标识样式", Group = "每面唯一标识", Order = 0)]
    public FaceIdStyle Style { get; set; } = FaceIdStyle.CombinedBoxes;

    [Prop("方块数量 (1~5)", Group = "每面唯一标识", Order = 1, Min = 1, Max = 5)]
    public int BlockCount { get; set; } = 4;

    [Prop("方块宽 (mm)", Group = "每面唯一标识", Order = 2, Min = 1, Max = 30)]
    public double BlockWidthMm { get; set; } = 5.0;

    [Prop("方块高 (mm)", Group = "每面唯一标识", Order = 3, Min = 1, Max = 30)]
    public double BlockHeightMm { get; set; } = 5.0;

    [Prop("方块间距 (mm)", Group = "每面唯一标识", Order = 4, Min = 0, Max = 30)]
    public double GapMm { get; set; } = 2.0;

    [Prop("距边缘 X (mm)", Group = "每面唯一标识", Order = 5, Min = 0, Max = 100)]
    public double OffsetXMm { get; set; } = 4.0;

    [Prop("距边缘 Y (mm)", Group = "每面唯一标识", Order = 6, Min = 0, Max = 100)]
    public double OffsetYMm { get; set; } = 2.0;

    [Prop("位置锚点", Group = "每面唯一标识", Order = 7)]
    public CornerAnchor Anchor { get; set; } = CornerAnchor.TopRight;

    [Prop("排列方向", Group = "每面唯一标识", Order = 8)]
    public IdOrientation Orientation { get; set; } = IdOrientation.Horizontal;

    [Prop("留白格画细框", Group = "每面唯一标识", Order = 9, Hint = "黑白组合样式中，白色格是否画空心框")]
    public bool OutlineWhiteBlocks { get; set; } = true;

    [Prop("留白格画斜线", Group = "每面唯一标识", Order = 10,
        Hint = "黑白组合样式中，白色格是否画一条左上到右下的对角斜线（智学网样式为 ▧）；不影响黑色实心格")]
    public bool SlashWhiteBlocks { get; set; } = false;

    [Prop("多栏时每栏各一个", Group = "每面唯一标识", Order = 11,
        Hint = "A3 多栏时每一栏底部各画一套标识；同一面各栏的标识完全相同（都表示该面），A4 单栏无影响")]
    public bool PerColumn { get; set; } = false;

    [Prop("与定位点同一行", Group = "每面唯一标识", Order = 12,
        Hint = "开启后每面唯一标识与四角定位点共用同一条边缘带（自动避开两端定位点），不再单独占一行，可为正文多留出一行高度；关闭则标识仍排在定位点下方。距边缘 X/Y 仍可微调")]
    public bool SameRowAsMarkers { get; set; } = true;

    public FaceIdSettings Clone() => (FaceIdSettings)MemberwiseClone();
}

public sealed class PageSettings
{
    [Prop("纸张", Group = "纸张与分页", Order = 0)]
    public PaperSize Paper { get; set; } = PaperSize.A4;

    [Prop("A3 每面栏数", Group = "纸张与分页", Order = 1, Min = 2, Max = 3, Hint = "一个「面」= 整张 A3 纸的正面或反面；栏只是面内的内容分栏。2 栏 = 左右各一张 A4 规格；3 栏 = 三等分")]
    public int Columns { get; set; } = 2;

    [Prop("基础页边距 (mm)", Group = "纸张与分页", Order = 2, Min = 0, Max = 60)]
    public double BaseMarginMm { get; set; } = 8.0;

    [Prop("标题/信息栏位置", Group = "纸张与分页", Order = 3, Hint = "默认只出现在每张纸正面的第一栏上方；A4 即奇数面。整面只放一套定位点与唯一标识")]
    public HeaderScope HeaderScope { get; set; } = HeaderScope.FrontFirstColumn;

    [Prop("自动放置标题与考生信息栏", Group = "纸张与分页", Order = 4)]
    public bool AutoHeader { get; set; } = true;

    [Prop("行间距 (mm)", Group = "版式", Order = 0, Min = 0, Max = 40, Hint = "标题到第一行、行与行之间严格一致")]
    public double LineGapMm { get; set; } = 3.0;

    [Prop("字体", Group = "版式", Order = 1, Options = new[] { "Microsoft YaHei", "SimSun", "SimHei", "KaiTi", "Arial" })]
    public string FontFamily { get; set; } = "Microsoft YaHei";

    [Prop("文字颜色", Group = "版式", Order = 2, IsColor = true)]
    public string TextColor { get; set; } = "#111111";

    [Prop("框线颜色", Group = "版式", Order = 3, IsColor = true)]
    public string BoxColor { get; set; } = "#333333";

    [Prop("框线粗细 (mm)", Group = "版式", Order = 4, Min = 0.05, Max = 3)]
    public double BoxStrokeMm { get; set; } = 0.3;

    [Prop("整栏答题区大外框", Group = "答题区外框", Order = 0, Hint = "给每一栏的全部内容（标题 / 考生信息栏 + 选择题 + 非选择题）整体画一个大外框；A3 多栏时每栏各自成框。模块自身的「答题区大外框」仍然独立生效")]
    public bool ShowAnswerAreaFrame { get; set; } = false;

    [Prop("答题区外框颜色", Group = "答题区外框", Order = 1, IsColor = true, Hint = "留空 = 使用页面设置的框线颜色")]
    public string AnswerAreaFrameColor { get; set; } = "";

    [Prop("答题区外框粗细 (mm)", Group = "答题区外框", Order = 2, Min = 0.05, Max = 3)]
    public double AnswerAreaFrameStrokeMm { get; set; } = 0.4;

    [Prop("答题区外框内缩 (mm)", Group = "答题区外框", Order = 3, Min = 0, Max = 20, Hint = "外框与内容之间的留白")]
    public double AnswerAreaFramePadMm { get; set; } = 2.0;

    [Prop("答题区外框线型", Group = "答题区外框", Order = 4, Hint = "每栏整幅答题区大外框的线型：实线或虚线；默认实线")]
    public LinePattern AnswerAreaFramePattern { get; set; } = LinePattern.Solid;

    [Prop("主标题", Group = "标题文字", Order = 0, Multiline = true)]
    public string Title { get; set; } = "2026 年普通高中学业水平考试";

    [Prop("副标题", Group = "标题文字", Order = 1, Multiline = true)]
    public string Subtitle { get; set; } = "答 题 卡    科目：____________    考试时间：______ 分钟";

    [Prop("主标题字号 (mm)", Group = "标题文字", Order = 2, Min = 2, Max = 25)]
    public double TitleSizeMm { get; set; } = 7.2;

    [Prop("副标题字号 (mm)", Group = "标题文字", Order = 3, Min = 2, Max = 20)]
    public double SubtitleSizeMm { get; set; } = 4.0;

    [Prop("标题与信息栏间距 (mm)", Group = "标题文字", Order = 4, Min = 0, Max = 30)]
    public double HeaderGapMm { get; set; } = 3.0;

    [Prop("显示页眉", Group = "页眉页脚", Order = 0)]
    public bool ShowHeader { get; set; } = true;

    [Prop("页眉文字", Group = "页眉页脚", Order = 1, Hint = "{面}/{总面}=印刷面序号；{页}/{总页}=纸张序号；{栏}/{总栏}=栏序号。整面只有一条页眉")]
    public string HeaderText { get; set; } = "{标题}  ·  第 {面} 面 / 共 {总面} 面  ·  第 {页} 张纸";

    [Prop("显示页脚", Group = "页眉页脚", Order = 2)]
    public bool ShowFooter { get; set; } = true;

    [Prop("页脚文字", Group = "页眉页脚", Order = 3)]
    public string FooterText { get; set; } = "请在各题指定区域内作答，超出区域的答案无效   ·   第 {面} 面";

    [Prop("页眉页脚字号 (mm)", Group = "页眉页脚", Order = 4, Min = 1.5, Max = 12)]
    public double HeaderFooterSizeMm { get; set; } = 3.0;

    [Prop("页眉距上边距 (mm)", Group = "页眉页脚", Order = 5, Min = 0, Max = 60,
        Hint = "页眉文字距页面上边缘的距离；仍会自动让开定位点与每面标识条")]
    public double HeaderMarginMm { get; set; } = 8.0;

    [Prop("页脚距下边距 (mm)", Group = "页眉页脚", Order = 6, Min = 0, Max = 60,
        Hint = "页脚文字距页面下边缘的距离；仍会自动让开定位点与每面标识条")]
    public double FooterMarginMm { get; set; } = 8.0;

    [Prop("页脚置于底部定位点下方", Group = "页眉页脚", Order = 7,
        Hint = "智学网样式：底部两个定位点与页面标识上移，页脚文字排在它们下方（贴近页面底部）；关闭则页脚仍在定位点上方")]
    public bool FooterBelowMarkers { get; set; } = false;

    [Prop("定位点样式", Group = "四角定位点", Order = 0)]
    public MarkerStyle MarkerStyle { get; set; } = MarkerStyle.Square;

    [Prop("定位点宽度 (mm)", Group = "四角定位点", Order = 1, Min = 2, Max = 15)]
    public double MarkerWidthMm { get; set; } = 5.0;

    [Prop("定位点高度 (mm)", Group = "四角定位点", Order = 2, Min = 2, Max = 15)]
    public double MarkerHeightMm { get; set; } = 5.0;

    [Prop("定位点贴边距 (mm)", Group = "四角定位点", Order = 3, Min = 0, Max = 20)]
    public double MarkerInsetMm { get; set; } = 1.5;

    [Prop("定位点颜色", Group = "四角定位点", Order = 4, IsColor = true)]
    public string MarkerColor { get; set; } = "#000000";

    [Prop("强制输出底色", Group = "四角定位点", Order = 5, Hint = "打印时在每个定位点下强制铺白色底，保证阅卷机识别")]
    public bool ForceMarkerBackground { get; set; } = true;

    /// <summary>旧项目用单一「定位点边长」；新版拆成宽 / 高。加载时若新字段为空且旧字段存在，则两者都等于旧边长。</summary>
    [JsonIgnore]
    public double MarkerSizeMm { get; set; }

    [Prop("中间分割线", Group = "多栏分割线", Order = 0, Hint = "仅 A3 多栏卡生效；在栏与栏之间画一条竖直分割线（参考样式）")]
    public bool ShowColumnDivider { get; set; } = false;

    [Prop("分割线颜色", Group = "多栏分割线", Order = 1, IsColor = true, Hint = "留空 = 使用页面框线颜色")]
    public string ColumnDividerColor { get; set; } = "";

    [Prop("分割线粗细 (mm)", Group = "多栏分割线", Order = 2, Min = 0.05, Max = 3)]
    public double ColumnDividerStrokeMm { get; set; } = 0.5;

    [Prop("分割线线型", Group = "多栏分割线", Order = 3, Hint = "栏间竖直分割线的线型：实线或虚线；默认实线")]
    public LinePattern ColumnDividerPattern { get; set; } = LinePattern.Solid;

    [Prop("分割线端点小标记", Group = "多栏分割线", Order = 4, Hint = "在每条分割线两端画小实心方块（参考样式中的上下端点方块）")]
    public bool ColumnDividerEndMarks { get; set; } = true;

    [Prop("端点标记宽度 (mm)", Group = "多栏分割线", Order = 5, Min = 1, Max = 20, Hint = "端点小矩形的横向尺寸")]
    public double ColumnDividerEndMarkWidthMm { get; set; } = 5.0;

    [Prop("端点标记高度 (mm)", Group = "多栏分割线", Order = 6, Min = 1, Max = 20, Hint = "端点小矩形的纵向尺寸")]
    public double ColumnDividerEndMarkHeightMm { get; set; } = 3.0;

    // ---- 左侧竖排等距黑色实心矩形（智学网 / 阅卷机同步识别标记，A4 / A3 都按整幅纸左侧画一套）----
    [Prop("显示左侧定位条", Group = "左侧定位条", Order = 0,
        Hint = "在整幅纸左侧等距画一列黑色实心小矩形（阅卷同步识别条）；A4 / A3 一致")]
    public bool ShowSideBars { get; set; } = false;

    [Prop("定位条数量", Group = "左侧定位条", Order = 1, Min = 1, Max = 40,
        Hint = "沿纸张左边从上到下均匀分布的矩形个数")]
    public int SideBarCount { get; set; } = 8;

    [Prop("定位条宽度 (mm)", Group = "左侧定位条", Order = 2, Min = 0.5, Max = 20)]
    public double SideBarWidthMm { get; set; } = 2.0;

    [Prop("定位条高度 (mm)", Group = "左侧定位条", Order = 3, Min = 0.5, Max = 20)]
    public double SideBarHeightMm { get; set; } = 7.0;

    [Prop("定位条距左边 (mm)", Group = "左侧定位条", Order = 4, Min = 0, Max = 30)]
    public double SideBarInsetMm { get; set; } = 1.5;

    [Prop("定位条上下留白 (mm)", Group = "左侧定位条", Order = 5, Min = 0, Max = 100,
        Hint = "第一个 / 最后一个矩形中心距页面上 / 下边缘的距离；中间按数量等距分布")]
    public double SideBarEndMarginMm { get; set; } = 12.0;

    [Prop("定位条颜色", Group = "左侧定位条", Order = 6, IsColor = true)]
    public string SideBarColor { get; set; } = "#000000";

    // ---- 广东高考样式：顶部白色检测区（页眉只有这一条标识）----
    [Prop("显示白色检测区页眉", Group = "广东·检测区页眉", Order = 0,
        Hint = "开启后页眉只显示顶部的「白色检测区」长条；普通页眉文字不再绘制")]
    public bool ShowDetectionHeader { get; set; } = false;

    [Prop("检测区文字", Group = "广东·检测区页眉", Order = 1)]
    public string DetectionHeaderText { get; set; } = "白 色 检 测 区 ， 请 勿 污 染 ！";

    [Prop("检测区文字颜色", Group = "广东·检测区页眉", Order = 2, IsColor = true)]
    public string DetectionHeaderColor { get; set; } = "#C2186A";

    [Prop("检测区边框颜色", Group = "广东·检测区页眉", Order = 3, IsColor = true)]
    public string DetectionHeaderBorderColor { get; set; } = "#C2186A";

    [Prop("检测区边框粗细 (mm)", Group = "广东·检测区页眉", Order = 4, Min = 0.05, Max = 3)]
    public double DetectionHeaderStrokeMm { get; set; } = 0.25;

    [Prop("检测区高度 (mm)", Group = "广东·检测区页眉", Order = 5, Min = 2, Max = 30)]
    public double DetectionHeaderHeightMm { get; set; } = 5.0;

    [Prop("检测区宽度占比 (%)", Group = "广东·检测区页眉", Order = 6, Min = 20, Max = 100)]
    public double DetectionHeaderWidthPercent { get; set; } = 94;

    [Prop("检测区距上边距 (mm)", Group = "广东·检测区页眉", Order = 7, Min = 0, Max = 40)]
    public double DetectionHeaderMarginMm { get; set; } = 2.0;

    // ---- 广东高考样式：奇数页左右页脚、顶部中间定位点、底部加号 ----
    [Prop("奇数页显示左右页脚文字", Group = "广东·页脚与标识", Order = 0,
        Hint = "奇数页（正面）在页脚左右两侧显示监制 / 制作文字；偶数页始终只保留居中的页码")]
    public bool ShowOddFooterSides { get; set; } = false;

    [Prop("页脚左侧文字", Group = "广东·页脚与标识", Order = 1)]
    public string FooterLeftText { get; set; } = "教育考试院监制";

    [Prop("页脚右侧文字", Group = "广东·页脚与标识", Order = 2)]
    public string FooterRightText { get; set; } = "有限公司制作";

    [Prop("页脚左侧文字颜色", Group = "广东·页脚与标识", Order = 3, IsColor = true)]
    public string FooterLeftColor { get; set; } = "#111111";

    [Prop("页脚右侧文字颜色", Group = "广东·页脚与标识", Order = 4, IsColor = true)]
    public string FooterRightColor { get; set; } = "#C2186A";

    [Prop("顶部中间定位点", Group = "广东·页脚与标识", Order = 5,
        Hint = "广东样式的顶部有 3 个定位点：左右两个四角定位点 + 这一个中间定位点")]
    public bool ShowTopCenterMarker { get; set; } = false;

    [Prop("顶部中间定位点横向位置 (%)", Group = "广东·页脚与标识", Order = 6, Min = 5, Max = 95)]
    public double TopCenterMarkerXPercent { get; set; } = 45;

    [Prop("底部加号标识", Group = "广东·页脚与标识", Order = 7,
        Hint = "底部两个定位点旁各画一个加号，与定位点配套")]
    public bool ShowFooterPlusMarks { get; set; } = false;

    [Prop("加号边长 (mm)", Group = "广东·页脚与标识", Order = 8, Min = 1, Max = 15)]
    public double PlusMarkSizeMm { get; set; } = 3.0;

    [Prop("加号线宽 (mm)", Group = "广东·页脚与标识", Order = 9, Min = 0.05, Max = 2)]
    public double PlusMarkStrokeMm { get; set; } = 0.35;

    // ---- 广东高考：特征点精确定位（A4 模板）----
    [Prop("定位点左右贴边距 (mm)", Group = "广东·特征点", Order = 0, Min = 0, Max = 40,
        Hint = "0=沿用四角定位点的贴边距；广东模板左右黑点中心距纸边约 19mm")]
    public double MarkerInsetXMm { get; set; } = 0;

    [Prop("定位点上边距 (mm)", Group = "广东·特征点", Order = 1, Min = 0, Max = 40,
        Hint = "0=沿用四角定位点的贴边距；广东模板顶部黑点上沿约 14.5mm")]
    public double MarkerInsetTopMm { get; set; } = 0;

    [Prop("定位点下边距 (mm)", Group = "广东·特征点", Order = 2, Min = 0, Max = 40,
        Hint = "0=沿用四角定位点的贴边距；广东模板底部黑点下沿约 282mm，即距底边 15mm")]
    public double MarkerInsetBottomMm { get; set; } = 0;

    [Prop("显示纸边横向识别块", Group = "广东·特征点", Order = 3,
        Hint = "广东模板在选择题区左右纸边各 8 个横向黑块，不压在选择题外框上")]
    public bool ShowEdgeBlocks { get; set; } = false;

    [Prop("纸边识别块数量", Group = "广东·特征点", Order = 4, Min = 1, Max = 40)]
    public int EdgeBlockCount { get; set; } = 8;

    [Prop("纸边识别块宽度 (mm)", Group = "广东·特征点", Order = 5, Min = 0.5, Max = 20)]
    public double EdgeBlockWidthMm { get; set; } = 5.0;

    [Prop("纸边识别块高度 (mm)", Group = "广东·特征点", Order = 6, Min = 0.5, Max = 20)]
    public double EdgeBlockHeightMm { get; set; } = 2.0;

    [Prop("纸边识别块贴边距 (mm)", Group = "广东·特征点", Order = 7, Min = 0, Max = 20,
        Hint = "左块右边缘应对齐注意事项栏左边缘；A4 模板约 4.9mm")]
    public double EdgeBlockInsetMm { get; set; } = 3.3;

    [Prop("纸边识别块顶部 Y (mm)", Group = "广东·特征点", Order = 8, Min = 0, Max = 297)]
    public double EdgeBlockTopMm { get; set; } = 67.8;

    [Prop("纸边识别块底部 Y (mm)", Group = "广东·特征点", Order = 9, Min = 0, Max = 297)]
    public double EdgeBlockBottomMm { get; set; } = 94.4;

    [Prop("底部加号横向位置 (mm)", Group = "广东·特征点", Order = 10, Min = 0, Max = 210,
        Hint = "0=沿用定位点旁默认位置；A4 模板左侧加号中心约 30.9mm")]
    public double PlusMarkLeftXMm { get; set; } = 0;

    [Prop("底部加号纵向位置 (mm)", Group = "广东·特征点", Order = 11, Min = 0, Max = 297,
        Hint = "0=沿用定位点下方默认位置；A4 模板加号中心约 281mm")]
    public double PlusMarkYMm { get; set; } = 0;

    [Prop("底部加号距右边 (mm)", Group = "广东·特征点", Order = 12, Min = 0, Max = 210,
        Hint = "0=与左侧对称；A4 模板右侧加号中心约 179mm，即距右边 31mm")]
    public double PlusMarkRightFromEdgeMm { get; set; } = 0;

    [Prop("内容区左边距 (mm)", Group = "广东·特征点", Order = 13, Min = 0, Max = 60,
        Hint = "0=沿用基础页边距；A4 模板设为 7.4，信息栏外框落在 x≈9.9mm")]
    public double ContentInsetLeftMm { get; set; } = 0;

    [Prop("内容区右边距 (mm)", Group = "广东·特征点", Order = 14, Min = 0, Max = 60,
        Hint = "0=沿用基础页边距；A4 模板设为 5.0，信息栏外框落在 x≈202.5mm")]
    public double ContentInsetRightMm { get; set; } = 0;

    [Prop("预览显示栏辅助线", Group = "编辑器", Order = 0, Hint = "仅预览可见，不打印")]
    public bool ShowGuides { get; set; } = true;

    public FaceIdSettings FaceId { get; set; } = new();

    /// <summary>全卷填涂尺寸模板：选择题 [A] 与考号区 [0] 默认共用；样式类型各自可选。</summary>
    public FillStyleSettings FillStyle { get; set; } = new();
}
