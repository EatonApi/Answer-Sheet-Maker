using System;
using System.Collections.Generic;

namespace AnswerSheetStudio.Models;

/// <summary>内置样式预设：统测样式1（此前所做样式）/ 智学网样式 / 广东高考样式。</summary>
public enum StylePresetKey
{
    Tongce1 = 0,
    Zhixue = 1,
    Guangdong = 2
}

public sealed class StylePresetInfo
{
    public StylePresetKey Key { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
}

/// <summary>
/// 样式预设：只改「样式相关」的页面设置与已有非作答区的外观，不动标题、纸张、栏数、字体等用户内容；
/// 全部复用现有模块与绘制逻辑，不引入新的渲染分支。「统测样式1」= 原有风格；「智学网样式」= 左侧识别条 +
/// 页面标识与底部定位点同行 + 页脚在最下 + 灰色非作答条（中央实心块）。
/// </summary>
public static class StylePresets
{
    public static readonly IReadOnlyList<StylePresetInfo> All = new List<StylePresetInfo>
    {
        new()
        {
            Key = StylePresetKey.Tongce1, Name = "统测样式1",
            Description = "常规答题卡：四角定位点、每面标识与定位点同排（上）、页脚在内容区底部。"
        },
        new()
        {
            Key = StylePresetKey.Zhixue, Name = "智学网样式",
            Description = "左侧竖排等距识别条；页面标识与底部定位点同行；页脚置于最底部；非作答区为灰色条带 + 中央实心块。"
        },
        new()
        {
            Key = StylePresetKey.Guangdong, Name = "广东高考样式",
            Description = "顶部白色检测区；正反面单块互补页面标识；品红边框与选项；首页/奇数续页考生信息栏；奇数页左右页脚文字。"
        }
    };

    public static string Name(StylePresetKey key) => key switch
    {
        StylePresetKey.Zhixue => "智学网样式",
        StylePresetKey.Guangdong => "广东高考样式",
        _ => "统测样式1"
    };

    /// <summary>广东高考样式按真实高考卡规格，仅支持 A4 单栏；其余预设支持 A4 / A3。</summary>
    public static bool IsA4Only(StylePresetKey key) => key == StylePresetKey.Guangdong;

