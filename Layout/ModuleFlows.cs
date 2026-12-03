using System.Windows.Media.Imaging;
using AnswerSheetStudio.Models;

namespace AnswerSheetStudio.Layout;

public sealed class LayoutContext
{
    public SheetProject Project { get; init; }
    public PageSettings S => Project.Settings;
    public string Family => S.FontFamily;
    public List<string> Warnings { get; } = new();
    /// <summary>本次排版中页面上可直接拖拽调整的区域（仅真实构建时收集）。</summary>
    public List<ModuleRegion> Regions { get; } = new();
    public int PageIndex, Column;
    public bool CollectRegions = true;

    public void Warn(string message)
    {
        if (!Warnings.Contains(message)) Warnings.Add(message);
    }
}

public abstract class ModuleFlow
{
    public ModuleBase Module { get; }
    public bool Done { get; protected set; }
    protected bool TitleDrawn;
    protected int Cursor;

    protected ModuleFlow(ModuleBase module) { Module = module; }

    public abstract void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY);

    /// <summary>
    /// 统一的区域包装：① 按「区域宽度 / 水平对齐」收窄排版区；② 把内容向内缩进后交给各 Flow 排版；
    /// ③ 按「指定区域高度 / 最小高度」调整整块尺寸（调大留白、调小等比压缩）；
    /// ④ 最外层补整组外框（跨栏续排时每栏各自成框）。所有模块都可用，非选择题模块默认开启外框。
    /// </summary>
    protected const double GroupFramePad = 2.8;

    public void FillWrapped(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        // 1) 区域宽度与栏内水平对齐
        double pct = Math.Clamp(Module.RegionWidthPercent, 20, 100) / 100.0;
        double w = Math.Max(10, area.W * pct);
        double x = Module.RegionAlign switch
        {
            RegionAlign.Center => area.X + (area.W - w) / 2,
            RegionAlign.Right => area.X + area.W - w,
            _ => area.X
        };
        // 水平偏移由页面上直接拖拽写入：以左边界为锚点，避免改宽度时被对齐方式挪走
        if (Module.RegionOffsetMm > 0) x = area.X + Module.RegionOffsetMm;
        x = Math.Clamp(x, area.X, Math.Max(area.X, area.X + area.W - w));
        var region = new RectMm(x, area.Y, w, Math.Max(0, bottom - area.Y));

        bool framed = Module.ShowGroupFrame;
        var work = framed ? region.Inset(GroupFramePad, GroupFramePad, GroupFramePad, 0) : region;
        double effBottom = Math.Max(work.Y, bottom - (framed ? GroupFramePad : 0));

        // 指定高度只作用于模块的第一段；跨栏 / 跨面续排部分保持自然高度
        bool firstSegment = Cursor == 0 && !TitleDrawn;
        int before = cmds.Count;
        int regionBefore = ctx.Regions.Count;
        Fill(work, effBottom, force, ctx, cmds, out double innerY);
        bool hasContent = cmds.Count > before || innerY > work.Y + 0.001;
        // 没有真正放进内容时必须原样返回，否则会被分页循环误判为「有进展」
        if (!hasContent) { newY = area.Y; return; }

        // 2) 内容自然高度 -> 指定 / 最小高度
        double gap = Math.Max(0, ctx.S.LineGapMm);
        double span = Math.Max(1, innerY - area.Y);                  // 含尾部行间距
        double outer = Math.Max(1, span - gap + (framed ? GroupFramePad : 0)); // 外框自然高
        double available = Math.Max(1, bottom - area.Y);
        double maxFrame = Math.Max(1, available - gap);
        double desired = outer;
        if (Module.RegionMinHeightMm > 0) desired = Math.Max(desired, Module.RegionMinHeightMm);
        if (firstSegment && Module.RegionHeightMm > 0) desired = Module.RegionHeightMm;
        if (desired > maxFrame)
        {
            ctx.Warn($"「{Module.Name}」区域指定高度 {desired:0.0}mm 超过本面可用 {maxFrame:0.0}mm，已收敛到可用高度。");
            desired = maxFrame;
        }

        // 3) 调小：把本次内容整体等比压缩；调大：内容在上、下方留白作答
        double k = 1;
        if (desired < outer - 0.01)
        {
            k = Math.Max(0.45, desired / outer);
            if (k > desired / outer + 0.001)
                ctx.Warn($"「{Module.Name}」区域高度过小，内容最多压缩到自然高度的 45%，请调大高度或减少题量。");
            ScaleVertical(cmds, before, area.Y, k);
        }
        // 内部子区域（解答题每题框、考号网格）也必须跟着压缩，否则预览页手柄与真实框错位
        if (k < 1 && ctx.CollectRegions)
            ScaleRegions(ctx.Regions, regionBefore, area.Y, k);
        double frameH = Math.Min(maxFrame, Math.Max(outer * k, desired));
        if (framed && frameH > 2)
            cmds.Add(DrawCmd.Rect(region.X, region.Y, region.W, frameH,
                Module.EffectiveGroupFrameColor(ctx.S), strokeMm: ctx.S.BoxStrokeMm,
                dashed: Module.GroupFramePattern == LinePattern.Dashed));

        // 记录真实区域矩形，供预览页直接拖拽调整大小
        if (ctx.CollectRegions)
            ctx.Regions.Add(new ModuleRegion
            {
                Kind = ModuleRegionKind.Region,
                ModuleId = Module.Id, Module = Module, Label = Module.Name,
                PageIndex = ctx.PageIndex, Column = ctx.Column,
                Bounds = new RectMm(region.X, region.Y, region.W, frameH),
                BaseWidthMm = area.W, ContentX = area.X,
                MinWidthMm = Math.Max(2, area.W * 0.20), MaxWidthMm = area.W,
                // 拖到过矮会挤坏版式：拖动下限取自然高度的一半，更极端的值仍可在属性面板里填
                MinHeightMm = Math.Max(8, outer * 0.5), MaxHeightMm = Math.Max(20, available - gap),
                IsFirstSegment = firstSegment, CanResizeHeight = firstSegment
            });

        newY = Math.Min(area.Y + frameH + gap, bottom);
    }

    /// <summary>把本次 Fill 内部收集的子区域按同一比例垂直压缩（RectMm 是只读结构，整体替换）。</summary>
    private static void ScaleRegions(List<ModuleRegion> regions, int start, double originY, double k)
    {
        for (int i = start; i < regions.Count; i++)
        {
            var r = regions[i];
            var b = r.Bounds;
            r.Bounds = new RectMm(b.X, originY + (b.Y - originY) * k,
                b.W, Math.Max(1, b.H * k));
            var c = r.Container;
            if (c.W > 0 && c.H > 0)
                r.Container = new RectMm(c.X, originY + (c.Y - originY) * k,
                    c.W, Math.Max(1, c.H * k));
        }
    }

    /// <summary>把本次新增的绘制指令以 originY 为轴做垂直等比缩放（字号与线宽不变）。</summary>
    private static void ScaleVertical(List<DrawCmd> cmds, int start, double originY, double k)
    {
        for (int i = start; i < cmds.Count; i++)
        {
            var c = cmds[i];
            c.Y = originY + (c.Y - originY) * k;
            if (c.Kind == DrawKind.Line)
                c.Y2 = originY + (c.Y2 - originY) * k;
            // 文字块不压缩高度：字号本身不会缩小，压 H 会把标题 / 题号裁掉
            if (c.Kind != DrawKind.Text) c.H = Math.Max(0, c.H * k);
            if (c.Kind == DrawKind.Polygon)
                for (int j = 0; j < c.Points.Count; j++)
                {
                    var p = c.Points[j];
                    c.Points[j] = new PointMm(p.X, originY + (p.Y - originY) * k);
                }
        }
    }

    /// <summary>
    /// 模块标题占高：跨栏 / 跨页续排段可由「续排显示模块标题」关掉（连标题行高度一起省掉）。
    /// 只控制模块标题；小题自己的「N题续」等在 SolutionFlow 里独立绘制，不受此处影响。
    /// </summary>
    protected double TitleHeight(LayoutContext ctx) =>
        Module.ShowTitle && !string.IsNullOrWhiteSpace(Module.Title) &&
        (Cursor == 0 || Module.ShowContinueTitle)
            ? Module.TitleSizeMm * 1.5 : 0;

    protected void EmitTitle(RectMm area, ref double y, LayoutContext ctx, List<DrawCmd> cmds)
    {
        double h = TitleHeight(ctx);
        if (h <= 0) { TitleDrawn = true; return; }
        string title = Module.Title + (Cursor > 0 ? "（续）" : "");
        cmds.Add(DrawCmd.Text(area.X, y, area.W, h, title,
            Module.TitleSizeMm, ctx.Family, ctx.S.TextColor,
            TextAlign.Left, VAlign.Middle, true));
        y += h + ctx.S.LineGapMm;
        TitleDrawn = true;
    }

    protected static bool Fits(double y, double h, double bottom, bool force) =>
        force || y + h <= bottom + 0.001;

    protected void Finish(bool force, double y, out double newY)
    {
        Done = Done || Cursor >= Total();
        if (!Done) TitleDrawn = false;
        newY = y;
    }

    protected abstract int Total();
}

