using AnswerSheetStudio.Models;

namespace AnswerSheetStudio.Layout;

/// <summary>
/// 考生信息栏：上排「字段 + 条形码区」，下排「准考证号填涂区」（标题行 + 手写行 + 10×N 网格），
/// 末尾是注意事项。自动页首和独立模块共用。
/// 仅涂考号区且网格右置时，注意事项改放到左侧字段区正下方，与右侧网格共享高度以节约版面。
/// </summary>
public static class StudentInfoRenderer
{
    private const double Pad = 2.5;
    private const int GridRows = 10;

    public static string[] Fields(StudentInfoModule m) =>
        (m.FieldLabels ?? "").Split(new[] { ',', '，', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                             .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();

    private static bool HasBarcode(StudentInfoModule m) =>
        m.Mode is InfoBarMode.BarcodeOnly or InfoBarMode.Both;

    private static bool HasGrid(StudentInfoModule m) =>
        m.Mode is InfoBarMode.CandidateNoOnly or InfoBarMode.Both;

    /// <summary>只涂考号时（无条形码），考号网格移到字段区右侧并排。</summary>
    private static bool SideBySide(StudentInfoModule m) =>
        m.Mode == InfoBarMode.CandidateNoOnly && m.CandidateSideBySide && HasGrid(m);

    private static bool HasNotice(StudentInfoModule m) =>
        m.ShowNotice && !string.IsNullOrWhiteSpace(m.NoticeText);

    /// <summary>手写字段每行个数：用户可设（默认 2）；栏太窄时收敛，保证每列至少约 18mm。</summary>
    private static int FieldColumns(StudentInfoModule m, double width, LayoutContext ctx)
    {
        int want = Math.Clamp(m.FieldColumnsPerRow, 1, 6);
        int fit = Math.Max(1, (int)(width / 18));
        int cols = Math.Min(want, fit);
        if (cols != want)
            ctx.Warn($"「每行字段数」设定 {want} 个，当前宽度最多容纳 {cols} 个，已自动收敛。");
        return cols;
    }

    /// <summary>按每行字段数换算总行数；Measure / Build 共用，保证高度与绘制一致。</summary>
    private static int FieldRows(int count, int cols) => Math.Max(1, (count + cols - 1) / cols);

    /// <summary>并排时把注意事项并入左侧列，与右侧考号网格共享高度，不再在整幅底部独占一行。</summary>
    private static bool TuckNotice(StudentInfoModule m, bool side) =>
        side && m.NoticeUnderFieldsWhenSide && HasNotice(m);

    /// <summary>并排时左侧列宽度；与 Build 里的 leftW 保持一致。</summary>
    private static double SideLeftWidth(double innerW, GridMetrics gm) =>
        Math.Max(20, innerW - (gm == null ? 0 : gm.Width) - 3);

    // ---- 智学网固定版式：外观常量写死，用户只能改文字内容与考号区形式 ----
    private const double ZxFieldH = 9.0;
    private const double ZxNoticeFs = 4.0;
    private const double ZxNoticeTitleH = 6.0;
    private const double ZxNoticeLineH = 5.6;
    private const double ZxLegendH = 10.0;
    private const double ZxGap = 3.0;

    private sealed class ZhixueLayout
    {
        public double InnerW, LeftW, RightW, FieldsH, NoticeH, Height;
        public int Cols;
        public bool Barcode;
        public GridMetrics Gm;
        // 条形码模式：粘贴框在右方区域内水平居中；图例框排在粘贴框下方
        public double BarcodeXRel, BarcodeW, BarcodeH, LegendYRel;
    }

    /// <summary>
    /// 智学网固定版式尺寸：左侧「手写字段 + 注意事项框」固定；右侧考号区按考号填写方式
    /// 切换为填涂网格或条形码粘贴框。图例框在填涂模式下位于左栏底部，条形码模式下位于粘贴框下方。
    /// </summary>
    private static ZhixueLayout ZhixueLayoutOf(StudentInfoModule m, double width, LayoutContext ctx)
    {
        double innerW = Math.Max(10, width - Pad * 2);
        double gridW = Math.Clamp(innerW * 0.42, Math.Min(20, innerW * 0.3), Math.Max(20, innerW * 0.6));
        double leftW = innerW - gridW - 4;
        if (leftW < 20) { leftW = Math.Min(20, innerW * 0.5); gridW = Math.Max(10, innerW - leftW - 4); }
        double rightW = gridW;

        int cols = FieldColumns(m, leftW, ctx);
        int rows = FieldRows(Fields(m).Length, cols);
        double fieldsH = rows * ZxFieldH;
        int noticeLines = TextMeasurer.WrappedLines(m.NoticeText ?? "", ZxNoticeFs, ctx.Family,
            Math.Max(10, leftW - 6));
        double noticeH = ZxNoticeTitleH + noticeLines * ZxNoticeLineH + 3.0;

        var z = new ZhixueLayout
        {
            InnerW = innerW, LeftW = leftW, RightW = rightW,
            Cols = cols, FieldsH = fieldsH, NoticeH = noticeH,
            Barcode = m.ZhixueMode == ZhixueInputMode.Barcode
        };

        if (z.Barcode)
        {
            // 条形码粘贴框：只画外框 + 提示文字，不生成图片；尺寸可设，超过右方区域时收敛并居中
            double bw = Math.Clamp(m.BarcodeWidthMm, 10, Math.Max(20, rightW - 2));
            double bh = Math.Clamp(m.BarcodeHeightMm, 8, 250);
            if (m.BarcodeWidthMm > rightW - 2)
                ctx.Warn($"「条形码粘贴框」设定宽 {m.BarcodeWidthMm:0.0}mm 超过右方区域，已收敛为 {bw:0.0}mm。");
            z.BarcodeXRel = (rightW - bw) / 2;
            z.BarcodeW = bw;
            z.BarcodeH = bh;
            z.LegendYRel = bh + ZxGap;
            z.Height = Pad * 2 + Math.Max(fieldsH + ZxGap + noticeH, z.LegendYRel + ZxLegendH);
        }
        else
        {
            int digits = Math.Clamp(m.CandidateDigits, 1, 20);
            double titleH = 9.0, handH = 8.0, rowH = 5.4;
            double gridH = titleH + handH + GridRows * rowH;
            // 其余外观固定，但考号填涂样式与尺寸（括号臂长 / 间距 / 框宽高 / 字号 / 线宽）可设置
            var spec = FillStyleSpec.ForCandidate(ctx.S, m);
            double colW = rightW / digits;
            double maxW = Math.Max(2, colW - 0.8), maxH = Math.Max(1, rowH - 0.4);
            double w0 = Math.Max(0.1, spec.UnitWidth("0", ctx.Family));
            double h0 = Math.Max(0.1, spec.UnitHeight);
            double k = Math.Min(1, Math.Min(maxW / w0, maxH / h0));
            if (k < 1) spec = spec.Scaled(k);
            z.Gm = new GridMetrics
            {
                Width = rightW, Height = gridH, MinWidth = 20, MaxWidth = innerW,
                TitleH = titleH, HandH = handH, RowH = rowH,
                TitleFs = 5.0, Stroke = spec.StrokeMm,
                UnitW = Math.Min(spec.UnitWidth("0", ctx.Family), maxW),
                UnitH = Math.Min(spec.UnitHeight, maxH), OffsetY = spec.OffsetYMm,
                Spec = spec, Digits = digits, Lines = true
            };
            z.LegendYRel = fieldsH + ZxGap + noticeH + ZxGap;
            z.Height = Pad * 2 + Math.Max(z.LegendYRel + ZxLegendH, gridH);
        }
        return z;
    }

    /// <summary>正确填涂 / 缺考标记图例：位置随考号填写方式变化，内部样式固定。</summary>
    private static void DrawZhixueLegend(StudentInfoModule m, double x, double y, double w,
        string fam, string txt, string box, double stroke, List<DrawCmd> cmds)
    {
        cmds.Add(DrawCmd.Rect(x, y, w, ZxLegendH, box, "", stroke));
        double markY = y + (ZxLegendH - 3.6) / 2;
        cmds.Add(DrawCmd.Text(x + 2, y, w * 0.36, ZxLegendH,
            m.CorrectFillText ?? "", 4.6, fam, txt, TextAlign.Left, VAlign.Middle, true));
        cmds.Add(DrawCmd.Rect(x + w * 0.40 - 3, markY, 6, 3.6, box, "#000000", 0.25));
        cmds.Add(DrawCmd.Text(x + w * 0.56, y, w * 0.28, ZxLegendH,
            m.AbsenceMarkText ?? "", 4.6, fam, txt, TextAlign.Left, VAlign.Middle, true));
        cmds.Add(DrawCmd.Rect(x + w * 0.88 - 3, markY, 6, 3.6, box, "", 0.25));
    }

    /// <summary>智学网固定版式绘制：框线 / 字号 / 位置来自常量，只取用户可编辑内容。</summary>
    private static void ZhixueBuild(StudentInfoModule m, RectMm area, LayoutContext ctx, List<DrawCmd> cmds)
    {
        var z = ZhixueLayoutOf(m, area.W, ctx);
        var fam = ctx.Family;
        var txt = ctx.S.TextColor;
        var box = ctx.S.BoxColor;
        double stroke = ctx.S.BoxStrokeMm;
        double x0 = area.X + Pad, y0 = area.Y + Pad;

        // 左上：手写字段（每行字段数可设，默认 2；标签加粗 + 书写下划线）
        var fields = Fields(m);
        double cellW = z.LeftW / z.Cols, fieldFs = 4.6;
        for (int i = 0; i < fields.Length; i++)
        {
            int r = i / z.Cols, c = i % z.Cols;
            double x = x0 + c * cellW, y = y0 + r * ZxFieldH;
            // 参考图固定写法「姓名：」；用户内容无需自带冒号，已输入冒号也不重复
            string label = fields[i].TrimEnd(':', '：') + "：";
            double lw = TextMeasurer.Width(label, fieldFs, fam, true) + 1.0;
            cmds.Add(DrawCmd.Text(x, y, cellW - 1, ZxFieldH, label,
                fieldFs, fam, txt, TextAlign.Left, VAlign.Middle, true));
            double lineEnd = Math.Max(x + lw + 0.5, x + cellW - 2);
            cmds.Add(DrawCmd.Line(x + lw, y + ZxFieldH * 0.78, lineEnd,
                y + ZxFieldH * 0.78, box, stroke));
        }

        // 左下：注意事项框（标题居中加粗，正文自动折行）
        double ny = y0 + z.FieldsH + ZxGap;
        cmds.Add(DrawCmd.Rect(x0, ny, z.LeftW, z.NoticeH, box, "", stroke));
        cmds.Add(DrawCmd.Text(x0 + 2, ny + 0.8, z.LeftW - 4, ZxNoticeTitleH, "注意事项",
            5.2, fam, txt, TextAlign.Center, VAlign.Middle, true));
        cmds.Add(DrawCmd.Text(x0 + 3, ny + ZxNoticeTitleH, z.LeftW - 6,
            z.NoticeH - ZxNoticeTitleH - 2, m.NoticeText ?? "",
            ZxNoticeFs, fam, txt, TextAlign.Left, VAlign.Top, wrap: true));

        double gx = x0 + z.LeftW + 4;
        if (z.Barcode)
        {
            // 右方：条形码粘贴框（水平居中）+ 框内提示文字（无图片）；图例移到框的下方
            double bx = gx + z.BarcodeXRel;
            cmds.Add(DrawCmd.Rect(bx, y0, z.BarcodeW, z.BarcodeH, box, "", stroke));
            string bfont = string.IsNullOrWhiteSpace(m.BarcodeTextFontFamily) ||
                           m.BarcodeTextFontFamily == FillStyleSettings.FollowPageFont
                ? fam : m.BarcodeTextFontFamily;
            cmds.Add(DrawCmd.Text(bx + 2, y0 + 2, Math.Max(1, z.BarcodeW - 4),
                Math.Max(1, z.BarcodeH - 4), m.BarcodeText ?? "",
                m.BarcodeTextSizeMm, bfont, m.BarcodeTextColor,
                TextAlign.Center, VAlign.Middle, wrap: true));
            DrawZhixueLegend(m, gx, y0 + z.LegendYRel, z.RightW, fam, txt, box, stroke, cmds);
        }
        else
        {
            // 右方：位数可设的考号网格（标题 + 手写行 + [0] 矩阵），不产生可拖拽区域
            DrawGrid(m, new RectMm(gx, y0, z.Gm.Width, z.Gm.Height), z.Gm, ctx, cmds,
                titleOverride: "准考证号", colorOverride: box, patternOverride: LinePattern.Solid,
                rowLines: false);
            DrawZhixueLegend(m, x0, y0 + z.LegendYRel, z.LeftW, fam, txt, box, stroke, cmds);
        }
    }

    // ---- 广东高考固定版式：主体固定，首页与奇数续页的「注意事项」栏目样式不同 ----
    // A4 模板实测：考生信息栏上下边界 y29.4–63.5 → 总高约 34mm；三栏水平占比 35% / 35% / 30%
    // 黑线 y68.9mm 与选择题外框上沿同排，绝不穿过考生信息栏
    private const double GdInfoHeightMm = 34.0;
    private const double GdSeparatorLineYMm = 68.9;   // 首页信息栏下方贯穿黑线
    private const double GdLineH = 4.6;
    private const double GdRowH = 8.0;

    private sealed class GuangdongLayout
    {
        public double InnerW, NoticeW, CenterW, BarcodeW, NoticeH, LegendH, Height;
        public double NoticeFs;   // 字号按可用高度自适应，保证注意事项完整显示
        public bool FirstPage;
    }

    private static GuangdongLayout GuangdongLayoutOf(StudentInfoModule m, double width, LayoutContext ctx)
    {
        double innerW = Math.Max(10, width - Pad * 2);
        double gap = 2.5, avail = Math.Max(10, innerW - gap * 2);
        double noticeW = avail * 0.35, centerW = avail * 0.35, barcodeW = avail * 0.30;
        bool first = ctx.PageIndex == 0;
        string notice = first ? m.GuangdongFirstNoticeText : m.GuangdongOtherNoticeText;
        double bodyH = GdInfoHeightMm;                    // 三栏框本身高度 34mm（与 A4 样板一致）
        double legendH = first ? 7.0 : 0.0;
        double textH = Math.Max(4, bodyH - legendH);      // 注意事项可用文本高
        double bodyW = Math.Max(8, noticeW - (first ? 10 : 4));
        // 字号从 3.6 逐档缩小，直到按真实折行数能在 textH 内完整显示（下限 1.6mm）
        double fs = 3.6;
        int lines;
        while (true)
        {
            lines = TextMeasurer.WrappedLines(notice ?? "", fs, ctx.Family, bodyW);
            if (lines * fs * 1.35 <= textH - 1.0 || fs <= 1.6) break;
            fs = Math.Round(fs - 0.1, 2);
        }
        double noticeH = Math.Min(textH, lines * fs * 1.35 + 0.8);
        return new GuangdongLayout
        {
            InnerW = innerW, NoticeW = noticeW, CenterW = centerW, BarcodeW = barcodeW,
            NoticeH = noticeH, LegendH = legendH, NoticeFs = fs, FirstPage = first,
            Height = GdInfoHeightMm + Pad * 2
        };
    }

    /// <summary>广东高考固定版式：左侧注意事项（首页 / 续页不同）+ 中间手写网格 + 右侧条形码粘贴框。</summary>
    private static void GuangdongBuild(StudentInfoModule m, RectMm area, LayoutContext ctx, List<DrawCmd> cmds)
    {
        var g = GuangdongLayoutOf(m, area.W, ctx);
        var fam = ctx.Family;
        var pink = ctx.S.BoxColor;
        var txt = ctx.S.TextColor;
        string labelFill = "#F3BAD2";
        double stroke = Math.Max(0.15, ctx.S.BoxStrokeMm);
        double x0 = area.X + Pad, y0 = area.Y + Pad;
        double gap = 2.5;
        double bodyH = GdInfoHeightMm;             // 34mm，三栏齐平
        double textH = bodyH - g.LegendH;

        // 左：注意事项框（无包住三栏的大外框，三栏各自独立）
        cmds.Add(DrawCmd.Rect(x0, y0, g.NoticeW, bodyH, pink, "", stroke));
        if (g.FirstPage)
        {
            double titleW = 7.0;
            cmds.Add(DrawCmd.Rect(x0, y0, titleW, bodyH, pink, labelFill, stroke));
            cmds.Add(DrawCmd.Text(x0 + 0.6, y0 + 1, titleW - 1.2, textH - 2,
                "注\n意\n事\n项", 4.2, fam, txt, TextAlign.Center, VAlign.Top, true));
            cmds.Add(DrawCmd.Text(x0 + titleW + 1.5, y0 + 0.8,
                Math.Max(1, g.NoticeW - titleW - 3), textH - 1.4,
                m.GuangdongFirstNoticeText ?? "", g.NoticeFs, fam, txt,
                TextAlign.Left, VAlign.Top, wrap: true));
            // 首页底部：正确 / 错误填涂图例
            double ly = y0 + textH, lw = g.NoticeW;
            cmds.Add(DrawCmd.Line(x0, ly, x0 + lw, ly, pink, stroke));
            cmds.Add(DrawCmd.Text(x0 + 1.5, ly, lw * 0.34, g.LegendH,
                m.CorrectFillText ?? "", 3.0, fam, txt, TextAlign.Left, VAlign.Middle));
            cmds.Add(DrawCmd.Rect(x0 + lw * 0.36, ly + (g.LegendH - 3.0) / 2, 6.5, 3.0, pink, "#000000", 0));
            cmds.Add(DrawCmd.Text(x0 + lw * 0.52, ly, lw * 0.30, g.LegendH,
                m.GuangdongWrongFillText ?? "", 3.0, fam, txt, TextAlign.Left, VAlign.Middle));
            double ex = x0 + lw - 13.0;
            for (int i = 0; i < 3; i++)
            {
                double lgx = ex + i * 4.0;
                cmds.Add(DrawCmd.Rect(lgx, ly + (g.LegendH - 3.0) / 2, 3.2, 3.0, pink, "", 0.2));
                cmds.Add(DrawCmd.Line(lgx + 0.4, ly + (g.LegendH - 3.0) / 2 + 0.4,
                    lgx + 2.8, ly + (g.LegendH - 3.0) / 2 + 2.6, pink, 0.2));
            }
        }
        else
        {
            cmds.Add(DrawCmd.Text(x0 + 2, y0 + 0.5, g.NoticeW - 4, 4.6, "注意事项：",
                3.6, fam, txt, TextAlign.Left, VAlign.Middle, true));
            cmds.Add(DrawCmd.Text(x0 + 2, y0 + 4.6, Math.Max(1, g.NoticeW - 4),
                Math.Max(1, textH - 5.0), m.GuangdongOtherNoticeText ?? "",
                g.NoticeFs, fam, txt, TextAlign.Left, VAlign.Top, wrap: true));
        }

        // 中：姓名 / 考生号 / 考场号 + 座位号（三行均分，外框与内框间距 0.5mm）
        double cx = x0 + g.NoticeW + gap, cw = g.CenterW;
        double innerPad = 0.5;                          // 外框 ↔ 内框线距
        double ax = cx + innerPad, ay = y0 + innerPad, aw = cw - innerPad * 2;
        double rowH = (bodyH - innerPad * 2) / 3.0;
        cmds.Add(DrawCmd.Rect(cx, y0, cw, bodyH, pink, "", stroke));   // 填写区外框，颜色与内框一致
        double labelW = aw * 0.27;
        double ny = ay;
        cmds.Add(DrawCmd.Rect(ax, ny, labelW, rowH, pink, labelFill, stroke));
        cmds.Add(DrawCmd.Text(ax, ny, labelW, rowH, "姓 名", 4.2, fam, txt,
            TextAlign.Center, VAlign.Middle));
        cmds.Add(DrawCmd.Rect(ax + labelW, ny, aw - labelW, rowH, pink, "", stroke));

        ny += rowH;
        cmds.Add(DrawCmd.Rect(ax, ny, labelW, rowH, pink, labelFill, stroke));
        cmds.Add(DrawCmd.Text(ax, ny, labelW, rowH, "考生号", 4.0, fam, txt,
            TextAlign.Center, VAlign.Middle));
        int digits = 10;
        double dw = (aw - labelW) / digits;
        double dy = ny + (rowH - 5.8) / 2;
        for (int i = 0; i < digits; i++)
            cmds.Add(DrawCmd.Rect(ax + labelW + i * dw, dy, dw, 5.8, pink, "", stroke));

        ny += rowH;
        double seatLabelW = labelW * 0.76;
        double smallW = (aw - labelW - seatLabelW) / 6;
        cmds.Add(DrawCmd.Rect(ax, ny, labelW, rowH, pink, labelFill, stroke));
        cmds.Add(DrawCmd.Text(ax, ny, labelW, rowH, "考场号", 4.0, fam, txt,
            TextAlign.Center, VAlign.Middle));
        for (int i = 0; i < 4; i++)
            cmds.Add(DrawCmd.Rect(ax + labelW + i * smallW, dy + rowH, smallW, 5.8, pink, "", stroke));
        double seatX = ax + labelW + 4 * smallW;
        cmds.Add(DrawCmd.Rect(seatX, ny, seatLabelW, rowH, pink, labelFill, stroke));
        cmds.Add(DrawCmd.Text(seatX, ny, seatLabelW, rowH, "座位号", 3.6, fam, txt,
            TextAlign.Center, VAlign.Middle));
        for (int i = 0; i < 2; i++)
            cmds.Add(DrawCmd.Rect(seatX + seatLabelW + i * smallW, dy + rowH, smallW, 5.8, pink, "", stroke));

        // 右：条形码粘贴框（只画提示文字，无图片）
        double bx = cx + cw + gap, bw = g.BarcodeW;
        double bh = bodyH;
        cmds.Add(DrawCmd.Rect(bx, y0, bw, bh, pink, "", stroke));
        var lines = (m.BarcodeText ?? "").Replace("\r", "").Split('\n');
        string bfont = string.IsNullOrWhiteSpace(m.BarcodeTextFontFamily) ||
                       m.BarcodeTextFontFamily == FillStyleSettings.FollowPageFont
            ? fam : m.BarcodeTextFontFamily;
        double mainFs = m.BarcodeTextSizeMm > 0 ? m.BarcodeTextSizeMm : 5.2;
        string bcolor = string.IsNullOrWhiteSpace(m.BarcodeTextColor) ? txt : m.BarcodeTextColor;
        cmds.Add(DrawCmd.Text(bx + 2, y0 + bh * 0.28, Math.Max(1, bw - 4), mainFs * 1.8,
            lines.Length > 0 ? lines[0] : "", mainFs, bfont, bcolor,
            TextAlign.Center, VAlign.Middle, true));
        if (lines.Length > 1)
            cmds.Add(DrawCmd.Text(bx + 2, y0 + bh * 0.56, Math.Max(1, bw - 4), bh * 0.26,
                string.Join("\n", lines.Skip(1)), Math.Max(2.2, mainFs * 0.6), bfont, bcolor,
                TextAlign.Center, VAlign.Middle, wrap: true));

        // 首页信息栏下方贯穿黑线（A4 模板 y≈68.9mm、x3.3–206.1mm）
        if (g.FirstPage)
            cmds.Add(DrawCmd.Line(3.3, GdSeparatorLineYMm, 206.1, GdSeparatorLineYMm, "#000000", 0.35));
    }

    private static double UpperHeight(StudentInfoModule m, int fieldRows, bool barcode) =>
        Math.Max(fieldRows * m.FieldHeightMm, barcode ? m.BarcodeHeightMm + 2.0 : 0) + 1.0;

    /// <summary>上下排列时高度相加；左右并排时取两边较大者。Measure 与 Build 共用，保证一致。</summary>
    private static double BodyHeight(double upperH, GridMetrics gm, bool side)
    {
        double gridH = gm == null ? 0 : gm.Height + 2.0;
        return side ? Math.Max(upperH, gridH) : upperH + gridH;
    }

    /// <summary>考号区所有实际尺寸（毫米）。「整体大小 / 指定宽 / 指定总高」都在这里统一生效。</summary>
    private sealed class GridMetrics
    {
        public double Width, Height, MinWidth, MaxWidth;
        public double TitleH, HandH, RowH;
        public double TitleFs, Stroke;
        public double UnitW, UnitH, OffsetY;
        public FillStyleSpec Spec;
        public int Digits;
        public bool Lines;
    }

    private static GridMetrics ComputeGrid(StudentInfoModule m, double innerW, LayoutContext ctx)
    {
        double scale = Math.Clamp(m.CandidateScalePercent, 30, 250) / 100.0;
        int digits = Math.Clamp(m.CandidateDigits, 1, 20);
        double pct = Math.Clamp(m.CandidateAreaWidthPercent, 20, 100) / 100.0;

        // 宽度：优先用「指定宽度(mm)」，否则按百分比；整体大小也参与，但不超出所在栏。
        // 仅涂考号且并排时，宽度按「右方占比」算，并留出左侧字段区的空间。
        bool side = SideBySide(m);
        double width, minWidth, maxWidth;
        if (side)
        {
            double sidePct = Math.Clamp(m.CandidateSidePercent, 25, 75) / 100.0;
            width = innerW * sidePct * scale;
            if (m.CandidateAreaWidthMm > 0) width = m.CandidateAreaWidthMm;
            minWidth = Math.Min(10, innerW * 0.3); maxWidth = innerW * 0.78;
            width = Math.Clamp(width, minWidth, maxWidth);
        }
        else
        {
            width = innerW * pct * scale;
            if (m.CandidateAreaWidthMm > 0) width = m.CandidateAreaWidthMm;
            minWidth = Math.Min(10, innerW); maxWidth = innerW;
            width = Math.Clamp(width, minWidth, maxWidth);
        }

        // 高度：按各行高自动，或用「指定总高(mm)」整体重排
        double titleH = Math.Max(2, m.CandidateTitleHeightMm) * scale;
        double handH = m.ShowHandwriteRow ? Math.Max(1.5, m.HandwriteRowHeightMm) * scale : 0;
        double rowH = Math.Max(1.5, m.CandidateRowHeightMm) * scale;
        double autoH = titleH + handH + GridRows * rowH;
        double height = m.CandidateAreaHeightMm > 0
            ? Math.Max(10, m.CandidateAreaHeightMm) : autoH;
        double vScale = height / autoH;
        titleH *= vScale;
        handH *= vScale;
        rowH *= vScale;

        // 内部元素随「整体大小」和「指定总高」一起等比缩放，避免只改高度导致框与字不匹配
        double elem = scale * vScale;
        double colW = width / digits;

        // 填涂单元：默认与选择题共用「全卷填涂样式」模板；样式类型（方框 / [0]）本区独立选择。
        // 先按模板尺寸计算真实单元宽高，再等比收敛到单元格内，绝不越出网格。
        var spec = FillStyleSpec.ForCandidate(ctx.S, m).Scaled(elem);
        double maxW = Math.Max(2, colW - 0.8);
        double maxH = Math.Max(1, rowH - 0.5);
        double w0 = spec.UnitWidth("0", ctx.Family);
        double h0 = Math.Max(0.1, spec.UnitHeight);
        double k = Math.Min(1, Math.Min(maxW / Math.Max(0.1, w0), maxH / h0));
        if (k < 1) spec = spec.Scaled(k);
        double unitW = Math.Min(spec.UnitWidth("0", ctx.Family), maxW);
        double unitH = Math.Min(spec.UnitHeight, maxH);

        double titleFs = Math.Max(1, m.CandidateTitleSizeMm * elem);
        double stroke = Math.Max(0.05, m.CandidateLineStrokeMm * elem);

        if (spec.NeedsAutoFit(unitH))
            ctx.Warn($"「准考证号填涂区」数字框高 {unitH:0.0}mm 小于数字字号所需高度，" +
                     "已自动缩小 0~9 的字号以保证完整显示；若想保持原字号，可在「全卷填涂样式」关闭「字符自动适应框高」。");

        return new GridMetrics
        {
            Width = width, Height = height, MinWidth = minWidth, MaxWidth = maxWidth,
            TitleH = titleH, HandH = handH, RowH = rowH,
            TitleFs = titleFs, Stroke = stroke,
            UnitW = unitW, UnitH = unitH, OffsetY = spec.OffsetYMm,
            Spec = spec, Digits = digits,
            Lines = m.CandidateGridLines
        };
    }

    private static int NoticeLines(StudentInfoModule m) =>
        Math.Max(1, (m.NoticeText ?? "").Split('\n').Length);

    /// <summary>整幅排布时注意事项占的高度（原有行为）。</summary>
    private static double NoticeFullHeight(StudentInfoModule m) =>
        NoticeLines(m) * m.FontSizeMm * 1.6 + 3.0;

    /// <summary>窄栏排布时按真实折行数估高：上方呼吸 1.5 + 分隔线后 1.5 + 文本行高 + 底部余量 1.5。</summary>
    private static double NoticeNarrowHeight(StudentInfoModule m, double width, string family)
    {
        int lines = TextMeasurer.WrappedLines(m.NoticeText, m.FontSizeMm, family,
            Math.Max(10, width));
        return lines * m.FontSizeMm * 1.5 + 4.5;
    }

    public static double Measure(StudentInfoModule m, double width, LayoutContext ctx)
    {
        if (m.InfoStyle == InfoBarStyle.ZhixueFixed) return ZhixueLayoutOf(m, width, ctx).Height;
        if (m.InfoStyle == InfoBarStyle.GuangdongFixed) return GuangdongLayoutOf(m, width, ctx).Height;

        double titleH = m.ShowInfoTitle && !string.IsNullOrWhiteSpace(m.InfoTitle)
            ? m.FontSizeMm * 1.8 + 1.5 : 0;
        double innerW = Math.Max(10, width - Pad * 2);
        int rows = FieldRows(Fields(m).Length, FieldColumns(m, innerW, ctx));
        double upperH = UpperHeight(m, rows, HasBarcode(m));
        var gm = HasGrid(m) ? ComputeGrid(m, innerW, ctx) : null;
        bool side = SideBySide(m);
        double bodyH = BodyHeight(upperH, gm, side);
        double noticeH = HasNotice(m) ? NoticeFullHeight(m) : 0;
        if (TuckNotice(m, side))
        {
            // 注意事项放进左侧字段区下方，整块高度 = max(左列, 右列)，省掉底部一整行
            bodyH = Math.Max(upperH + NoticeNarrowHeight(m, SideLeftWidth(innerW, gm), ctx.Family),
                             gm == null ? 0 : gm.Height + 2.0);
            noticeH = 0;
        }
        return Pad * 2 + titleH + bodyH + noticeH + 1.0;
    }

    public static void Build(StudentInfoModule m, RectMm area, LayoutContext ctx,
        List<DrawCmd> cmds, bool collectRegions = true)
    {
        if (m.InfoStyle == InfoBarStyle.ZhixueFixed)
        {
            ZhixueBuild(m, area, ctx, cmds);
            return;
        }
        if (m.InfoStyle == InfoBarStyle.GuangdongFixed)
        {
            GuangdongBuild(m, area, ctx, cmds);
            return;
        }

        var fam = ctx.Family;
        var txt = ctx.S.TextColor;
        var box = m.EffectiveBoxColor(ctx.S);
        double stroke = ctx.S.BoxStrokeMm;
        double fs = m.FontSizeMm;

        // 信息栏外框可关；关掉后内部标题横线、考号网格线、注意事项分隔线仍保留
        if (m.ShowInfoFrame)
            cmds.Add(DrawCmd.Rect(area.X, area.Y, area.W, area.H,
                m.EffectiveGroupFrameColor(ctx.S), strokeMm: stroke,
                dashed: m.GroupFramePattern == LinePattern.Dashed));

        double y = area.Y + Pad;
        double innerW = Math.Max(10, area.W - Pad * 2);
        double x0 = area.X + Pad;

        if (m.ShowInfoTitle && !string.IsNullOrWhiteSpace(m.InfoTitle))
        {
            cmds.Add(DrawCmd.Text(x0, y, innerW, fs * 1.8, m.InfoTitle,
                fs * 1.15, fam, txt, TextAlign.Left, VAlign.Middle, true));
            cmds.Add(DrawCmd.Line(x0, y + fs * 1.8, x0 + innerW, y + fs * 1.8, box, stroke));
            y += fs * 1.8 + 1.5;
        }

        double bodyTop = y;
        bool barcode = HasBarcode(m);
        bool side = SideBySide(m);
        var fields = Fields(m);
        int cols = FieldColumns(m, innerW, ctx);
        int rows = FieldRows(fields.Length, cols);
        double upperH = UpperHeight(m, rows, barcode);
        var gm = HasGrid(m) ? ComputeGrid(m, innerW, ctx) : null;
        double bodyH = BodyHeight(upperH, gm, side);
        bool tuck = TuckNotice(m, side);
        double tuckH = tuck ? NoticeNarrowHeight(m, SideLeftWidth(innerW, gm), fam) : 0;
        if (tuck)
            bodyH = Math.Max(upperH + tuckH, gm == null ? 0 : gm.Height + 2.0);

        double rightW = barcode
            ? Math.Min(innerW * 0.45, Math.Max(20, m.BarcodeWidthMm + 4)) : 0;
        double gridW = side ? gm.Width : 0;
        double gap = (rightW > 0 ? 3 : 0) + (gridW > 0 ? 3 : 0);
        double leftW = Math.Max(20, innerW - rightW - gridW - gap);

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                if (idx >= fields.Length) break;
                double x = x0 + c * (leftW / cols);
                double cw = leftW / cols - 1.5;
                string label = fields[idx];
                double lw = TextMeasurer.Width(label, fs, fam) + 1.0;
                cmds.Add(DrawCmd.Text(x, bodyTop + r * m.FieldHeightMm, lw, m.FieldHeightMm,
                    label, fs, fam, txt, TextAlign.Left, VAlign.Middle));
                double lineEnd = Math.Max(x + lw + 0.5, x + cw);
                cmds.Add(DrawCmd.Line(x + lw, bodyTop + r * m.FieldHeightMm + m.FieldHeightMm * 0.78,
                    lineEnd, bodyTop + r * m.FieldHeightMm + m.FieldHeightMm * 0.78, box, stroke));
            }
        }

        if (barcode)
        {
            double rx = x0 + leftW + 3;
            double bw = Math.Min(Math.Max(10, rightW - 1), m.BarcodeWidthMm);
            cmds.Add(DrawCmd.Rect(rx, bodyTop, bw, m.BarcodeHeightMm, box, strokeMm: stroke, dashed: true));
            cmds.Add(DrawCmd.Text(rx, bodyTop + m.BarcodeHeightMm * 0.70, bw, m.BarcodeHeightMm * 0.26,
                m.BarcodeText, fs, fam, txt, TextAlign.Center, VAlign.Middle));
            var rnd = new Random(20261110);
            double bx = rx + 2;
            while (bx < rx + bw - 2)
            {
                double w = 0.25 + rnd.NextDouble() * 0.7;
                cmds.Add(DrawCmd.Rect(bx, bodyTop + 2, w, Math.Max(3, m.BarcodeHeightMm * 0.55), "", txt, 0, 0));
                bx += w + 0.35 + rnd.NextDouble() * 0.8;
            }
        }

        if (gm != null)
        {
            // 仅涂考号区：与字段区左右并排；其它组合：字段区下方整幅居中
            double gx = side ? x0 + leftW + 3 : x0 + (innerW - gm.Width) / 2;
            double gy = side ? bodyTop : bodyTop + upperH;
            if (collectRegions && ctx.CollectRegions)
                ctx.Regions.Add(new ModuleRegion
                {
                    Kind = ModuleRegionKind.CandidateGrid,
                    ModuleId = m.Id, Module = m, Label = "准考证号填涂区",
                    PageIndex = ctx.PageIndex, Column = ctx.Column,
                    Bounds = new RectMm(gx, gy, gm.Width, gm.Height),
                    BaseWidthMm = innerW, ContentX = area.X + Pad,
                    MinWidthMm = gm.MinWidth, MaxWidthMm = gm.MaxWidth,
                    MinHeightMm = 10, MaxHeightMm = 300,
                    IsFirstSegment = true, CanResizeHeight = true
                });
            DrawGrid(m, new RectMm(gx, gy, gm.Width, gm.Height), gm, ctx, cmds);
        }

        y = bodyTop + bodyH;

        if (HasNotice(m))
        {
            if (tuck)
            {
                // 左列：分隔线只跨字段区宽度，绝不穿过右侧考号网格
                double ny = bodyTop + upperH + 1.5;
                cmds.Add(DrawCmd.Line(x0, ny, x0 + leftW, ny, box, stroke * 0.8, true));
                ny += 1.5;
                double nh = Math.Max(1, tuckH - 4.5);
                cmds.Add(DrawCmd.Text(x0, ny, leftW, nh, m.NoticeText,
                    fs, fam, txt, TextAlign.Left, VAlign.Top, wrap: true));
            }
            else
            {
                cmds.Add(DrawCmd.Line(x0, y, x0 + innerW, y, box, stroke * 0.8, true));
                y += 1.5;
                double nh = NoticeLines(m) * fs * 1.6;
                cmds.Add(DrawCmd.Text(x0, y, innerW, nh, m.NoticeText,
                    fs, fam, txt, TextAlign.Left, VAlign.Top, wrap: true));
            }
        }
    }