    /// <summary>把某个预设的样式套用到已有项目（保留标题 / 纸张 / 栏数 / 模块内容）。</summary>
    public static void Apply(SheetProject p, StylePresetKey key)
    {
        if (p == null) return;
        p.Settings ??= new PageSettings();
        var s = p.Settings;
        s.FaceId ??= new FaceIdSettings();
        var f = s.FaceId;

        // 考生信息栏：统测样式1 外观全部可自定义；智学网样式主体版式固定，
        // 只允许改注意事项 / 缺考标记 / 手写字段的文字内容。这里只切版式标记，不动用户内容。
        if (p.HeaderTemplate is StudentInfoModule info)
        {
            bool enteringZhixue = key == StylePresetKey.Zhixue &&
                                  info.InfoStyle != InfoBarStyle.ZhixueFixed;
            info.InfoStyle = key switch
            {
                StylePresetKey.Zhixue => InfoBarStyle.ZhixueFixed,
                StylePresetKey.Guangdong => InfoBarStyle.GuangdongFixed,
                _ => InfoBarStyle.Custom
            };
            // 首次进入智学网样式时沿用参考图的 [0] 填涂；之后用户可自行改，重复套用同预设不再覆盖
            if (enteringZhixue) info.CandidateBoxStyle = BracketBoxStyle.Literal;
        }

        // 广东专属装饰在所有预设间统一归位，避免从广东切回后残留检测区 / 左右页脚 / 加号
        s.ShowDetectionHeader = false;
        s.ShowOddFooterSides = false;
        s.ShowTopCenterMarker = false;
        s.ShowFooterPlusMarks = false;
        s.ShowEdgeBlocks = false;
        s.MarkerInsetMm = 1.5;       // 广东专用安全边距切回通用值
        s.MarkerInsetXMm = 0;
        s.MarkerInsetTopMm = 0;
        s.MarkerInsetBottomMm = 0;
        s.PlusMarkLeftXMm = 0;
        s.PlusMarkYMm = 0;
        s.PlusMarkRightFromEdgeMm = 0;
        s.ContentInsetLeftMm = 0;
        s.ContentInsetRightMm = 0;
        s.FillStyle ??= new FillStyleSettings();
        s.FillStyle.ChoiceColor = "";
        s.FillStyle.FitCharToBox = true;   // 广东为贴样板关闭，切回其他样式归位

        if (key == StylePresetKey.Guangdong)
        {
            // 广东高考样式：品红边框与选项、顶部检测区、正反面互补单块标识
            s.TextColor = "#C2186A";
            s.BoxColor = "#C2186A";
            s.BoxStrokeMm = 0.35;
            s.HeaderScope = HeaderScope.FrontFirstColumn;
            s.AutoHeader = true;
            s.TitleSizeMm = 5.6;                  // 广东标题较长，按参考图缩小以单行显示
            s.ShowHeader = false;                 // 页眉只有白色检测区，普通页眉文字不画
            s.ShowFooter = true;
            s.FooterText = "第{面}页（共{总面}页）";
            s.FooterMarginMm = 12.0;
            s.HeaderMarginMm = 13.0;
            s.FooterBelowMarkers = false;
            s.ShowColumnDivider = false;
            s.BaseMarginMm = 10.0;
            // A4 模板内容区：信息栏外框 x9.9–202.5mm（Renderer 内缩 2.5mm）
            s.ContentInsetLeftMm = 7.4;
            s.ContentInsetRightMm = 5.0;

            s.ShowAnswerAreaFrame = true;
            s.AnswerAreaFrameColor = "#C2186A";
            s.AnswerAreaFrameStrokeMm = 0.35;
            s.AnswerAreaFramePadMm = 2.0;

            s.ShowSideBars = false;
            s.SideBarCount = 8;
            s.SideBarInsetMm = 1.5;
            s.SideBarColor = "#000000";

            s.ShowDetectionHeader = true;
            s.DetectionHeaderText = "白 色 检 测 区 ， 请 勿 污 染 ！";
            s.DetectionHeaderColor = "#C2186A";
            s.DetectionHeaderBorderColor = "#C2186A";
            s.DetectionHeaderStrokeMm = 0.25;
            s.DetectionHeaderHeightMm = 3.5;              // A4 模板：y 9.0–12.5mm
            s.DetectionHeaderWidthPercent = 92;           // A4 模板：x 7.7–201.5mm
            s.DetectionHeaderMarginMm = 9.0;

            s.ShowOddFooterSides = true;
            s.FooterLeftText = "教育考试院监制";
            s.FooterRightText = "有限公司制作";
            s.FooterLeftColor = "#111111";
            s.FooterRightColor = "#C2186A";

            s.ShowTopCenterMarker = true;
            s.TopCenterMarkerXPercent = 37.8;        // A4 模板：中间黑点中心 x≈79.4mm / 210
            s.ShowFooterPlusMarks = true;
            s.PlusMarkSizeMm = 4.0;
            s.PlusMarkStrokeMm = 0.35;
            s.PlusMarkLeftXMm = 30.9;
            s.PlusMarkYMm = 281.0;
            s.PlusMarkRightFromEdgeMm = 31.0;

            s.MarkerStyle = MarkerStyle.Square;
            s.MarkerWidthMm = 3.8;                   // A4 模板：3.7–3.9mm
            s.MarkerHeightMm = 3.8;
            // 内容上边距不再被定位点安全带整体推低：四角 / 顶部黑点仍用下面的独立坐标
            s.MarkerInsetMm = 9.5;
            s.MarkerInsetXMm = 17.3;                 // 左右黑点 x 17.3–20.9 / 188.6–192.2mm
            s.MarkerInsetTopMm = 14.5;               // 顶部黑点 y 14.5–18.3mm
            s.MarkerInsetBottomMm = 14.6;            // 底部黑点 y 278.4–282.2mm
            s.MarkerColor = "#000000";
            s.ForceMarkerBackground = true;

            s.ShowEdgeBlocks = true;                 // 选择题区两侧纸边横向识别块
            s.EdgeBlockCount = 8;
            s.EdgeBlockWidthMm = 5.0;
            s.EdgeBlockHeightMm = 2.2;
            s.EdgeBlockInsetMm = 4.9;   // 黑块右边缘 x≈9.9mm = 注意事项栏左边缘
            s.EdgeBlockTopMm = 67.8;
            s.EdgeBlockBottomMm = 94.4;

            f.Style = FaceIdStyle.ComplementarySingle;   // 单块左右互补：正面左 / 反面右
            f.Orientation = IdOrientation.Horizontal;
            f.Anchor = CornerAnchor.BottomLeft;
            f.SameRowAsMarkers = true;
            f.BlockCount = 1;
            f.BlockWidthMm = 3.8;
            f.BlockHeightMm = 3.8;
            f.GapMm = 0;
            f.OffsetXMm = 0;
            f.OffsetYMm = 0;
            f.OutlineWhiteBlocks = false;
            f.SlashWhiteBlocks = false;
            f.PerColumn = false;

            // A4 模板：选项 [A] 紧凑排列，4 列可容纳；仅调几何尺寸，字号仍由用户设定
            // 样板选项 [A] 的括号高度约 2.8mm；字号仍保持默认，由用户在设置里自行调整
            s.FillStyle.HeightMm = 2.8;
            s.FillStyle.ArmMm = 0.8;
            s.FillStyle.GapMm = 0.4;
            s.FillStyle.RightGapMm = 0.4;
            s.FillStyle.ChoiceColor = "#C2186A";
        }
        else if (key == StylePresetKey.Zhixue)
        {
            // 智学网样式
            s.ShowSideBars = true;
            s.SideBarCount = 8;
            s.SideBarWidthMm = 2.0;
            s.SideBarHeightMm = 7.0;
            s.SideBarInsetMm = 1.5;
            s.SideBarEndMarginMm = 12.0;
            s.SideBarColor = "#000000";

            s.FooterBelowMarkers = true;
            s.ShowColumnDivider = false;          // A4 / A3 智学网样式均不画中间分割线

            f.Orientation = IdOrientation.Horizontal;
            f.Anchor = CornerAnchor.BottomCenter; // 页面标识居底部、与下方定位点同行
            f.SameRowAsMarkers = true;
            f.Style = FaceIdStyle.CombinedBoxes;
            f.BlockCount = 3;
            f.BlockWidthMm = 4.0;
            f.BlockHeightMm = 4.0;
            f.GapMm = 1.2;
            f.OffsetXMm = 0;
            f.OffsetYMm = 0;
            f.OutlineWhiteBlocks = true;
            f.SlashWhiteBlocks = true;   // 参考图：留白格画对角斜线 ▧
            f.PerColumn = true;          // A3 多栏：每栏底部各一个标识，同面各栏标识完全相同

            s.MarkerStyle = MarkerStyle.Square;
            s.MarkerWidthMm = 5.0;
            s.MarkerHeightMm = 5.0;
            s.MarkerInsetMm = 1.5;
        }
        else
        {
            // 统测样式1：恢复默认样式值
            s.ShowSideBars = false;
            s.SideBarCount = 8;
            s.SideBarWidthMm = 2.0;
            s.SideBarHeightMm = 7.0;
            s.SideBarInsetMm = 1.5;
            s.SideBarEndMarginMm = 12.0;
            s.SideBarColor = "#000000";

            s.FooterBelowMarkers = false;
            s.ShowColumnDivider = false;

            f.Orientation = IdOrientation.Horizontal;
            f.Anchor = CornerAnchor.TopRight;
            f.SameRowAsMarkers = true;
            f.Style = FaceIdStyle.CombinedBoxes;
            f.BlockCount = 4;
            f.BlockWidthMm = 5.0;
            f.BlockHeightMm = 5.0;
            f.GapMm = 2.0;
            f.OffsetXMm = 4.0;
            f.OffsetYMm = 2.0;
            f.OutlineWhiteBlocks = true;
            f.SlashWhiteBlocks = false;  // 统测样式1：留白格保持空白
            f.PerColumn = false;         // 统测样式1：整面只画一套标识

            s.MarkerStyle = MarkerStyle.Square;
            s.MarkerWidthMm = 5.0;
            s.MarkerHeightMm = 5.0;
            s.MarkerInsetMm = 1.5;
        }

        // 非作答区外观也随预设切换（保留其文字 / 高度 / 位置）
        if (p.Modules != null)
        {
            foreach (var m in p.Modules)
            {
                if (m is not NonAnswerModule na) continue;
                if (key == StylePresetKey.Guangdong)
                {
                    na.BackgroundColor = "#F7D6E6";
                    na.BorderStyle = BorderPattern.Solid;
                    na.BorderColor = "#C2186A";
                    na.TextColor = "#C2186A";
                    na.ShowCenterBlock = false;
                    na.Text = "请勿在此处做任何标记或作答";
                    na.FontSizeMm = 7.0;
                }
                else if (key == StylePresetKey.Zhixue)
                {
                    na.BackgroundColor = "#D9D9D9";
                    na.BorderStyle = BorderPattern.None;
                    na.ShowCenterBlock = true;
                    na.CenterBlockWidthMm = 10;
                    na.CenterBlockHeightMm = 8;
                    na.CenterBlockColor = "#000000";
                    na.Text = "";
                    na.FontSizeMm = 6.0;
                }
                else
                {
                    na.BackgroundColor = "#F2F2F2";
                    na.BorderStyle = BorderPattern.Solid;
                    na.ShowCenterBlock = false;
                    na.Text = "非作答区\n请勿在此区域内作答";
                }
            }
        }
    }