public static class ModuleFlowFactory
{
    public static ModuleFlow Create(ModuleBase m) => m switch
    {
        ChoiceModule => new ChoiceFlow(m),
        BlankModule => new BlankFlow(m),
        SolutionModule => new SolutionFlow(m),
        EssayModule => new EssayFlow(m),
        NonAnswerModule => new NonAnswerFlow(m),
        StudentInfoModule => new InfoFlow(m),
        ImageModule => new ImageFlow(m),
        CustomModule => new CustomFlow(m),
        _ => new CustomFlow(m)
    };
}

public sealed class ChoiceFlow : ModuleFlow
{
    private sealed class Parts
    {
        public double NumW, OptW, LineW, Pad, Total;
        public double MaxBoxW;
        public bool Stack;
        /// <summary>选项竖排时的填涂框高度与上下步进（Fill 中按可用高度再收敛）。</summary>
        public double UnitH, Step;
        public double[] BoxW = Array.Empty<double>();
    }

    public ChoiceFlow(ModuleBase m) : base(m) { }
    protected override int Total() => ((ChoiceModule)Module).QuestionCount;

    // 单题（按该题自己的选项标签）的尺寸测量；numW 为全局题号最大宽度（已含留白）
    private static Parts MeasureOne(ChoiceModule m, string[] labels, LayoutContext ctx, FillStyleSpec baseSpec, double numW)
    {
        var boxW = new double[labels.Length];
        double optW = 0, maxBox = 0;
        if (m.Display != ChoiceDisplay.Underline)
        {
            // 单元宽度完全由生效的填涂规格决定（全卷模板或模块单独设定）
            for (int i = 0; i < labels.Length; i++)
            {
                boxW[i] = baseSpec.UnitWidth(labels[i], ctx.Family);
                optW += boxW[i] + m.OptionGapMm;
                maxBox = Math.Max(maxBox, boxW[i]);
            }
        }
        double lineW = m.Display switch
        {
            ChoiceDisplay.Underline => m.UnderlineLengthMm,
            ChoiceDisplay.Both => m.UnderlineLengthMm + 2.0,
            _ => 0
        };
        double pad = 2.0;
        // 选项竖排时每题只占一个填涂框的宽度，但要用掉「选项个数」的高度
        bool stack = m.OptionLayout == OptionLayout.Vertical && m.Display != ChoiceDisplay.Underline;
        double optSpan = stack ? maxBox : optW;
        return new Parts { NumW = numW, OptW = optW, LineW = lineW, Pad = pad, BoxW = boxW,
                           MaxBoxW = maxBox, Stack = stack,
                           Total = numW + optSpan + lineW + pad };
    }

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (ChoiceModule)Module;
        var baseSpec = FillStyleSpec.ForChoice(ctx.S, m);

        // 全局题号最大宽度（所有题共用同一题号列宽，避免题号长短导致错位）
        double numW = 0;
        if (m.ShowNumber)
        {
            for (int i = 0; i < m.QuestionCount; i++)
                numW = Math.Max(numW, TextMeasurer.Width(m.NumberFor(i), m.FontSizeMm, ctx.Family));
            numW += 1.2;
        }

        // 广东高考：AB 卷选择区占用左侧宽度，题目整体向右避让
        double abW = m.ShowABVolumeBox
            ? Math.Clamp(m.ABBoxWidthMm, 15, Math.Max(15, Math.Min(80, area.W * 0.4)))
            : 0;
        double abGap = abW > 0 ? Math.Max(0, m.ABRightGapMm) : 0;   // AB 框右侧留白（广东模板标题在框内可为 0）
        double qX = area.X + abW + abGap;
        double qW = Math.Max(20, area.W - (qX - area.X));

        // 逐题测量，找「最宽单题」与「最高行」，用统一的单元格尺寸，保证不重叠、不溢出栏宽
        double maxTotal = 0;
        for (int i = 0; i < m.QuestionCount; i++)
        {
            var labels = m.LabelsFor(i);
            if (labels.Length == 0) labels = new[] { "A" };
            var p0 = MeasureOne(m, labels, ctx, baseSpec, numW);
            maxTotal = Math.Max(maxTotal, p0.Total);
        }

        double scale = maxTotal > qW ? Math.Max(0.30, qW / maxTotal) : 1.0;
        if (scale < 0.999)
            ctx.Warn($"「{m.Name}」单题实测宽度 {maxTotal:0.0}mm 超过栏宽，已自动缩放 {scale:0.00} 倍以保证整题不溢出。");
        var spec = baseSpec.Scaled(scale);
        // 显式指定题行间距的紧凑模板（广东高考）：字符按括号高度自动缩小是预期行为，不再误报
        if (m.Display != ChoiceDisplay.Underline && m.RowGapMm < 0 &&
            spec.NeedsAutoFit(spec.UnitHeight))
            ctx.Warn($"「{m.Name}」填涂框高 {spec.UnitHeight:0.0}mm 小于字符字号所需高度，" +
                     "已自动缩小 [A] 字符以保证完整显示；可在「全卷填涂样式」关闭「字符自动适应框高」。");

        double itemW = maxTotal * scale;
        double baseUnitH = Math.Max(1, spec.UnitHeight);
        double stepBase = baseUnitH + Math.Max(0, m.OptionStackGapMm * scale);
        bool stack = m.OptionLayout == OptionLayout.Vertical && m.Display != ChoiceDisplay.Underline;
        // 最大行高：竖排取决于选项最多的那题；横排所有题一致
        double maxRowH = 0;
        if (stack)
        {
            for (int i = 0; i < m.QuestionCount; i++)
            {
                var labels = m.LabelsFor(i);
                if (labels.Length == 0) labels = new[] { "A" };
                maxRowH = Math.Max(maxRowH, Math.Max(m.RowHeightMm, stepBase * labels.Length));
            }
        }
        else
        {
            maxRowH = Math.Max(m.RowHeightMm, baseUnitH + 2.0);
        }
        double rowH = maxRowH;
        // 模块可单独指定题行间距；-1 表示沿用页面行间距，保持旧项目行为不变
        double rowGap = m.RowGapMm >= 0 ? m.RowGapMm : ctx.S.LineGapMm;

        double colGap = m.ColumnGapMm;
        int maxByWidth = Math.Max(1, (int)Math.Floor((qW + colGap) / (itemW + colGap)));
        int columns = m.QuestionLayout == ChoiceLayout.Vertical
            ? Math.Min(Math.Max(1, m.VerticalColumns), maxByWidth)
            : maxByWidth;