    /// <summary>图示样式：标题行 + 手写数字行 + 0~9 十行 × 考号位数列，每格一个小方框内含数字。</summary>
    private static void DrawGrid(StudentInfoModule m, RectMm a, GridMetrics gm,
        LayoutContext ctx, List<DrawCmd> cmds,
        string titleOverride = null, string colorOverride = null,
        LinePattern? patternOverride = null, bool rowLines = true)
    {
        var fam = ctx.Family;
        var txt = ctx.S.TextColor;
        var box = colorOverride ?? m.EffectiveItemFrameColor(ctx.S);
        double stroke = gm.Stroke;
        int digits = gm.Digits;
        double titleH = gm.TitleH, handH = gm.HandH, rowH = gm.RowH;
        double rowsH = GridRows * rowH;
        double W = a.W, H = a.H;
        double colW = W / digits;
        double gridY = a.Y + titleH + handH;
        // 小题框线型统一控制整块考号网格（外框 + 内部行列线），避免外框虚线、内部实线不协调
        bool itemDashed = (patternOverride ?? m.ItemFramePattern) == LinePattern.Dashed;

        if (gm.Lines)
            cmds.Add(DrawCmd.Rect(a.X, a.Y, W, H, box,
                strokeMm: stroke, dashed: itemDashed));

        cmds.Add(DrawCmd.Text(a.X, a.Y, W, titleH, titleOverride ?? m.CandidateTitle,
            gm.TitleFs, fam, txt, TextAlign.Center, VAlign.Middle));
        if (gm.Lines)
            cmds.Add(DrawCmd.Line(a.X, a.Y + titleH, a.X + W, a.Y + titleH,
                box, stroke, itemDashed));

        // 手写数字行：格内留白，只画框线。
        // 开启网格线时沿用整块网格的分隔线；关闭网格线时仍要保留这一排手写方格
        // （外框 + 竖分隔线），其余网格线全部删去，方便手写考号而不出现填涂矩阵线。
        if (handH > 0)
        {
            double handTop = a.Y + titleH;
            if (gm.Lines)
            {
                for (int c = 1; c < digits; c++)
                {
                    double lx = a.X + c * colW;
                    cmds.Add(DrawCmd.Line(lx, handTop, lx, gridY, box, stroke, itemDashed));
                }
                cmds.Add(DrawCmd.Line(a.X, gridY, a.X + W, gridY, box, stroke, itemDashed));
            }
            else
            {
                cmds.Add(DrawCmd.Rect(a.X, handTop, W, handH, box,
                    strokeMm: stroke, dashed: itemDashed));
                for (int c = 1; c < digits; c++)
                {
                    double lx = a.X + c * colW;
                    cmds.Add(DrawCmd.Line(lx, handTop, lx, handTop + handH,
                        box, stroke, itemDashed));
                }
            }
        }

        // 填涂矩阵网格线。智学网固定版式只有竖列分隔线，数字行之间不画横线（参考图）
        if (gm.Lines)
        {
            if (rowLines)
            {
                for (int r = 1; r < GridRows; r++)
                {
                    double ly = gridY + r * rowH;
                    cmds.Add(DrawCmd.Line(a.X, ly, a.X + W, ly, box, stroke, itemDashed));
                }
            }
            for (int c = 1; c < digits; c++)
            {
                double lx = a.X + c * colW;
                cmds.Add(DrawCmd.Line(lx, gridY, lx, gridY + rowsH, box, stroke, itemDashed));
            }
        }

        double bw = gm.UnitW, bh = gm.UnitH;
        double oy = Math.Clamp(gm.OffsetY, -(rowH - bh) / 2, (rowH - bh) / 2);

        for (int r = 0; r < GridRows; r++)
        {
            for (int c = 0; c < digits; c++)
            {
                double bx = a.X + c * colW + (colW - bw) / 2;
                double by = gridY + r * rowH + (rowH - bh) / 2 + oy;
                // 与选择题 [A] 共用绘制器：本区可独立设成方框或字面中括号 [0]
                FillStyleRenderer.Draw(cmds, bx, by, bw, bh, r.ToString(),
                    gm.Spec, fam, txt, box);
            }
        }
    }
}