    /// <summary>用预设创建一个新项目：套用样式 + 复用现有模块铺一套与参考图相近的起始内容。</summary>
    public static SheetProject Create(string title, string subtitle, PaperSize paper, int columns,
        StylePresetKey key, bool withSampleModules)
    {
        // 广东高考样式仅 A4 单栏（真实高考卡规格），A3 一律收敛
        if (IsA4Only(key)) { paper = PaperSize.A4; columns = 1; }
        var p = SheetProject.CreateSample();
        p.Settings.Title = title ?? "";
        p.Settings.Subtitle = subtitle ?? "";
        p.Settings.Paper = paper;
        p.Settings.Columns = paper == PaperSize.A4 ? 1 : Math.Clamp(columns, 2, 3);
        Apply(p, key);

        if (key == StylePresetKey.Guangdong && withSampleModules)
        {
            // 用现有模块拼一套广东高考风格的起始内容：条形码信息栏 + AB卷选择题 + 解答题 + 偶数页非作答区
            p.Modules.Clear();
            if (p.HeaderTemplate is StudentInfoModule info)
            {
                info.Mode = InfoBarMode.BarcodeOnly;
                info.BarcodeText = "条形码粘贴处\n（请核对条形码上的考生号和姓名）";
                info.BarcodeTextColor = "#C2186A";
                info.BarcodeTextSizeMm = 5.2;
            }
            var choice = new ChoiceModule
            {
                Name = "选择题（1~16）", Title = "", ShowTitle = false,
                Kind = ChoiceKind.Single, Display = ChoiceDisplay.Bracket,
                BracketStyle = BracketBoxStyle.Literal,
                QuestionCount = 16, OptionCount = 4, StartNumber = 1,
                OptionGapMm = 0.5, ColumnGapMm = 1.0,  // A4 模板：选项/题列紧凑排列
                QuestionLayout = ChoiceLayout.Vertical, VerticalColumns = 4,   // A4 模板：1/5/9/13 同行，共 4 行
                // 模板 4 行选择题总高约 21mm：行高 4.8 + 行距 0，外框内缩 2.8
                RowHeightMm = 4.8, RowGapMm = 0, ShowGroupFrame = true, GroupFrameColor = "#C2186A",
                ShowABVolumeBox = true, ABBoxWidthMm = 34, ABRightGapMm = 0, ShowRowSideBlocks = false,
                RowSideBlockWidthMm = 2.2, RowSideBlockHeightMm = 4.6,
                RegionWidthPercent = 100, RegionAlign = RegionAlign.Center
            };
            p.Modules.Add(choice);
            p.Modules.Add(new CustomModule
            {
                Name = "非选择题说明", ShowTitle = false, ShowGroupFrame = false,
                Text = "以下为非选择题答题区，必须用黑色字迹的钢笔或签字笔在指定区域内按题号顺序作答，否则答案无效。",
                FontSizeMm = 3.6, HeightMm = 8, Align = TextAlign.Left
            });
            p.Modules.Add(new SolutionModule
            {
                Name = "解答题", Title = "", ShowTitle = false,
                QuestionCount = 2, StartNumber = 17, AreaHeightMm = 62,
                ShowGuideLines = true, ShowGroupFrame = true, GroupFrameColor = "#C2186A"
            });
            var bar = (NonAnswerModule)ModuleFactory.Create("nonanswer");
            bar.Name = "非作答区（偶数页顶部）";
            bar.FixedPage = 2;
            bar.FixedX = 12;
            bar.FixedY = 12;
            bar.HeightMm = 70;
            p.Modules.Add(bar);
            Apply(p, key);   // 让新增模块也带上广东样式外观
        }

        if (key == StylePresetKey.Zhixue && withSampleModules)
        {
            // 用现有模块拼一套智学网风格的起始内容：判断题 [T][F] + 自定义说明 + 非作答条
            p.Modules.Clear();
            var info = p.HeaderTemplate as StudentInfoModule;
            if (info != null)
            {
                // 参考图的固定版式：左侧两行手写字段 + 注意事项框 + 正确填涂/缺考标记图例；右侧 8 位考号网格
                info.InfoTitle = "注意事项";
                info.Mode = InfoBarMode.Both;
                info.FieldLabels = "姓名,班级,考场/座位号";
                info.CandidateDigits = 8;
                info.CandidateTitle = "准考证号";
                info.CandidateBoxStyle = BracketBoxStyle.Literal;   // 参考图为字面中括号 [0]
                info.CorrectFillText = "正确填涂";
                info.AbsenceMarkText = "缺考标记";
                info.NoticeText = string.Join("\n",
                    "1. 答题前请将姓名、班级、考场、准考证号填写清楚。",
                    "2. 客观题答题，必须使用2B铅笔填涂，修改时用橡皮擦干净。",
                    "3. 主观题答题，必须使用黑色签字笔书写。",
                    "4. 必须在题号对应的答题区域内作答，超出答题区域书写无效。",
                    "5. 保持答卷清洁、完整。");
            }
            p.Modules.Add(new CustomModule
            {
                Name = "填涂说明", ShowTitle = false, ShowGroupFrame = false,
                Text = "填涂说明：请各位同学务必认真填写，对应清楚作业的日期与题号，按要求填涂，谢谢配合！准考证号也需填涂！",
                FontSizeMm = 5.0, HeightMm = 18, Align = TextAlign.Left
            });
            p.Modules.Add(new ChoiceModule
            {
                Name = "判断题（T / F）", Title = "判断题（正确的填 T，错误的填 F）",
                Kind = ChoiceKind.Judgement, Display = ChoiceDisplay.Bracket,
                JudgementLabels = "T,F", QuestionCount = 20, StartNumber = 1,
                ShowGroupFrame = true
            });
            var bar = (NonAnswerModule)ModuleFactory.Create("nonanswer");
            bar.Name = "非作答区（灰色条）";
            bar.HeightMm = 14;
            bar.FixedY = 12;
            bar.FixedPage = 2;   // 参考图中灰条在续页顶部，避免与首页大标题重叠
            p.Modules.Add(bar);
            Apply(p, key);   // 让新增的非作答条也带上正确外观
        }
        return p;
    }
}