        double y = area.Y;
        if (!TitleDrawn)
        {
            double th = TitleHeight(ctx);
            if (!Fits(y, th + rowH, bottom, force)) { newY = y; return; }
            if (force && th + rowH > bottom - y) rowH = Math.Max(4, bottom - y - th);
            EmitTitle(area, ref y, ctx, cmds);
        }
        if (abW > 0)
        {
            // 广东样例：AB 卷框三行与三行选择题等高（行距 = 行高 + 题行间距）
            double abH = (rowH + rowGap) * 3;
            DrawABVolume(cmds, m, ctx, area.X, y, abW, Math.Min(bottom - y, abH));
        }

        // 竖排：按列优先（column-major）——先向下填满第 1 列（1、2…），再换到右侧第 2 列（3、4…）
        if (m.QuestionLayout == ChoiceLayout.Vertical)
        {
            double gap = rowGap;
            int remaining = m.QuestionCount - Cursor;
            int perColIdeal = (int)Math.Ceiling((double)remaining / columns);
            int rowsMax = Math.Max(1, (int)Math.Floor((bottom - y + gap) / (rowH + gap)));
            int rowsPerCol = Math.Min(perColIdeal, rowsMax);
            int slots = columns * rowsPerCol;
            int n = Math.Min(slots, remaining);
            for (int k = 0; k < n; k++)
            {
                int col = k / rowsPerCol;
                int r = k % rowsPerCol;
                double x = qX + col * (itemW + colGap);
                double yy = y + r * (rowH + gap);
                var labels = m.LabelsFor(Cursor + k);
                if (labels.Length == 0) labels = new[] { "A" };
                EmitQuestion(cmds, m, labels, baseSpec, numW, scale, spec, x, yy, itemW, rowH, Cursor + k, ctx);
            }
            DrawRowSideBlocks(cmds, m, ctx, area.X, area.W, y, rowH * Math.Min(rowsPerCol, 8));
            Cursor += n;
            Done = Cursor >= m.QuestionCount;
            if (!Done) TitleDrawn = false;
            newY = Math.Min(bottom, y + rowsPerCol * (rowH + gap));
            return;
        }

        // 横排：行优先（row-major），每行从左到右排 columns 道题
        int rows = 0;
        while (Cursor < m.QuestionCount)
        {
            double h = rowH;
            if (h > bottom - y)
            {
                if (!force) break;
                h = Math.Max(4, bottom - y);
            }
            int count = Math.Min(columns, m.QuestionCount - Cursor);
            double x = qX;
            for (int c = 0; c < count; c++, Cursor++)
            {
                var labels = m.LabelsFor(Cursor);
                if (labels.Length == 0) labels = new[] { "A" };
                EmitQuestion(cmds, m, labels, baseSpec, numW, scale, spec, x, y, itemW, h, Cursor, ctx);
                x += itemW + colGap;
            }
            DrawRowSideBlocks(cmds, m, ctx, area.X, area.W, y, h);
            y += h + rowGap;
            rows++;
            if (force) break;
        }
        Done = Cursor >= m.QuestionCount;
        if (!Done) TitleDrawn = false;
        newY = y > bottom ? bottom : y;
    }

    /// <summary>广东高考 AB 卷选择区：外框 + 试卷类型 / 试卷A □ / 试卷B □，右侧写「选择题」。</summary>
    private static void DrawABVolume(List<DrawCmd> cmds, ChoiceModule m, LayoutContext ctx,
        double x, double y, double w, double h)
    {
        string color = string.IsNullOrWhiteSpace(m.GroupFrameColor)
            ? m.EffectiveBoxColor(ctx.S) : m.GroupFrameColor;
        double stroke = Math.Max(0.15, ctx.S.BoxStrokeMm);
        double fs = Math.Max(2.5, m.FontSizeMm);
        cmds.Add(DrawCmd.Rect(x, y, w, h, color, "", stroke));
        double rh = h / 3.0;
        cmds.Add(DrawCmd.Text(x + 1, y, w - 2, rh, m.ABVolumeTitle ?? "", fs, ctx.Family,
            color, TextAlign.Center, VAlign.Middle, true));
        for (int i = 0; i < 2; i++)
        {
            double ry = y + rh * (i + 1);
            string label = i == 0 ? m.ABLabelA : m.ABLabelB;
            cmds.Add(DrawCmd.Text(x + 2, ry, w * 0.58, rh, label ?? "", fs, ctx.Family,
                color, TextAlign.Left, VAlign.Middle));
            cmds.Add(DrawCmd.Rect(x + w * 0.66, ry + (rh - 3.2) / 2, 4.2, 3.2, color, "", 0.25));
        }
        // 栏目标题：默认排在框右侧；留白为 0 时（广东 A4 模板）排在框内右侧，不占题目宽度
        if (m.ABRightGapMm <= 0)
            cmds.Add(DrawCmd.Text(x + w * 0.52, y, w * 0.46, h, m.ChoiceColumnTitle ?? "", fs + 0.4,
                ctx.Family, color, TextAlign.Center, VAlign.Middle, true));
        else
            cmds.Add(DrawCmd.Text(x + w + 1, y, 16, h, m.ChoiceColumnTitle ?? "", fs + 0.4,
                ctx.Family, color, TextAlign.Center, VAlign.Middle, true));
    }

    /// <summary>广东高考：每一行选择题左右各一个黑色实心长方形。</summary>
    // 广东 A4 模板：纸边横向识别块只在整组画一次（不是每行都画），用页面绝对毫米坐标
    private static bool _edgeBlocksDrawn;
    public static void ResetEdgeBlocks() => _edgeBlocksDrawn = false;

    private static void DrawRowSideBlocks(List<DrawCmd> cmds, ChoiceModule m, LayoutContext ctx,
        double areaX, double areaW, double y, double h)
    {
        var s = ctx.S;
        // 广东样式：纸边横向识别块（只在首行画一次，绝对坐标，不压在选择题外框上）
        if (s.ShowEdgeBlocks)
        {
            if (_edgeBlocksDrawn) return;
            _edgeBlocksDrawn = true;
            double edgePageW = s.Paper == PaperSize.A3 ? 420.0 : 210.0;
            double ebw = Math.Clamp(s.EdgeBlockWidthMm, 0.5, 20);
            double ebh = Math.Clamp(s.EdgeBlockHeightMm, 0.5, 20);
            double ebi = Math.Max(0, s.EdgeBlockInsetMm);
            double yT = Math.Max(0, s.EdgeBlockTopMm), yB = Math.Max(yT, s.EdgeBlockBottomMm);
            int cnt = Math.Clamp(s.EdgeBlockCount, 1, 40);
            string ec = string.IsNullOrWhiteSpace(m.RowSideBlockColor) ? "#000000" : m.RowSideBlockColor;
            for (int i = 0; i < cnt; i++)
            {
                double cy = cnt == 1 ? (yT + yB) / 2.0 : yT + (yB - yT) * i / (cnt - 1);
                double ey = cy - ebh / 2.0;
                cmds.Add(DrawCmd.Rect(ebi, ey, ebw, ebh, ec, ec, 0));
                cmds.Add(DrawCmd.Rect(edgePageW - ebi - ebw, ey, ebw, ebh, ec, ec, 0));
            }
            return;
        }
        if (!m.ShowRowSideBlocks) return;
        double bw = Math.Clamp(m.RowSideBlockWidthMm, 1, 30);
        double bh = Math.Clamp(m.RowSideBlockHeightMm, 1, 30);
        double gap = Math.Max(0, m.RowSideBlockGapMm);   // 0 = 黑块中心压在整组外框线上，正数向外移
        double framePad = m.ShowGroupFrame ? GroupFramePad : 0;
        double frameX = areaX - framePad;                // FillWrapped 给 Fill 的是内缩后的排版区，外框在更外侧
        double frameW = areaW + framePad * 2;
        double pageW = ctx.S.Paper == PaperSize.A3 ? 420.0 : 210.0;
        double lx = Math.Max(0, frameX - bw / 2.0 - gap);
        double rx = Math.Min(Math.Max(0, pageW - bw), frameX + frameW - bw / 2.0 + gap);
        double by = y + (h - bh) / 2.0;
        string color = string.IsNullOrWhiteSpace(m.RowSideBlockColor)
            ? "#000000" : m.RowSideBlockColor;
        cmds.Add(DrawCmd.Rect(lx, by, bw, bh, color, color, 0));
        cmds.Add(DrawCmd.Rect(rx, by, bw, bh, color, color, 0));
    }

    private static void EmitQuestion(List<DrawCmd> cmds, ChoiceModule m, string[] labels,
        FillStyleSpec baseSpec, double numW, double scale, FillStyleSpec spec,
        double x, double y, double itemW, double h, int index, LayoutContext ctx)
    {
        string fam = ctx.Family, txt = ctx.S.TextColor, box = m.EffectiveBoxColor(ctx.S);
        // 广东高考样式：选择题 [A] 括号与字母单独指定颜色，题号 / 手写线仍用常规颜色
        string optColor = string.IsNullOrWhiteSpace(ctx.S.FillStyle.ChoiceColor)
            ? box : ctx.S.FillStyle.ChoiceColor;
        double fs = m.FontSizeMm * scale, stroke = ctx.S.BoxStrokeMm;
        double x0 = x;
        // 可选的小题框：整道题（题号 + 选项 / 手写线）单独成框，颜色与线型取通用组的「小题框」设置
        if (m.ShowQuestionFrame)
            cmds.Add(DrawCmd.Rect(x, y, itemW, h, m.EffectiveItemFrameColor(ctx.S), "",
                stroke, dashed: m.ItemFramePattern == LinePattern.Dashed));
        // 按本题自己的标签测内部尺寸（baseSpec 未缩放；绘制时统一乘 scale）
        var p = MeasureOne(m, labels, ctx, baseSpec, numW);
        double uh = Math.Max(1, spec.UnitHeight);
        p.UnitH = uh;
        if (p.Stack)
        {
            p.Step = uh + Math.Max(0, m.OptionStackGapMm * scale);
            // 行高不够时先去间距，仍不够等比缩小填涂框（字符自动缩小，不裁切）
            if (p.Step * labels.Length > h)
            {
                p.Step = Math.Max(1.0, h / Math.Max(1, labels.Length));
                p.UnitH = Math.Min(p.UnitH, p.Step);
            }
        }
        else p.Step = 0;

        if (m.ShowNumber)
        {
            double nw = numW * scale;
            // 选项竖排时题号与第一个选项对齐，否则与整块题居中对齐
            double nh = p.Stack ? p.UnitH : h;
            cmds.Add(DrawCmd.Text(x0, y, nw, nh, m.NumberFor(index),
                fs, fam, txt, TextAlign.Left, VAlign.Middle));
            x0 += nw;
        }
        if (m.Display != ChoiceDisplay.Underline)
        {
            // 与考号填涂区共用同一个绘制器：样式各自可选，尺寸由生效规格决定
            if (p.Stack)
            {
                double step = p.Step;
                for (int i = 0; i < labels.Length; i++)
                {
                    double uw = p.BoxW[i] * scale;
                    FillStyleRenderer.Draw(cmds, x0, y + i * step + spec.OffsetYMm, uw, p.UnitH,
                        labels[i], spec, fam, optColor, optColor);
                }
                // 竖排后手写横线画在整列选项的右侧
                x0 += p.MaxBoxW * scale;
            }
            else
            {
                double uy = y + (h - uh) / 2 + spec.OffsetYMm;
                for (int i = 0; i < labels.Length; i++)
                {
                    double uw = p.BoxW[i] * scale;
                    FillStyleRenderer.Draw(cmds, x0, uy, uw, uh, labels[i], spec, fam, optColor, optColor);
                    x0 += uw + m.OptionGapMm * scale;
                }
            }
        }
        if (m.Display != ChoiceDisplay.Bracket)
        {
            double len = m.UnderlineLengthMm * scale;
            double ly = p.Stack ? y + h * 0.5 : y + h * 0.78;
            cmds.Add(DrawCmd.Line(x0, ly, Math.Min(x + itemW, x0 + len), ly, box, stroke));
        }
    }
}

public sealed class BlankFlow : ModuleFlow
{
    public BlankFlow(ModuleBase m) : base(m) { }
    protected override int Total() => ((BlankModule)Module).BlankCount;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (BlankModule)Module;
        double y = area.Y;
        double rowH = m.LineHeightMm * m.LinesPerBlank;
        string fam = ctx.Family, txt = ctx.S.TextColor, box = m.EffectiveBoxColor(ctx.S);
        double stroke = ctx.S.BoxStrokeMm;

        if (!TitleDrawn)
        {
            if (!Fits(y, TitleHeight(ctx) + rowH, bottom, force)) { newY = y; return; }
            EmitTitle(area, ref y, ctx, cmds);
        }
        // cols = 每行小题（题号）数；每题空数可单独设定（BlanksFor），未设定沿用默认值。
        // 默认 cols=1、每题 1 空时 cellW = area.W、gap = 0，绘制结果与旧版逐空实现完全一致。
        int cols = Math.Clamp(m.BlanksPerRow, 1, 12);
        int maxPerQ = 1;
        for (int i = 0; i < Math.Min(cols, m.BlankCount); i++) maxPerQ = Math.Max(maxPerQ, m.BlanksFor(i));
        double gap = (cols > 1 || maxPerQ > 1) ? Math.Max(0, m.BlankGapMm) : 0;
        double CellWidth(int n) => Math.Max(1, (area.W - (n - 1) * gap) / n);
        // 栏太窄时自动收敛每行小题数：旧版每格至少 14mm；多空时每空至少约 14mm
        double minCell = maxPerQ == 1 ? 14 : 12 + maxPerQ * 14 + (maxPerQ - 1) * gap;
        while (cols > 1 && CellWidth(cols) < minCell)
        {
            cols--;
            if (cols == 1 && maxPerQ == 1) gap = 0;
        }
        if (cols == 1 && maxPerQ == 1) gap = 0;
        int lines = Math.Max(1, m.LinesPerBlank);

        for (int guard = 0; Cursor < m.BlankCount; guard++)
        {
            double h = rowH;
            if (h > bottom - y)
            {
                if (!force) break;
                h = Math.Max(4, bottom - y);
            }
            int n = Math.Min(cols, m.BlankCount - Cursor);
            var counts = new int[n];
            int totalBlanks = 0;
            for (int c = 0; c < n; c++)
            {
                counts[c] = m.BlanksFor(Cursor + c);
                totalBlanks += counts[c];
            }
            // 同一行所有空等宽：按各小题空数分配宽度，空数多的小题自动占更宽的区域。
            double innerGap = Math.Max(0, totalBlanks - n) * gap;
            double unitW = Math.Max(1, (area.W - Math.Max(0, n - 1) * gap - innerGap) /
                                       Math.Max(1, totalBlanks));
            double cellX = area.X;
            for (int c = 0; c < n; c++)
            {
                int perQ = counts[c];
                double cellW = Math.Max(1, perQ * unitW + Math.Max(0, perQ - 1) * gap);
                // 一个小题只画一次题号；题号后面横排 perQ 个空，共用这个题号
                string num = $"{m.NumberFor(Cursor + c)}.";
                double nw = m.ShowNumber ? TextMeasurer.Width(num, m.FontSizeMm, fam) + 1.5 : 0;
                if (n > 1) nw = Math.Min(nw, cellW * 0.6);   // 空号不能吃掉整格
                if (m.ShowNumber)
                    cmds.Add(DrawCmd.Text(cellX, y, nw, h, num, m.FontSizeMm, fam, txt,
                        TextAlign.Left, VAlign.Middle));
                double blanksX = cellX + nw;
                double blanksW = Math.Max(1, cellW - nw);
                double slotW = Math.Max(1, (blanksW - (perQ - 1) * gap) / perQ);
                for (int b = 0; b < perQ; b++)
                {
                    double sx = blanksX + b * (slotW + gap);
                    double avail = Math.Max(1, slotW - 1);
                    double lineW = m.BlankWidthMm > 0 ? Math.Min(m.BlankWidthMm, avail) : avail;
                    for (int l = 0; l < lines; l++)
                    {
                        double ly = y + (l + 0.82) * h / lines;
                        cmds.Add(DrawCmd.Line(sx, ly, sx + lineW, ly, box, stroke));
                    }
                    if (m.ShowFrame)
                    {
                        // 旧版单空：外框覆盖题号，保持不变；一题多空：每空各自成框
                        if (perQ == 1)
                            cmds.Add(DrawCmd.Rect(cellX, y, cellW, h, m.EffectiveItemFrameColor(ctx.S), "",
                                stroke * 0.8, dashed: m.ItemFramePattern == LinePattern.Dashed));
                        else
                            cmds.Add(DrawCmd.Rect(sx, y, slotW, h, m.EffectiveItemFrameColor(ctx.S), "",
                                stroke * 0.8, dashed: m.ItemFramePattern == LinePattern.Dashed));
                    }
                }
                cellX += cellW + gap;
            }
            Cursor += n;
            y += h + ctx.S.LineGapMm;
            if (force) break;
        }
        Done = Cursor >= m.BlankCount;
        if (!Done) TitleDrawn = false;
        newY = Math.Min(y, bottom);
    }
}

public sealed class SolutionFlow : ModuleFlow
{
    /// <summary>跨页拆分时，续排部分至少要有的高度；低于它就把整题挪到下一栏 / 下一页。</summary>
    private const double SplitMinPartMm = 14.0;

    /// <summary>正在跨页续排的题目索引（-1 = 没有）。</summary>
    private int _splitQ = -1;
    /// <summary>该题已在前一栏 / 前一页画出的高度。</summary>
    private double _splitDrawn;
    /// <summary>大题级图片只在模块首段画一次，跨栏续排不重复。</summary>
    private bool _bigImagesDrawn;

    public SolutionFlow(ModuleBase m) : base(m) { }
    protected override int Total() => ((SolutionModule)Module).QuestionCount;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (SolutionModule)Module;
        double y = area.Y;
        string fam = ctx.Family, txt = ctx.S.TextColor, box = m.EffectiveBoxColor(ctx.S);
        double stroke = ctx.S.BoxStrokeMm;
        string[] texts = (m.QuestionTexts ?? "").Replace("\r", "").Split('\n');

        // 续排段：不再重复模块标题，只补这一题剩下的部分
        if (_splitQ >= 0)
        {
            double full = m.HeightFor(_splitQ);
            double remain = Math.Max(0, full - _splitDrawn);
            double avail = bottom - y;
            double h = Math.Min(remain, avail);
            if (h < 8)
            {
                // 续排剩余不足 8mm：这段尾巴不值得单独占一栏（画出来既看不见又会被布局引擎
                // 判成「无进展」，导致整栏留白、整个模块被丢弃、后续模块被推到下一栏）。
                // 放弃尾巴并把本题记为完成；Done 必须同步更新，布局引擎才会正常出队并
                // 继续用后面的模块填满这一栏，而不是报警告后换栏。
                _splitQ = -1; _splitDrawn = 0;
                Cursor = Math.Min(Cursor + 1, m.QuestionCount);
                Done = Cursor >= m.QuestionCount;
                newY = y;
                return;
            }
            DrawUnit(area, ctx, cmds, m, _splitQ, y, h, cont: true, texts, fam, txt, box, stroke);
            y += h;
            if (remain - h > 0.5)
            {
                // 一栏仍装不完这一题：本栏到此为止，换栏 / 换面继续这道题
                _splitDrawn += h;
                Done = false;
                TitleDrawn = true;
                newY = Math.Min(y, bottom);
                return;
            }
            // 这一题已在本栏收尾。必须继续往下排后面的题目：
            // 若在这里 return，布局引擎会认为本模块尚未完成而结束本栏，
            // 后续题目被推到下一栏，续排段下方留下大片空白，出现「衔接不上」的断层。
            _splitQ = -1; _splitDrawn = 0; Cursor++;
            TitleDrawn = true;                     // 续排段不重复模块标题
            y += Math.Max(0, ctx.S.LineGapMm);     // 与下一题之间保留正常题间距
        }

        if (!TitleDrawn)
        {
            // 允许单题跨页时，标题后面只要能放下续排的最小高度就可以开始，不必等整题放得下
            double need = TitleHeight(ctx) +
                (m.AllowQuestionSplit ? SplitMinPartMm : m.HeightFor(Cursor));
            if (!Fits(y, need, bottom, force)) { newY = y; return; }
            EmitTitle(area, ref y, ctx, cmds);
        }
        // 大题级图片（QuestionIndex = -1）：以模块首段标题以下的区域为活动范围，
        // 只在第一栏画一次；续排段不重复，避免跨页出现多份。
        if (!_bigImagesDrawn && Cursor == 0 && _splitQ < 0 && bottom - y >= 4)
        {
            var bigBox = new RectMm(area.X, y, area.W, bottom - y);
            DrawImagesIn(m.Images?.Where(p => p != null && p.QuestionIndex < 0),
                bigBox, ctx, cmds, m, -1, "大题图片");
            _bigImagesDrawn = true;
        }
        for (; Cursor < m.QuestionCount; Cursor++)
        {
            double h = m.HeightFor(Cursor);
            double avail = bottom - y;
            if (h > avail + 0.001)
            {
                if (force)
                {
                    h = Math.Max(8, avail);
                }
                else if (m.AllowQuestionSplit && avail >= SplitMinPartMm)
                {
                    // 单题跨页：本栏先画能放下的部分，余下部分到下一栏 / 下一页以「N题续」继续
                    double tail = h - avail;
                    if (tail < 8)
                    {
                        // 拆完后下一栏只剩不到 8mm 的尾巴，不值得再开一栏画「N题续」：
                        // 那段会因高度过小被判「无进展」，整栏留白、后续内容被推到右边栏。
                        // 本栏直接把题框画到栏底收尾（视觉上只差 <8mm）。
                        DrawUnit(area, ctx, cmds, m, Cursor, y, avail, cont: false, texts, fam, txt, box, stroke);
                        Cursor++;
                        Done = Cursor >= m.QuestionCount;
                        if (!Done) TitleDrawn = false;
                        newY = Math.Min(y + avail + ctx.S.LineGapMm, bottom);
                        return;
                    }
                    DrawUnit(area, ctx, cmds, m, Cursor, y, avail, cont: false, texts, fam, txt, box, stroke);
                    _splitQ = Cursor;
                    _splitDrawn = avail;
                    Done = false;
                    TitleDrawn = false;      // 下一段重新画模块标题（带（续））
                    newY = bottom;
                    return;
                }
                else break;
            }
            DrawUnit(area, ctx, cmds, m, Cursor, y, h, cont: false, texts, fam, txt, box, stroke);
            y += h + ctx.S.LineGapMm;
            if (force) { Cursor++; break; }
        }
        Done = Cursor >= m.QuestionCount;
        if (!Done) TitleDrawn = false;
        newY = Math.Min(y, bottom);
    }

    /// <summary>
    /// 在指定答题区域内画插入的图片。图片坐标相对区域左上角，超出部分收敛到区域内；
    /// 顺便收集可拖动区域，拖动手柄的活动范围就是此区域。
    /// </summary>
    private static void DrawImagesIn(IEnumerable<SolutionImage> images, RectMm box,
        LayoutContext ctx, List<DrawCmd> cmds, SolutionModule m, int idx, string label)
    {
        if (images == null || box.W < 4 || box.H < 4) return;
        foreach (var pic in images)
        {
            if (string.IsNullOrWhiteSpace(pic.ImagePath)) continue;
            string path = ctx.Project.ResolveImagePath(pic.ImagePath);
            if (!File.Exists(path)) continue;

            double w = pic.WidthMm > 0 ? pic.WidthMm : 30;
            double h = pic.HeightMm > 0 ? pic.HeightMm : 18;
            if (ImageUtil.TrySize(path, out double pw, out double ph))
            {
                if (pic.WidthMm <= 0 && pic.HeightMm > 0) w = h * pw / ph;
                else if (pic.HeightMm <= 0) h = w * ph / pw;
            }
            w = Math.Clamp(w, 4, box.W);
            h = Math.Clamp(h, 4, box.H);
            double x = box.X + Math.Clamp(pic.Xmm, 0, Math.Max(0, box.W - w));
            double y = box.Y + Math.Clamp(pic.Ymm, 0, Math.Max(0, box.H - h));
            cmds.Add(DrawCmd.Image(x, y, w, h, path));
            if (ctx.CollectRegions)
                ctx.Regions.Add(new ModuleRegion
                {
                    Kind = ModuleRegionKind.SolutionImage,
                    ModuleId = m.Id, Module = m, ImageId = pic.Id,
                    Label = label, PageIndex = ctx.PageIndex, Column = ctx.Column,
                    Bounds = new RectMm(x, y, w, h), Container = box,
                    ItemIndex = idx,
                    MinWidthMm = 4, MaxWidthMm = Math.Max(4, box.W),
                    MinHeightMm = 4, MaxHeightMm = Math.Max(4, box.H),
                    CanResizeHeight = true
                });
        }
    }

    /// <summary>画一道题（或它的一段）：外框 + 题号/分数/题干 + 引导线 + 可拖拽区域。</summary>
    private void DrawUnit(RectMm area, LayoutContext ctx, List<DrawCmd> cmds, SolutionModule m,
        int idx, double y, double h, bool cont, string[] texts,
        string fam, string txt, string box, double stroke)
    {
        if (m.ShowFrame)
            cmds.Add(DrawCmd.Rect(area.X, y, area.W, h, m.EffectiveItemFrameColor(ctx.S), "",
                stroke, dashed: m.ItemFramePattern == LinePattern.Dashed));

        double pad = 2.5;
        double headH = Math.Max(m.FontSizeMm * 1.9, m.FontSizeMm * 1.35);
        // 续排段用「17题续」标注，正常段用「17.」
        string head = cont ? $"{m.NumberFor(idx)}题续" : $"{m.NumberFor(idx)}.";
        string body = !cont && idx < texts.Length ? texts[idx] : "";
        string score = cont ? "" : m.ScoreTextFor(idx);   // 只有第一段显示分数
        double numW = TextMeasurer.Width(head, m.FontSizeMm, fam) + 1.5;
        double scoreW = string.IsNullOrEmpty(score) ? 0
            : TextMeasurer.Width(score, m.EffectiveScoreFontSizeMm, fam) + 1.2;
        cmds.Add(DrawCmd.Text(area.X + pad, y, numW, headH, head,
            m.FontSizeMm, fam, txt, TextAlign.Left, VAlign.Middle, true));
        if (scoreW > 0)
            cmds.Add(DrawCmd.Text(area.X + pad + numW, y, scoreW, headH, score,
                m.EffectiveScoreFontSizeMm, fam,
                string.IsNullOrWhiteSpace(m.ScoreColor) ? txt : m.ScoreColor,
                TextAlign.Left, VAlign.Middle));
        if (!string.IsNullOrWhiteSpace(body))
        {
            double bx = area.X + pad + numW + scoreW;
            double bw = Math.Max(1, area.W - numW - scoreW - pad * 2);
            cmds.Add(DrawCmd.Text(bx, y, bw, headH, body,
                m.FontSizeMm, fam, txt, TextAlign.Left, VAlign.Middle));
        }

        // 首行横线从「题号 + 分数」之后开始：题号与分数都占行首，横线不压在分数下面。
        // 未开启分数时 scoreW = 0，起点仍是题号右侧；续排段一律通栏。
        double hw = numW + scoreW;

        // 框内自定义内容（仅首段渲染）：题号行下方、引导线上方。
        // 换行完全由用户输入决定（不按框宽自动折行）；过长时只缩小字号，保证不裁字也不越框。
        double lineTop = y + headH;
        if (!cont)
        {
            string boxBody = m.BoxTextFor(idx);
            if (!string.IsNullOrWhiteSpace(boxBody))
            {
                string[] userLines = boxBody.Split('\n');
                double cw = Math.Max(1, area.W - pad * 2);
                double fs = m.FontSizeMm;
                double widest = userLines.Max(l => TextMeasurer.Width(l, fs, fam));
                if (widest > cw && widest > 0)
                {
                    double fitted = fs * cw / widest * 0.99;
                    if (fitted < 1.2)
                        ctx.Warn($"第 {m.NumberFor(idx)} 题框内文字过长，已缩到最小字号；请在框内手动换行以避免溢出。");
                    fs = Math.Max(0.6, fitted);
                }
                double lh = fs * 1.35;
                double avail = Math.Max(2, (y + h) - lineTop - 3.0);   // 至少给引导线留 3mm
                double cH = Math.Min(userLines.Length * lh, avail);
                cmds.Add(DrawCmd.Text(area.X + pad, lineTop + 1.0, cw, cH,
                    boxBody, fs, fam, txt, TextAlign.Left, VAlign.Top, wrap: false));
                lineTop = lineTop + 1.0 + cH + 2.0;
            }
        }

        if (m.ShowGuideLines)
        {
            string gl = string.IsNullOrWhiteSpace(m.GuideLineColor) ? box : m.GuideLineColor;
            double gs = m.GuideLineStrokeMm > 0 ? m.GuideLineStrokeMm : stroke * 0.6;
            bool gd = m.GuideLinePattern == LinePattern.Dashed;

            // lineTop 已考虑框内自定义内容占用的高度
            double gap = Math.Max(2.0, m.GuideGapMm);
            double x0 = area.X + pad, x1 = area.X + area.W - pad;
            double bottomLimit = y + h - Math.Max(2.0, gs);
            bool withNumber = m.GuideLineWithNumber && !cont;   // 续排段没有题号可对齐，全部通栏
            int count;
            double firstY, step;
            if (withNumber)
            {
                firstY = lineTop + 0.6;
                double avail = Math.Max(0, bottomLimit - firstY);
                if (m.GuideLineCount > 0)
                    count = Math.Min(m.GuideLineCount, Math.Max(2, (int)Math.Floor(avail / 3.0) + 1));
                else
                    count = Math.Max(2, (int)Math.Round(avail / gap) + 1);
                step = count > 1 ? avail / (count - 1) : 0;
                if (avail < 3.0) count = 0;
            }
            else
            {
                double span = Math.Max(0, (y + h) - lineTop);
                if (m.GuideLineCount > 0)
                {
                    count = Math.Min(m.GuideLineCount, Math.Max(1, (int)Math.Floor(span / 3.0)));
                    step = span / (count + 1);
                    firstY = lineTop + step;
                }
                else
                {
                    double minMargin = Math.Min(gap * 0.45, span * 0.25);
                    double usable = Math.Max(0, span - 2 * minMargin);
                    count = Math.Max(1, (int)Math.Floor(usable / gap) + 1);
                    step = gap;
                    firstY = lineTop + (span - (count - 1) * step) / 2;
                }
                if (span < 3.0) count = 0;
            }
            for (int i = 0; i < count; i++)
            {
                double gy = firstY + i * step;
                double indent = Math.Min(hw, (x1 - x0) * 0.6);
                double sx = (withNumber && i == 0) ? Math.Min(x1 - 2, x0 + indent) : x0;
                cmds.Add(DrawCmd.Line(sx, gy, x1, gy, gl, gs, gd));
            }
        }

        // 插入本小题的图片（仅首段绘制；续排段不重复出现），活动范围就是本题答题框。
        if (!cont)
            DrawImagesIn(m.Images?.Where(p => p != null && p.QuestionIndex == idx),
                new RectMm(area.X, y, area.W, h), ctx, cmds, m, idx,
                $"第 {m.NumberFor(idx)} 题答题框内图片");

        // 每道题的答题区都是可直接在预览页点选、拖高度的区域（整组区域另由 FillWrapped 收集）
        if (ctx.CollectRegions)
            ctx.Regions.Add(new ModuleRegion
            {
                Kind = ModuleRegionKind.SolutionQuestion,
                ModuleId = m.Id, Module = m,
                Label = cont ? $"第 {m.NumberFor(idx)} 题答题区（续）" : $"第 {m.NumberFor(idx)} 题答题区",
                PageIndex = ctx.PageIndex, Column = ctx.Column,
                Bounds = new RectMm(area.X, y, area.W, h),
                BaseWidthMm = area.W, ContentX = area.X,
                MinWidthMm = Math.Max(2, area.W * 0.2), MaxWidthMm = area.W,
                MinHeightMm = 8, MaxHeightMm = 300,
                ItemIndex = idx, IsFirstSegment = !cont, CanResizeHeight = !cont
            });
    }
}

public sealed class InfoFlow : ModuleFlow
{
    public InfoFlow(ModuleBase m) : base(m) { }
    protected override int Total() => 1;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (StudentInfoModule)Module;
        double y = area.Y;
        double h = StudentInfoRenderer.Measure(m, area.W, ctx);
        if (!TitleDrawn)
        {
            if (!Fits(y, TitleHeight(ctx) + h, bottom, force)) { newY = y; return; }
            EmitTitle(area, ref y, ctx, cmds);
        }
        if (Cursor < 1)
        {
            double real = Math.Min(h, Math.Max(10, bottom - y));
            StudentInfoRenderer.Build(m, new RectMm(area.X, y, area.W, real), ctx, cmds);
            Cursor = 1;
            y += real + ctx.S.LineGapMm;
        }
        Done = true;
        newY = Math.Min(y, bottom);
    }
}

public sealed class CustomFlow : ModuleFlow
{
    public CustomFlow(ModuleBase m) : base(m) { }
    protected override int Total() => 1;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (CustomModule)Module;
        double y = area.Y;
        string txt = ctx.S.TextColor, box = m.EffectiveBoxColor(ctx.S);
        if (!TitleDrawn)
        {
            if (!Fits(y, TitleHeight(ctx) + m.HeightMm, bottom, force)) { newY = y; return; }
            EmitTitle(area, ref y, ctx, cmds);
        }
        if (Cursor < 1)
        {
            double h = Math.Min(m.HeightMm, Math.Max(8, bottom - y));
            if (m.ShowFrame) cmds.Add(DrawCmd.Rect(area.X, y, area.W, h, box, "", ctx.S.BoxStrokeMm,
                dashed: m.ItemFramePattern == LinePattern.Dashed));
            cmds.Add(DrawCmd.Text(area.X + m.PaddingMm, y + m.PaddingMm,
                Math.Max(1, area.W - m.PaddingMm * 2), Math.Max(1, h - m.PaddingMm * 2),
                m.Text, m.FontSizeMm, ctx.Family, txt, m.Align, VAlign.Top, wrap: true));
            Cursor = 1;
            y += h + ctx.S.LineGapMm;
        }
        Done = true;
        newY = Math.Min(y, bottom);
    }
}

/// <summary>作文答题区：语文方格稿纸（每行独立成框、行间留空）/ 英语等距实线横线，行数多时自动跨栏跨面续排。</summary>
public sealed class EssayFlow : ModuleFlow
{
    public EssayFlow(ModuleBase m) : base(m) { }
    protected override int Total() => ((EssayModule)Module).Rows;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (EssayModule)Module;
        double y = area.Y;
        string line = string.IsNullOrWhiteSpace(m.GridLineColor)
            ? m.EffectiveBoxColor(ctx.S) : m.GridLineColor;
        string markColor = string.IsNullOrWhiteSpace(m.WordMarkColor)
            ? ctx.S.TextColor : m.WordMarkColor;
        double stroke = m.GridLineStrokeMm;
        // 只有两种稿纸：语文方格 / 英语实线横线。旧项目的 FourLine 已在加载时迁移，这里兜底按横线处理
        bool squares = m.GridMode == EssayGridMode.Squares;
        int cols = Math.Max(1, m.Columns);
        int perMark = Math.Max(1, m.WordsPerMark);
        // 字数刻度写在「当前行下方的行间隔」里：间隔至少要放得下刻度文字（字号 ×1.35 行高 + 余量），
        // 否则数字会被上下裁切或压到相邻行的格子。关闭刻度时用户填多少就是多少（0 = 行紧贴）。
        double rowGap = Math.Max(0, m.RowGapMm);
        if (squares && m.ShowWordMarks)
            rowGap = Math.Max(rowGap, m.WordMarkSizeMm * 1.35 + 0.4);

        // 刻度文字宽度按「最大累计字数」的位数估宽（1000 字也要完整显示，不能被截断）。
        // 不再为刻度预留右侧独立竖列：格子可以用满整栏，刻度放在该行下方间隔带的右端。
        int maxWords = Math.Max(1, m.Rows * cols);
        string markProbe = new string('0', Math.Max(3, maxWords.ToString().Length));
        double markW = m.ShowWordMarks && squares
            ? Math.Max(6, TextMeasurer.Width(markProbe, m.WordMarkSizeMm, ctx.Family) + 1.5)
            : 0;
        double maxGridW = Math.Max(1, area.W - 0.5);
        double cell = squares
            ? Math.Max(1, Math.Min(Math.Max(2, m.CellSizeMm), maxGridW / cols))
            : Math.Max(3, m.CellSizeMm);
        double gridW = squares ? cols * cell : area.W;
        double rowH = cell;
        // 行间隔：语文格纸每行之间留空白；英语横线模式下即相邻两条实线的额外间距
        double step = rowH + rowGap;

        if (!TitleDrawn)
        {
            // 续排页（第 2 面、下一栏）不画任何标题 / 标识：作文区只在最开始出现一次标题
            if (Cursor == 0)
            {
                if (!Fits(y, TitleHeight(ctx) + step, bottom, force)) { newY = y; return; }
                double h = TitleHeight(ctx);
                if (h > 0)
                {
                    cmds.Add(DrawCmd.Text(area.X, y, area.W, h, Module.Title,
                        Module.TitleSizeMm, ctx.Family, ctx.S.TextColor,
                        TextAlign.Left, VAlign.Middle, true));
                    y += h + ctx.S.LineGapMm;
                }
            }
            TitleDrawn = true;
        }

        double firstY = y;
        int drawn = 0;
        // 英语作文：段落顶部一条实线，之后每行补一条等距实线，全部为实线（没有虚线 / 四线三格）
        if (!squares)
            cmds.Add(DrawCmd.Line(area.X, firstY, area.X + area.W, firstY, line, stroke));

        while (Cursor < m.Rows)
        {
            double ry = y;
            // 行间隔里要放字数刻度，整行（格子 + 间隔）必须一起放得下，刻度才不会画到区域外
            if (!Fits(ry, step, bottom, force)) break;
            double h = Math.Min(rowH, Math.Max(1, bottom - ry));

            if (squares)
            {
                // 每行各自成封闭框：上下横线 + 本行独立竖线；行与行之间不共用线，中间留 RowGapMm 空白
                cmds.Add(DrawCmd.Line(area.X, ry, area.X + gridW, ry, line, stroke));
                cmds.Add(DrawCmd.Line(area.X, ry + h, area.X + gridW, ry + h, line, stroke));
                for (int c = 0; c <= cols; c++)
                {
                    double vx = area.X + c * cell;
                    cmds.Add(DrawCmd.Line(vx, ry, vx, ry + h, line, stroke));
                }
                if (m.ShowWordMarks)
                {
                    int words = (Cursor + 1) * cols;
                    if (words % perMark == 0)
                    {
                        // 刻度放在「当前行下方的行间隔」里：从本行底线开始，占满整条间隔带，
                        // 横向右对齐贴着格子区右端，不再另占格子右侧的竖列。
                        double gapH = Math.Min(rowGap, Math.Max(0, bottom - (ry + h)));
                        double boxW = Math.Min(markW, Math.Max(1, gridW - 1));
                        if (gapH >= m.WordMarkSizeMm * 1.35 && ry + h + gapH <= bottom + 0.001)
                            cmds.Add(DrawCmd.Text(area.X + gridW - boxW - 0.5, ry + h,
                                boxW, gapH, words.ToString(),
                                m.WordMarkSizeMm, ctx.Family, markColor,
                                TextAlign.Right, VAlign.Middle));
                    }
                }
            }
            else
            {
                cmds.Add(DrawCmd.Line(area.X, Math.Min(bottom, ry + step),
                    area.X + area.W, Math.Min(bottom, ry + step), line, stroke));
            }

            Cursor++;
            drawn++;
            y += step;
            if (force) break;
        }

        Done = Cursor >= m.Rows;
        if (!Done) TitleDrawn = false;
        newY = Math.Min(y, bottom);
    }
}

/// <summary>非作答区：背景色矩形 + 可选边框（实线 / 虚线）+ 可选斜线阴影 + 文字。</summary>
public sealed class NonAnswerFlow : ModuleFlow
{
    public NonAnswerFlow(ModuleBase m) : base(m) { }
    protected override int Total() => 1;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (NonAnswerModule)Module;
        double y = area.Y;
        if (!TitleDrawn)
        {
            if (!Fits(y, TitleHeight(ctx) + m.HeightMm, bottom, force)) { newY = y; return; }
            EmitTitle(area, ref y, ctx, cmds);
        }
        if (Cursor < 1)
        {
            double h = Math.Min(m.HeightMm, Math.Max(8, bottom - y));
            // 旧的顺序排版模式（仅用于旧项目定位探测）：与固定禁排区共用同一套绘制
            NonAnswerRenderer.Draw(cmds, new RectMm(area.X, y, area.W, h), m, ctx);
            Cursor = 1;
            y += h + ctx.S.LineGapMm;
        }
        Done = true;
        newY = Math.Min(y, bottom);
    }

    /// <summary>在矩形内画 45° 平行斜线（y = x + c），端点按矩形四边裁剪，绝不画出区域。</summary>
    public static void AddHatch(List<DrawCmd> cmds, double X, double Y,
        double W, double H, string color, double gap, double stroke)
    {
        double cMin = Y - (X + W), cMax = Y + H - X;
        for (double c = cMin + gap; c < cMax - 0.001; c += gap)
        {
            double x1 = X, y1 = X + c;
            if (y1 < Y) { y1 = Y; x1 = Y - c; }
            double x2 = X + W, y2 = X + W + c;
            if (y2 > Y + H) { y2 = Y + H; x2 = Y + H - c; }
            if (x1 <= x2 && x1 >= X - 0.01 && x2 <= X + W + 0.01 &&
                y1 >= Y - 0.01 && y2 <= Y + H + 0.01)
                cmds.Add(DrawCmd.Line(x1, y1, x2, y2, color, stroke));
        }
    }
}

/// <summary>
/// 固定禁排区的绘制：按「整面纸张」的绝对毫米矩形画一块背景 / 边框 / 文字，
/// 与顺序排版模式共用同一套外观，保证切换前后样式一致。
/// </summary>
public static class NonAnswerRenderer
{
    public static void Draw(List<DrawCmd> cmds, RectMm rect, NonAnswerModule m, LayoutContext ctx)
    {
        string border = string.IsNullOrWhiteSpace(m.BorderColor)
            ? m.EffectiveBoxColor(ctx.S) : m.BorderColor;
        string text = string.IsNullOrWhiteSpace(m.TextColor) ? ctx.S.TextColor : m.TextColor;
        string fill = string.IsNullOrWhiteSpace(m.BackgroundColor) ? "" : m.BackgroundColor;
        bool showBorder = m.BorderStyle != BorderPattern.None && m.BorderStrokeMm > 0;

        // 背景与边框是同一个矩形：无边框时把描边设空，仅保留填充
        if (!string.IsNullOrWhiteSpace(fill) || showBorder)
            cmds.Add(DrawCmd.Rect(rect.X, rect.Y, rect.W, rect.H,
                showBorder ? border : "", fill,
                showBorder ? m.BorderStrokeMm : 0,
                dashed: showBorder && m.BorderStyle == BorderPattern.Dashed));
        if (m.Hatch)
            NonAnswerFlow.AddHatch(cmds, rect.X, rect.Y, rect.W, rect.H, border,
                Math.Max(2, m.HatchGapMm), Math.Max(0.08, m.BorderStrokeMm * 0.7));

        double pad = m.PaddingMm;
        cmds.Add(DrawCmd.Text(rect.X + pad, rect.Y + pad,
            Math.Max(1, rect.W - pad * 2), Math.Max(1, rect.H - pad * 2),
            m.Text, m.FontSizeMm, ctx.Family, text,
            m.Align, m.TextVAlign, wrap: true));

        // 中央实心方块（智学网样式的灰色禁排条中间的黑色块），画在文字之上
        if (m.ShowCenterBlock)
        {
            double cbw = Math.Min(rect.W, Math.Max(1, m.CenterBlockWidthMm));
            double cbh = Math.Min(rect.H, Math.Max(1, m.CenterBlockHeightMm));
            string cbc = string.IsNullOrWhiteSpace(m.CenterBlockColor) ? text : m.CenterBlockColor;
            cmds.Add(DrawCmd.Rect(rect.X + (rect.W - cbw) / 2.0, rect.Y + (rect.H - cbh) / 2.0,
                cbw, cbh, cbc, cbc, 0));
        }
    }
}

public static class ImageUtil
{
    public static bool TrySize(string path, out double pxW, out double pxH)
    {
        pxW = pxH = 0;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(Path.GetFullPath(path));
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            pxW = bi.PixelWidth; pxH = bi.PixelHeight;
            return pxW > 0 && pxH > 0;
        }
        catch { return false; }
    }
}

public sealed class ImageFlow : ModuleFlow
{
    public ImageFlow(ModuleBase m) : base(m) { }
    protected override int Total() => 1;

    public override void Fill(RectMm area, double bottom, bool force,
        LayoutContext ctx, List<DrawCmd> cmds, out double newY)
    {
        var m = (ImageModule)Module;
        double y = area.Y;
        string path = ctx.Project.ResolveImagePath(m.ImagePath);
        bool ok = ImageUtil.TrySize(path, out double pw, out double ph);
        double w = area.W * Math.Clamp(m.WidthPercent, 5, 100) / 100.0;
        double h = ok ? w * ph / pw : 18;
        double captionH = string.IsNullOrWhiteSpace(m.Caption) ? 0 : m.CaptionSizeMm * 1.7;
        double total = h + captionH;
        if (!TitleDrawn)
        {
            if (!Fits(y, TitleHeight(ctx) + total, bottom, force)) { newY = y; return; }
            EmitTitle(area, ref y, ctx, cmds);
        }
        if (Cursor < 1)
        {
            double real = Math.Min(total, Math.Max(8, bottom - y));
            double realImgH = Math.Max(2, real - captionH);
            double x = m.Align switch
            {
                ImageAlign.Center => area.X + (area.W - w) / 2,
                ImageAlign.Right => area.X + area.W - w,
                _ => area.X
            };
            if (ok)
                cmds.Add(DrawCmd.Image(x, y, w, realImgH, path));
            else
            {
                cmds.Add(DrawCmd.Rect(x, y, w, realImgH, m.EffectiveBoxColor(ctx.S), "",
                    ctx.S.BoxStrokeMm, dashed: true));
                cmds.Add(DrawCmd.Text(x, y, w, realImgH, "（未选择图片 / 图片文件缺失）",
                    m.CaptionSizeMm, ctx.Family, ctx.S.TextColor, TextAlign.Center, VAlign.Middle));
            }
            if (captionH > 0)
                cmds.Add(DrawCmd.Text(x, y + realImgH, w, captionH, m.Caption,
                    m.CaptionSizeMm, ctx.Family, ctx.S.TextColor, TextAlign.Center, VAlign.Middle));
            Cursor = 1;
            y += real + ctx.S.LineGapMm;
        }
        Done = true;
        newY = Math.Min(y, bottom);
    }
}
