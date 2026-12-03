using AnswerSheetStudio.Models;

namespace AnswerSheetStudio.Layout;

/// <summary>一个「栏」：只负责内容排版，不再持有定位点 / 标识 / 页眉页脚。</summary>
public sealed class FacePlan
{
    public int Index;
    public int Column;
    public RectMm Bounds;
    public RectMm Content;
    public bool HasContent;
    public List<DrawCmd> Commands { get; } = new();
}

/// <summary>一个印刷「面」= 一张纸的正面或反面（A3 是整幅 420×297，含全部栏）。</summary>
public sealed class PagePlan
{
    public int Index;
    public int SheetIndex;
    public bool IsFront;
    public double WidthMm, HeightMm;
    public bool HasContent;
    public List<FacePlan> Faces { get; } = new();
    public List<DrawCmd> SpanCommands { get; } = new();
    /// <summary>整面唯一的装饰：四角定位点 + 每面唯一标识 + 整面页眉页脚。</summary>
    public List<DrawCmd> Decorations { get; } = new();
}

public sealed class LayoutResult
{
    public List<PagePlan> Pages { get; } = new();
    /// <summary>页面上可直接拖拽调整大小的区域（模块区域 + 考号填涂区），毫米坐标。</summary>
    public List<ModuleRegion> Regions { get; } = new();
    /// <summary>印刷面总数（一张纸 = 2 面）。</summary>
    public int TotalFaces, ContentFaces, SheetCount, Columns, TotalPages;
    public double PageWidthMm, PageHeightMm, FaceWidthMm;
    public double ColumnWidthMm => FaceWidthMm;
    public List<string> Warnings { get; } = new();
    public string Summary => $"{SheetCount} 张纸 · {TotalFaces} 个印刷面（{ContentFaces} 面有内容）· 每面 {Columns} 栏";
}

public static class LayoutEngine
{
    private const int MaxFaces = 400;

    public static LayoutResult Build(SheetProject project)
    {
        NormalizeNonAnswerBlocks(project);
        var f = project.Settings.FaceId;
        int n = Math.Clamp(f.BlockCount, 1, 5);
        int slots = f.Style == FaceIdStyle.CombinedBoxes ? n : n * 2;
        LayoutResult result = null;
        for (int pass = 0; pass < 3; pass++)
        {
            result = BuildOnce(project, slots);
            int next = SuggestSlots(project, result, slots);
            if (next == slots) break;
            slots = next;
        }
        var distinct = result.Warnings.Distinct().ToList();
        result.Warnings.Clear();
        result.Warnings.AddRange(distinct);
        return result;
    }

    /// <summary>
    /// 旧项目里的非作答区是「顺序排版」模块、没有固定坐标。首次排版时按旧模式跑一遍探测，
    /// 把它实际落位写回成固定禁排区；之后所有题型都会自动绕开它。每个模块只迁移一次。
    /// </summary>
    public static void NormalizeNonAnswerBlocks(SheetProject project)
    {
        var pending = project.Modules.OfType<NonAnswerModule>()
            .Where(m => !m.PlacementSet).ToList();
        if (pending.Count == 0) return;

        foreach (var m in pending) m.FixedPlacement = false;   // 临时切回旧模式，探测落位
        var f = project.Settings.FaceId ?? new FaceIdSettings();
        int n = Math.Clamp(f.BlockCount, 1, 5);
        int slots = f.Style == FaceIdStyle.CombinedBoxes ? n : n * 2;
        LayoutResult probe = null;
        try { probe = BuildOnce(project, slots); }
        catch { /* 探测失败则用兜底位置，不阻断正常排版 */ }

        foreach (var m in pending)
        {
            var r = probe?.Regions.FirstOrDefault(x =>
                x.ModuleId == m.Id && x.Kind == ModuleRegionKind.Region &&
                x.Bounds.W > 1 && x.Bounds.H > 1);
            if (r != null)
            {
                m.FixedPage = r.PageIndex + 1;
                m.FixedX = Math.Round(Math.Max(0, r.Bounds.X), 1);
                m.FixedY = Math.Round(Math.Max(0, r.Bounds.Y), 1);
                m.FixedWidthMm = Math.Round(r.Bounds.W, 1);
                m.HeightMm = Math.Round(Math.Clamp(r.Bounds.H, 5, 260), 1);
            }
            else
            {
                m.FixedPage = 1;
                m.FixedX = 12; m.FixedY = 45;
                m.FixedWidthMm = 0;
                m.HeightMm = Math.Clamp(m.HeightMm, 5, 260);
            }
            m.FixedPlacement = true;
            m.PlacementSet = true;
        }
    }

    private static int SuggestSlots(SheetProject p, LayoutResult r, int current)
    {
        var f = p.Settings.FaceId;
        int n = Math.Clamp(f.BlockCount, 1, 5);
        if (f.Style == FaceIdStyle.CombinedBoxes) return n;
        // 标识画在整张纸的一面，可用长度按整幅纸算，不再按栏宽算
        double length = f.Orientation == IdOrientation.Horizontal
            ? r.PageWidthMm - 2 * f.OffsetXMm
            : r.PageHeightMm - 2 * f.OffsetYMm;
        // 与定位点同一行时，两端定位点占用的宽度不能再用来放标识方块
        if (f.SameRowAsMarkers)
            length -= 2 * (p.Settings.MarkerInsetMm +
                (f.Orientation == IdOrientation.Horizontal ? p.Settings.MarkerWidthMm : p.Settings.MarkerHeightMm) + 2.0);
        length = Math.Max(10, length);
        double unit = f.Orientation == IdOrientation.Horizontal ? f.BlockWidthMm : f.BlockHeightMm;
        double step = Math.Max(0.5, unit + f.GapMm);
        int bySpace = Math.Max(n, (int)Math.Floor((length + f.GapMm) / step));
        // 同一面各栏共享同一编码，需要编码的标识数仍 = 印刷面数（与栏数无关）
        int marks = r.TotalFaces;
        int s = n;
        while (s < Math.Min(bySpace, 40) && Comb(s, n) < marks) s++;
        return Math.Clamp(s, n, Math.Max(n, bySpace));
    }

    private sealed class Insets
    {
        public double L, T, R, B;
        public RectMm Strip;
        public double HeaderY, FooterY, ContentTop, ContentBottom;
        public double TopMarkerCenterY, BottomMarkerCenterY;
    }

    /// <summary>
    /// 上下两排定位点的中心 Y。默认贴页面上下边缘；开启「页脚置于底部定位点下方」时，
    /// 底部定位点上移、把最下方一条带留给页脚文字。页眉/页脚、每面标识、内容区都以此为基准。
    /// </summary>
    private static (double Top, double Bottom) MarkerCenters(PageSettings s, RectMm whole)
    {
        double mh = Math.Clamp(s.MarkerHeightMm, 2, 15);
        double mi = Math.Max(0, s.MarkerInsetMm);
        // 广东特征点：左右 / 上 / 下可分别指定贴边距，0 表示沿用通用的 MarkerInsetMm
        double miTop = s.MarkerInsetTopMm > 0 ? s.MarkerInsetTopMm : mi;
        double miBot = s.MarkerInsetBottomMm > 0 ? s.MarkerInsetBottomMm : mi;
        double top = whole.Y + miTop + mh / 2.0;
        double bottom;
        if (s.FooterBelowMarkers)
        {
            double hfH = s.HeaderFooterSizeMm * 1.7;
            double safe = mi + Math.Max(s.MarkerWidthMm, s.MarkerHeightMm) + 1.0;
            double footerBottom = Math.Max(s.FooterMarginMm, safe);
            double footerY = whole.Bottom - footerBottom - hfH;
            bottom = footerY - 1.0 - mh / 2.0;   // 底部定位点中心：恰在页脚文字上方 1mm
        }
        else bottom = whole.Bottom - miBot - mh / 2.0;
        return (top, bottom);
    }

    private static LayoutResult BuildOnce(SheetProject project, int slots)
    {
        ChoiceFlow.ResetEdgeBlocks();
        var s = project.Settings;
        var ctx = new LayoutContext { Project = project };

        double pageW, pageH;
        int cols;
        if (s.Paper == PaperSize.A4) { pageW = 210; pageH = 297; cols = 1; }
        else { pageW = 420; pageH = 297; cols = Math.Clamp(s.Columns, 2, 3); }
        double colW = pageW / cols;
        int colsPerSide = cols;
        int colsPerSheet = cols * 2;

        var result = new LayoutResult
        {
            Columns = cols, PageWidthMm = pageW, PageHeightMm = pageH, FaceWidthMm = colW
        };

        // 固定禁排区不占排版顺序：从 flows 里剔除，改由下面的绝对矩形参与避让
        var flows = new Queue<ModuleFlow>(project.Modules
            .Where(m => m is not NonAnswerModule na || !na.FixedPlacement)
            .Select(ModuleFlowFactory.Create));
        var faces = new List<FacePlan>();
        var spanCommands = new Dictionary<int, List<DrawCmd>>();
        var spanHeights = new Dictionary<int, double>();

        double safe = s.MarkerInsetMm + Math.Max(s.MarkerWidthMm, s.MarkerHeightMm) + 1.0;
        var whole = new RectMm(0, 0, pageW, pageH);
        var ins = ComputeInsets(s, whole, slots, safe);
        double gutter = Math.Max(2.0, Math.Min(s.BaseMarginMm, 8.0));
        double hfH = s.HeaderFooterSizeMm * 1.7;

        // 固定禁排区：整面纸张的绝对毫米矩形。宽度留空 = 占满所在栏内容宽度。
        var naBlocks = new List<(NonAnswerModule Module, int Page, RectMm Rect)>();
        foreach (var m in project.Modules.OfType<NonAnswerModule>().Where(x => x.FixedPlacement))
        {
            double bx = Math.Clamp(m.FixedX, 0, Math.Max(0, pageW - 4));
            double by = Math.Clamp(m.FixedY, 0, Math.Max(0, pageH - 4));
            int bc = Math.Clamp((int)(bx / colW), 0, cols - 1);
            double defaultW = Math.Max(20, colW - (bc == 0 ? ins.L : gutter) -
                                          (bc == cols - 1 ? ins.R : gutter));
            double bw = m.FixedWidthMm > 0 ? m.FixedWidthMm : defaultW;
            bw = Math.Clamp(bw, 5, Math.Max(5, pageW - bx));
            double bh = Math.Clamp(m.HeightMm, 5, Math.Max(5, pageH - by));
            naBlocks.Add((m, Math.Max(0, m.FixedPage - 1), new RectMm(bx, by, bw, bh)));
        }
        // 禁排区落在很后面的面时，也要把纸张补到那一面，否则矩形没有载体
        int maxBlockFace = naBlocks.Count == 0 ? -1 : (naBlocks.Max(b => b.Page) + 1) * cols - 1;

        int f = 0;
        while ((flows.Count > 0 || f < colsPerSheet || f % colsPerSheet != 0 || f <= maxBlockFace)
               && f < MaxFaces)
        {
            int col = f % colsPerSide;
            int pageIndex = f / colsPerSide;
            bool isFront = pageIndex % 2 == 0;
            var bounds = new RectMm(col * colW, 0, colW, pageH);
            var face = new FacePlan { Index = f, Column = col, Bounds = bounds };
            ctx.PageIndex = pageIndex;
            ctx.Column = col;

            // 可选：A3 正面整幅通栏页首（默认关闭；默认是只在正面第一栏）
            bool span = s.Paper == PaperSize.A3 && s.HeaderScope == HeaderScope.SpanFrontSide &&
                        isFront && s.AutoHeader;
            double contentTop = ins.ContentTop;
            if (span)
            {
                if (!spanHeights.TryGetValue(pageIndex, out double spanH))
                {
                    var list = new List<DrawCmd>();
                    spanCommands[pageIndex] = list;
                    var rect = new RectMm(ins.L, contentTop, pageW - ins.L - ins.R, pageH);
                    spanH = BuildAutoHeader(project, rect, ctx, list, out _);
                    spanHeights[pageIndex] = spanH;
                }
                contentTop += spanHeights[pageIndex] + 2.0;
            }

            double l = col == 0 ? ins.L : gutter;
            double r = col == cols - 1 ? ins.R : gutter;
            var content = bounds.Inset(l, contentTop, r, pageH - ins.ContentBottom);
            face.Content = content;

            bool needHeader = s.AutoHeader && isFront &&
                (s.HeaderScope == HeaderScope.AllFrontColumns || col == 0) &&
                s.HeaderScope != HeaderScope.SpanFrontSide;

            double y = content.Y;
            double bottom = content.Bottom;

            bool hasAuto = false;
            if (needHeader)
            {
                var rect = new RectMm(content.X, y, content.W, Math.Max(0, bottom - y));
                double used = BuildAutoHeader(project, rect, ctx, face.Commands, out _);
                y += used;
                hasAuto = true;
            }

            // 固定禁排区把本栏切成若干「上下可用段」：矩形左右留白，
            // 内容只在它上方 / 下方排，绝不占用禁排区所在的高度区间。
            double colLeft = col * colW, colRight = (col + 1) * colW;
            var obstacles = naBlocks
                .Where(b => b.Page == pageIndex &&
                            b.Rect.Right > colLeft + 0.5 && b.Rect.X < colRight - 0.5)
                .Select(b => (Top: Math.Max(0, b.Rect.Y), Bottom: Math.Min(pageH, b.Rect.Bottom),
                              GapBelow: b.Module.GapBelowMm))
                .Where(o => o.Bottom > content.Y && o.Top < content.Bottom)
                .OrderBy(o => o.Top).ToList();
            var segments = new List<(double Top, double Bottom)>();
            double segCursor = content.Y;
            foreach (var o in obstacles)
            {
                double t = Math.Clamp(o.Top, content.Y, content.Bottom);
                if (t > segCursor + 2) segments.Add((segCursor, t));
                // 禁排区下方保留「与答题区的间距」：内容只在 底边 + 间距 之后继续，矩形本身仍画在原高度
                double oBottom = Math.Min(content.Bottom, o.Bottom + Math.Max(0, o.GapBelow));
                segCursor = Math.Max(segCursor, oBottom);
            }
            if (content.Bottom > segCursor + 2) segments.Add((segCursor, content.Bottom));

            int placed = 0;
            for (int si = 0; si < segments.Count; si++)
            {
                var seg = segments[si];
                bool lastSeg = si == segments.Count - 1;
                double segBottom = seg.Bottom;
                double yy = Math.Max(y, seg.Top);
                if (segBottom - yy < 1) continue;
                while (flows.Count > 0)
                {
                    var flow = flows.Peek();
                    var area = new RectMm(content.X, yy, content.W, Math.Max(0, segBottom - yy));
                    int before = face.Commands.Count;
                    flow.FillWrapped(area, segBottom, false, ctx, face.Commands, out double ny);
                    bool progressed = ny > yy + 0.001 || face.Commands.Count > before;
                    if (flow.Done)
                    {
                        flows.Dequeue();
                        yy = ny;
                        placed += Math.Max(1, face.Commands.Count - before);
                        continue;
                    }
                    if (!progressed)
                    {
                        // 禁排区上方的短段放不下整块时不强制压缩，直接让内容从下一段继续；
                        // 只有最后一段才沿用原来的强制放置（防分页死循环）。
                        if (placed == 0 && lastSeg)
                        {
                            // 强制放置会重排同一区域，先移除上一次收集到的区域矩形
                            ctx.Regions.RemoveAll(rr => rr.ModuleId == flow.Module.Id &&
                                rr.PageIndex == ctx.PageIndex && rr.Column == ctx.Column &&
                                Math.Abs(rr.Bounds.Y - yy) < 0.01);
                            flow.FillWrapped(area, segBottom, true, ctx, face.Commands, out ny);
                            if (ny > yy + 0.001 || face.Commands.Count > before)
                            {
                                yy = ny;
                                placed++;
                                ctx.Warn($"「{flow.Module.Name}」单个区块高于可用区域，已压缩后强制放置，请检查效果。");
                                if (flow.Done) flows.Dequeue();
                            }
                            else if (flow.Done)
                            {
                                // 模块其实已排完（例如最后一题只剩几毫米尾巴被放弃），只是本段没落笔。
                                // 不算失败：正常出队并继续让后面的模块填本栏，避免空栏与跳栏。
                                flows.Dequeue();
                                continue;
                            }
                            else
                            {
                                flows.Dequeue();
                                ctx.Warn($"「{flow.Module.Name}」无法排入任何版面，已跳过。");
                            }
                        }
                        break;
                    }
                    yy = ny;
                    placed += Math.Max(1, face.Commands.Count - before);
                    break;
                }
                y = Math.Max(y, yy);
            }

            // 整栏答题区大外框：把本栏的全部内容（标题 / 考生信息栏 + 选择题 + 非选择题）整体框起来
            if (s.ShowAnswerAreaFrame && (hasAuto || placed > 0))
            {
                double pad = Math.Max(0, s.AnswerAreaFramePadMm);
                double fx = Math.Max(0, content.X - pad);
                double fr = Math.Min(pageW, content.X + content.W + pad);
                double fw = Math.Max(4, fr - fx);
                double ftop = Math.Max(0, content.Y - pad);
                double fbot = Math.Min(pageH, Math.Max(ftop + 6, y + pad));
                string fc = string.IsNullOrWhiteSpace(s.AnswerAreaFrameColor)
                    ? s.BoxColor : s.AnswerAreaFrameColor;
                face.Commands.Add(DrawCmd.Rect(fx, ftop, fw, fbot - ftop, fc,
                    strokeMm: Math.Max(0.05, s.AnswerAreaFrameStrokeMm),
                    dashed: s.AnswerAreaFramePattern == LinePattern.Dashed));
            }

            face.HasContent = hasAuto || span || placed > 0;
            faces.Add(face);
            f++;
        }
        if (f >= MaxFaces) ctx.Warn("内容超过 400 个逻辑栏，已停止分页，请减少题量或增大字号密度。");

        result.TotalPages = (faces.Count + cols - 1) / cols;
        result.TotalFaces = result.TotalPages;
        result.SheetCount = (result.TotalPages + 1) / 2;

        for (int p = 0; p < result.TotalPages; p++)
        {
            var page = new PagePlan
            {
                Index = p, SheetIndex = p / 2, IsFront = p % 2 == 0,
                WidthMm = pageW, HeightMm = pageH
            };
            if (spanCommands.TryGetValue(p, out var list)) page.SpanCommands.AddRange(list);
            for (int c = 0; c < cols; c++)
            {
                int fi = p * cols + c;
                if (fi < faces.Count) page.Faces.Add(faces[fi]);
                else page.Faces.Add(new FacePlan { Index = fi, Column = c,
                    Bounds = new RectMm(c * colW, 0, colW, pageH), HasContent = false });
            }
            page.HasContent = page.SpanCommands.Count > 0 || page.Faces.Any(x => x.HasContent);
            result.Pages.Add(page);
        }
        // 固定禁排区：按绝对坐标在整面画一次（不占内容流），并登记成可拖动的区域
        foreach (var b in naBlocks)
        {
            var page = result.Pages.FirstOrDefault(p => p.Index == b.Page);
            if (page == null) continue;
            NonAnswerRenderer.Draw(page.SpanCommands, b.Rect, b.Module, ctx);
            page.HasContent = true;
            int bc = Math.Clamp((int)(b.Rect.X / colW), 0, cols - 1);
            result.Regions.Add(new ModuleRegion
            {
                Kind = ModuleRegionKind.NonAnswerBlock,
                ModuleId = b.Module.Id, Module = b.Module, Label = "非作答区",
                PageIndex = b.Page, Column = bc, Bounds = b.Rect,
                BaseWidthMm = colW, ContentX = bc * colW,
                MinWidthMm = 20, MaxWidthMm = Math.Max(20, pageW - b.Rect.X),
                MinHeightMm = 5, MaxHeightMm = Math.Max(5, pageH - b.Rect.Y),
                PageWidthMm = pageW, PageHeightMm = pageH,
                IsFirstSegment = true, CanResizeHeight = true
            });
        }
        result.ContentFaces = result.Pages.Count(x => x.HasContent);

        // 后处理：整面一套装饰 + 占位符终值
        foreach (var page in result.Pages)
        {
            if (page.HasContent) DecoratePage(page, s, slots, result, ctx, ins);
            foreach (var face in page.Faces)
                foreach (var c in face.Commands)
                    if (c.Kind == DrawKind.Text) c.Content = Finalize(c.Content, result);
            foreach (var c in page.SpanCommands)
                if (c.Kind == DrawKind.Text) c.Content = Finalize(c.Content, result);
            foreach (var c in page.Decorations)
                if (c.Kind == DrawKind.Text) c.Content = Finalize(c.Content, result);
        }

        result.Regions.AddRange(ctx.Regions.GroupBy(r => r.Key).Select(g => g.First()));
        result.Warnings.AddRange(ctx.Warnings);
        return result;
    }

    /// <summary>按整张纸的一面计算四边预留量（避开四角定位点与每面唯一标识）。</summary>
    private static Insets ComputeInsets(PageSettings s, RectMm whole, int slots, double safe)
    {
        var f = s.FaceId;
        var mc = MarkerCenters(s, whole);
        var strip = ResolveStrip(s, whole, slots, safe, mc);
        double outer = Math.Max(s.BaseMarginMm, safe + 1.0);
        double l = outer, t = outer, r = outer, b = outer;
        bool horiz = f.Orientation == IdOrientation.Horizontal;
        bool top = f.Anchor is CornerAnchor.TopLeft or CornerAnchor.TopRight or CornerAnchor.TopCenter;
        bool left = f.Anchor is CornerAnchor.TopLeft or CornerAnchor.BottomLeft;
        if (horiz)
        {
            if (top) t = Math.Max(t, strip.Bottom + 1.5);
            else b = Math.Max(b, whole.Bottom - strip.Y + 1.5);
        }
        else
        {
            if (left) l = Math.Max(l, strip.Right + 1.5);
            else r = Math.Max(r, whole.Right - strip.X + 1.5);
        }
        double hfH = s.HeaderFooterSizeMm * 1.7;
        // 页眉 / 页脚距页面边缘的可配置距离（仍需让开定位点带与每面标识条）
        double headerTop = Math.Max(s.HeaderMarginMm, safe);
        double footerBottom = Math.Max(s.FooterMarginMm, safe);
        if (horiz && top) headerTop = Math.Max(headerTop, strip.Bottom + 1.5);
        // 页脚在下模式：页脚已定位在最底部（定位点在其上方），不要再被标识条顶上去
        if (horiz && !top && !s.FooterBelowMarkers)
            footerBottom = Math.Max(footerBottom, whole.Bottom - strip.Y + 1.5);

        double headerY = headerTop;
        double contentTop = headerTop + (s.ShowHeader ? hfH + s.LineGapMm : 0);
        contentTop = Math.Max(contentTop, t);            // 不得越过自动上外边距（标识条 / 基础边距）
        double footerY = whole.Bottom - footerBottom - hfH;
        double contentBottom = s.ShowFooter ? footerY - 1.0 : whole.Bottom - footerBottom;
        if (s.FooterBelowMarkers)
        {
            // 智学网样式：底部定位点上移，页脚居最下；内容止于底部定位点上方，避开整条底部带
            double mh = Math.Clamp(s.MarkerHeightMm, 2, 15);
            double bandTop = mc.Bottom - mh / 2.0;
            contentBottom = Math.Min(contentBottom, bandTop - 1.5);
            b = Math.Max(b, whole.Bottom - bandTop + 1.5);
        }
        contentBottom = Math.Min(contentBottom, whole.Bottom - b); // 不得越过自动下外边距
        // 广东 A4 模板：左右内容边距可独立指定，避免被定位点安全带整体推窄
        if (s.ContentInsetLeftMm > 0) l = Math.Clamp(s.ContentInsetLeftMm, 0, whole.W / 2);
        if (s.ContentInsetRightMm > 0) r = Math.Clamp(s.ContentInsetRightMm, 0, whole.W / 2);
        return new Insets
        {
            L = l, T = t, R = r, B = b, Strip = strip,
            HeaderY = headerY, FooterY = footerY,
            ContentTop = contentTop, ContentBottom = contentBottom,
            TopMarkerCenterY = mc.Top, BottomMarkerCenterY = mc.Bottom
        };
    }

    private static string Expand(string template, PageSettings s, int pageIndex, int sheetIndex) =>
        (template ?? "")
        .Replace("{标题}", s.Title ?? "")
        .Replace("{副标题}", s.Subtitle ?? "")
        .Replace("{面}", (pageIndex + 1).ToString())
        .Replace("{页}", (sheetIndex + 1).ToString())
        .Replace("{栏}", "1");

    private static string Finalize(string text, LayoutResult r) => text
        .Replace("{总面}", r.TotalFaces.ToString())
        .Replace("{总页}", r.SheetCount.ToString())
        .Replace("{总栏}", r.Columns.ToString());

    /// <summary>标题 + 副标题 + 考生信息栏，返回实际占用高度。</summary>
    public static double BuildAutoHeader(SheetProject project, RectMm rect, LayoutContext ctx,
        List<DrawCmd> cmds, out double widthUsed, bool collectRegions = true)
    {
        var s = project.Settings;
        widthUsed = rect.W;
        double y = rect.Y;
        if (!string.IsNullOrWhiteSpace(s.Title))
        {
            int lines = Math.Max(1, s.Title.Count(c => c == '\n') + 1);
            double h = s.TitleSizeMm * 1.55 * lines;
            cmds.Add(DrawCmd.Text(rect.X, y, rect.W, h, s.Title, s.TitleSizeMm,
                s.FontFamily, s.TextColor, TextAlign.Center, VAlign.Middle, true, true));
            y += h + s.HeaderGapMm;
        }
        if (!string.IsNullOrWhiteSpace(s.Subtitle))
        {
            int lines = Math.Max(1, s.Subtitle.Count(c => c == '\n') + 1);
            double h = s.SubtitleSizeMm * 1.55 * lines;
            cmds.Add(DrawCmd.Text(rect.X, y, rect.W, h, s.Subtitle, s.SubtitleSizeMm,
                s.FontFamily, s.TextColor, TextAlign.Center, VAlign.Middle, false, true));
            y += h + s.HeaderGapMm;
        }
        if (s.AutoHeader && project.HeaderTemplate is StudentInfoModule info)
        {
            double ih = StudentInfoRenderer.Measure(info, rect.W, ctx);
            StudentInfoRenderer.Build(info, new RectMm(rect.X, y, rect.W, ih), ctx, cmds,
                collectRegions);
            y += ih + s.LineGapMm;
        }
        return y - rect.Y;
    }

    public static double AutoHeaderHeight(SheetProject project, double width, LayoutContext ctx)
    {
        var temp = new List<DrawCmd>();
        return BuildAutoHeader(project, new RectMm(0, 0, width, 1000), ctx, temp, out _, false);
    }

    /// <summary>每面唯一标识的位置；bounds 现在是整张纸的一面。</summary>
    private static RectMm ResolveStrip(PageSettings s, RectMm bounds, int slots, double safe,
        (double Top, double Bottom) mc)
    {
        var f = s.FaceId;
        double bw = Math.Max(0.5, f.BlockWidthMm), bh = Math.Max(0.5, f.BlockHeightMm);
        double gap = Math.Max(0, f.GapMm);
        bool horiz = f.Orientation == IdOrientation.Horizontal;
        double w = horiz ? slots * bw + (slots - 1) * gap : bw;
        double h = horiz ? bh : slots * bh + (slots - 1) * gap;
        bool left = f.Anchor is CornerAnchor.TopLeft or CornerAnchor.BottomLeft;
        bool top = f.Anchor is CornerAnchor.TopLeft or CornerAnchor.TopRight or CornerAnchor.TopCenter;
        bool center = f.Anchor is CornerAnchor.TopCenter or CornerAnchor.BottomCenter;

        double x, y;
        if (f.SameRowAsMarkers)
        {
            // 与四角定位点共用同一条边缘带：横向标识落在上/下定位点那一行，
            // 纵向标识落在左/右定位点那一列；水平 / 垂直方向都自动避开两端的定位点。
            double mi = Math.Max(0, s.MarkerInsetMm);
            double mw = Math.Clamp(s.MarkerWidthMm, 2, 15);
            double mh = Math.Clamp(s.MarkerHeightMm, 2, 15);
            double avoid = mi + (horiz ? mh : mw) + 2.0;
            if (horiz)
            {
                double centerY = top ? mc.Top : mc.Bottom;
                y = centerY - h / 2.0;                      // 与定位点垂直居中对齐
                double lo = bounds.X + avoid;
                double hi = Math.Max(lo, bounds.Right - avoid - w);
                x = center ? bounds.X + ((bounds.Right - bounds.X) - w) / 2.0
                    : left ? Math.Max(lo, bounds.X + f.OffsetXMm)
                    : Math.Min(hi, bounds.Right - f.OffsetXMm - w);
                x = Math.Clamp(x, lo, hi);
                y = Math.Clamp(y, bounds.Y + 1, Math.Max(bounds.Y + 1, bounds.Bottom - h - 1));
            }
            else
            {
                double bandX = left ? bounds.X + mi : bounds.Right - mi - mw;
                x = bandX + (mw - w) / 2.0;                // 与定位点水平居中对齐
                double lo = bounds.Y + avoid;
                double hi = Math.Max(lo, bounds.Bottom - avoid - h);
                y = top ? Math.Max(lo, bounds.Y + f.OffsetYMm)
                        : Math.Min(hi, bounds.Bottom - f.OffsetYMm - h);
                y = Math.Clamp(y, lo, hi);
                x = Math.Clamp(x, bounds.X + 1, Math.Max(bounds.X + 1, bounds.Right - w - 1));
            }
        }
        else if (horiz)
        {
            x = center ? bounds.X + ((bounds.Right - bounds.X) - w) / 2.0
                : left ? bounds.X + f.OffsetXMm : bounds.Right - f.OffsetXMm - w;
            x = Math.Clamp(x, bounds.X + 1, Math.Max(bounds.X + 1, bounds.Right - w - 1));
            y = top ? bounds.Y + safe + 1 + f.OffsetYMm
                    : bounds.Bottom - safe - 1 - h - f.OffsetYMm;
            if (s.FooterBelowMarkers && !top)
                y = mc.Bottom - h / 2.0;                    // 底部标识与底部定位点同排
        }
        else
        {
            y = top ? bounds.Y + f.OffsetYMm : bounds.Bottom - f.OffsetYMm - h;
            y = Math.Clamp(y, bounds.Y + 1, Math.Max(bounds.Y + 1, bounds.Bottom - h - 1));
            x = center ? bounds.X + ((bounds.Right - bounds.X) - w) / 2.0
                : left ? bounds.X + safe + 1 + f.OffsetXMm
                : bounds.Right - safe - 1 - w - f.OffsetXMm;
        }
        return new RectMm(x, y, w, h);
    }

    /// <summary>整张纸的一面：一套定位点、一套唯一标识、一条页眉、一条页脚。</summary>
    private static void DecoratePage(PagePlan page, PageSettings s, int slots,
        LayoutResult r, LayoutContext ctx, Insets ins)
    {
        var f = s.FaceId;
        var strip = ins.Strip;
        string black = s.MarkerColor, white = "#FFFFFF", outline = s.BoxColor;
        double bw = Math.Max(0.5, f.BlockWidthMm), bh = Math.Max(0.5, f.BlockHeightMm);
        double gap = Math.Max(0, f.GapMm);
        bool horiz = f.Orientation == IdOrientation.Horizontal;
        int n = Math.Clamp(f.BlockCount, 1, 5);
        var whole = new RectMm(0, 0, page.WidthMm, page.HeightMm);

        // 每栏各一个标识时：按栏宽分别求 strip（各自居中于本栏底部），但同一印刷面各栏用**同一个标识编码**
        // （= 面序号 + 1），即同面每个栏的页面标识完全相同；只是各画一套、分别落在本栏底部。否则整面只画一套（原行为）。
        var strips = new List<(RectMm Rect, long Code)>();
        if (f.PerColumn && r.Columns > 1)
        {
            double colW = page.WidthMm / r.Columns;
            double safe = s.MarkerInsetMm + Math.Max(s.MarkerWidthMm, s.MarkerHeightMm) + 1.0;
            var mc = (ins.TopMarkerCenterY, ins.BottomMarkerCenterY);
            long faceCode = page.Index + 1L;   // 同一面各栏共享同一编码
            for (int c = 0; c < r.Columns; c++)
            {
                var colBounds = new RectMm(c * colW, 0, colW, page.HeightMm);
                strips.Add((ResolveStrip(s, colBounds, slots, safe, mc), faceCode));
            }
        }
        else strips.Add((strip, page.Index + 1L));

        foreach (var (oneStrip, code) in strips)
        {
            // 广东高考：单块左右互补。正面（奇数面）块在底部左侧定位点内侧，反面在右侧内侧；
            // 同一张纸正反面的块位置互补，装订 / 叠放时可直接对应。
            if (f.Style == FaceIdStyle.ComplementarySingle)
            {
                double gi = Math.Max(0, s.MarkerInsetMm);
                double gmw = Math.Clamp(s.MarkerWidthMm, 2, 15);
                double gmh = Math.Clamp(s.MarkerHeightMm, 2, 15);
                bool front = page.Index % 2 == 0;
                double fx = front
                    ? whole.X + gi + gmw + 2.5
                    : whole.Right - gi - gmw - bw - 2.5;
                double fy = ins.BottomMarkerCenterY - bh / 2.0;
                fx = Math.Clamp(fx, whole.X + 1, Math.Max(whole.X + 1, whole.Right - bw - 1));
                fy = Math.Clamp(fy, whole.Y + 1, Math.Max(whole.Y + 1, whole.Bottom - bh - 1));
                page.Decorations.Add(DrawCmd.Rect(fx, fy, bw, bh, black, black, 0));
                continue;
            }

            var blackFlags = new bool[slots];
            if (f.Style == FaceIdStyle.CombinedBoxes)
            {
                long max = 1L << n;
                long c2 = code;
                if (c2 >= max)
                {
                    ctx.Warn($"标识序号超过 {max}，黑白组合标识（{n} 位）已循环复用，建议增加方块数量。");
                    c2 %= max;
                }
                for (int i = 0; i < Math.Min(n, slots); i++) blackFlags[i] = ((c2 >> i) & 1L) != 0;
            }
            else
            {
                long combos = Math.Max(1, Comb(slots, n));
                if (combos <= code - 1)
                    ctx.Warn("标识序号超过当前方块位置组合的容量，部分标识重复，建议增大方块数量或减小方块间距。");
                long rank = (code - 1) % combos;
                foreach (int i in Unrank(slots, n, rank)) blackFlags[i] = true;
            }

            for (int i = 0; i < slots; i++)
            {
                double x = horiz ? oneStrip.X + i * (bw + gap) : oneStrip.X;
                double y = horiz ? oneStrip.Y : oneStrip.Y + i * (bh + gap);
                x = Math.Clamp(x, whole.X, whole.Right - bw);
                y = Math.Clamp(y, whole.Y, whole.Bottom - bh);
                if (blackFlags[i])
                    page.Decorations.Add(DrawCmd.Rect(x, y, bw, bh, black, black, 0));
                else if (f.Style == FaceIdStyle.CombinedBoxes)
                {
                    if (f.OutlineWhiteBlocks)
                        page.Decorations.Add(DrawCmd.Rect(x, y, bw, bh, outline, white, s.BoxStrokeMm));
                    // 留白格对角斜线（智学网 ▧）：左上 → 右下，单条实线
                    if (f.SlashWhiteBlocks)
                        page.Decorations.Add(DrawCmd.Line(x, y, x + bw, y + bh, outline,
                            Math.Max(0.25, s.BoxStrokeMm)));
                }
            }
        }

        // 左侧竖排等距黑色实心矩形（阅卷同步识别条）：整幅纸左侧一套，A4 / A3 一致
        if (s.ShowSideBars && s.SideBarCount > 0)
        {
            double bx = whole.X + Math.Max(0, s.SideBarInsetMm);
            double sw = Math.Clamp(s.SideBarWidthMm, 0.5, 20);
            double sh = Math.Clamp(s.SideBarHeightMm, 0.5, 20);
            string sc = string.IsNullOrWhiteSpace(s.SideBarColor) ? black : s.SideBarColor;
            int cnt = Math.Clamp(s.SideBarCount, 1, 40);
            // 识别条不得越过上/下定位点：顶条不高于顶部定位点下沿，底条不低于底部定位点上沿。
            // 页脚在下模式下底部定位点上移，这里按实际定位点中心收敛，避免最后一条伸到定位点下方。
            double smh = Math.Clamp(s.MarkerHeightMm, 2, 15);
            double topMarkBottom = ins.TopMarkerCenterY + smh / 2.0;
            double botMarkTop = ins.BottomMarkerCenterY - smh / 2.0;
            double yTop = Math.Max(whole.Y + Math.Max(0, s.SideBarEndMarginMm), topMarkBottom + sh / 2.0);
            double yBot = Math.Min(whole.Bottom - Math.Max(0, s.SideBarEndMarginMm), botMarkTop - sh / 2.0);
            if (yBot < yTop) yBot = yTop;
            for (int i = 0; i < cnt; i++)
            {
                double cy = cnt == 1 ? (yTop + yBot) / 2.0 : yTop + (yBot - yTop) * i / (cnt - 1);
                page.Decorations.Add(DrawCmd.Rect(bx, cy - sh / 2.0, sw, sh, sc, sc, 0));
            }
        }

        // 四角定位点：整幅纸四个角，每个印刷面只有一套；宽 / 高可分别设置
        double inset = s.MarkerInsetMm;
        double insetX = s.MarkerInsetXMm > 0 ? s.MarkerInsetXMm : inset;
        double mw = Math.Clamp(s.MarkerWidthMm, 2, 15);
        double mh = Math.Clamp(s.MarkerHeightMm, 2, 15);
        // 选择带端点标志的分割线时，底部两个定位点与分割线底端点标志对齐到 contentBottom；
        // 开启「页脚置于底部定位点下方」时，底部定位点取 MarkerCenters.Bottom（页脚在其下方）。
        bool hasDividerEnds = s.ShowColumnDivider && s.ColumnDividerEndMarks && r.Columns >= 2;
        double topMy = ins.TopMarkerCenterY - mh / 2.0;
        double botMy = ins.BottomMarkerCenterY - mh / 2.0;
        if (hasDividerEnds) botMy = ins.ContentBottom - mh / 2.0;   // 分割线样式优先：底端点标志同排
        var corners = new (double x, double y, int kind)[]
        {
            (whole.X + insetX, topMy, 0),
            (whole.Right - insetX - mw, topMy, 1),
            (whole.X + insetX, botMy, 2),
            (whole.Right - insetX - mw, botMy, 3)
        };
        foreach (var (x, y, kind) in corners)
        {
            // 底部两个定位点：分割线开启时与底端点标志同排；否则跟随 MarkerCenters（含页脚在下模式）；
            // 顶部两个定位点始终保持在页面最顶端。
            double my = y;
            if (s.ForceMarkerBackground)
                page.Decorations.Add(DrawCmd.Rect(x - 0.6, my - 0.6, mw + 1.2, mh + 1.2,
                    "", white, 0));
            if (s.MarkerStyle == MarkerStyle.Square)
                page.Decorations.Add(DrawCmd.Rect(x, my, mw, mh, black, black, 0));
            else
            {
                var pts = kind switch
                {
                    0 => new List<PointMm> { new(x, my), new(x + mw, my), new(x, my + mh) },
                    1 => new List<PointMm> { new(x + mw, my), new(x, my), new(x + mw, my + mh) },
                    2 => new List<PointMm> { new(x, my + mh), new(x, my), new(x + mw, my + mh) },
                    _ => new List<PointMm> { new(x + mw, my + mh), new(x + mw, my), new(x, my + mh) }
                };
                var tri = DrawCmd.Polygon(pts, black);
                tri.X = x; tri.Y = my; tri.W = mw; tri.H = mh;
                page.Decorations.Add(tri);
            }
        }

        // 广东高考：顶部中间定位点（与左右两个四角定位点同排）
        if (s.ShowTopCenterMarker)
        {
            double cx = whole.X + page.WidthMm * Math.Clamp(s.TopCenterMarkerXPercent, 5, 95) / 100.0;
            double tx = cx - mw / 2.0;
            if (s.ForceMarkerBackground)
                page.Decorations.Add(DrawCmd.Rect(tx - 0.6, topMy - 0.6, mw + 1.2, mh + 1.2,
                    "", white, 0));
            page.Decorations.Add(DrawCmd.Rect(tx, topMy, mw, mh, black, black, 0));
        }

        // 广东高考：底部两个定位点旁的加号标识
        if (s.ShowFooterPlusMarks)
        {
            double ps = Math.Clamp(s.PlusMarkSizeMm, 1, 15);
            double pst = Math.Clamp(s.PlusMarkStrokeMm, 0.05, 2);
            double py = Math.Min(whole.Bottom - ps / 2 - 0.5,
                ins.BottomMarkerCenterY + mh / 2.0 + ps / 2.0 + 0.5);
            if (s.PlusMarkYMm > 0) py = s.PlusMarkYMm - ps / 2.0;
            double pxL = s.PlusMarkLeftXMm > 0
                ? whole.X + s.PlusMarkLeftXMm - ps / 2.0
                : whole.X + insetX + mw + 1.5;
            double pxR = s.PlusMarkRightFromEdgeMm > 0
                ? whole.Right - s.PlusMarkRightFromEdgeMm - ps / 2.0
                : whole.Right - insetX - mw - 1.5 - ps;
            foreach (double px in new[] { pxL, pxR })
            {
                page.Decorations.Add(DrawCmd.Line(px, py - ps / 2.0, px, py + ps / 2.0, black, pst));
                page.Decorations.Add(DrawCmd.Line(px - ps / 2.0, py, px + ps / 2.0, py, black, pst));
            }
        }

        // A3 多栏卡的中间分割线：在栏与栏之间画竖直分割线（参考样式），两端可加小方块标记
        if (s.ShowColumnDivider && r.Columns >= 2)
        {
            double colW2 = page.WidthMm / r.Columns;
            string dc = string.IsNullOrWhiteSpace(s.ColumnDividerColor) ? s.BoxColor : s.ColumnDividerColor;
            double dstroke = Math.Max(0.05, s.ColumnDividerStrokeMm);
            bool ddash = s.ColumnDividerPattern == LinePattern.Dashed;
            // 顶端点标志与顶部定位点同排（页面最顶端）；底端点标志与底部定位点同排。
            double topY = hasDividerEnds ? whole.Y + inset + mh / 2 : ins.ContentTop;
            double botY = ins.ContentBottom;
            double emw = Math.Max(1.0, s.ColumnDividerEndMarkWidthMm);
            double emh = Math.Max(1.0, s.ColumnDividerEndMarkHeightMm);
            for (int k = 1; k < r.Columns; k++)
            {
                double x = k * colW2;
                page.Decorations.Add(DrawCmd.Line(x, topY, x, botY, dc, dstroke, ddash));
                if (s.ColumnDividerEndMarks)
                {
                    page.Decorations.Add(DrawCmd.Rect(x - emw / 2, topY - emh / 2, emw, emh, dc, dc, 0));
                    page.Decorations.Add(DrawCmd.Rect(x - emw / 2, botY - emh / 2, emw, emh, dc, dc, 0));
                }
            }
        }

        // 整面一条页眉 / 一条页脚（栏内不再重复）
        double hfH = s.HeaderFooterSizeMm * 1.7;
        double hfW = Math.Max(1, page.WidthMm - ins.L - ins.R);

        // 广东高考：顶部白色检测区（页眉只有这一条标识，普通页眉文字不再绘制）
        if (s.ShowDetectionHeader)
        {
            double dw = page.WidthMm * Math.Clamp(s.DetectionHeaderWidthPercent, 20, 100) / 100.0;
            double dx = whole.X + (page.WidthMm - dw) / 2.0;
            double dy = whole.Y + Math.Max(0, s.DetectionHeaderMarginMm);
            double dh = Math.Clamp(s.DetectionHeaderHeightMm, 2, 30);
            string dBorder = string.IsNullOrWhiteSpace(s.DetectionHeaderBorderColor)
                ? s.BoxColor : s.DetectionHeaderBorderColor;
            string dText = string.IsNullOrWhiteSpace(s.DetectionHeaderColor)
                ? s.TextColor : s.DetectionHeaderColor;
            page.Decorations.Add(DrawCmd.Rect(dx, dy, dw, dh, dBorder, white,
                Math.Max(0.05, s.DetectionHeaderStrokeMm)));
            page.Decorations.Add(DrawCmd.Text(dx + 2, dy, Math.Max(1, dw - 4), dh,
                s.DetectionHeaderText ?? "", s.HeaderFooterSizeMm, s.FontFamily,
                dText, TextAlign.Center, VAlign.Middle));
        }
        if (s.ShowHeader && !s.ShowDetectionHeader)
            page.Decorations.Add(DrawCmd.Text(ins.L, ins.HeaderY, hfW, hfH,
                Expand(s.HeaderText, s, page.Index, page.SheetIndex), s.HeaderFooterSizeMm,
                s.FontFamily, s.TextColor, TextAlign.Center, VAlign.Middle));
        if (s.ShowFooter)
        {
            page.Decorations.Add(DrawCmd.Text(ins.L, ins.FooterY, hfW, hfH,
                Expand(s.FooterText, s, page.Index, page.SheetIndex), s.HeaderFooterSizeMm,
                s.FontFamily, s.TextColor, TextAlign.Center, VAlign.Middle));
            // 广东高考：奇数页（正面）左右两侧文字，偶数页只保留居中页码
            if (s.ShowOddFooterSides && page.Index % 2 == 0)
            {
                double sideW = hfW * 0.28;
                page.Decorations.Add(DrawCmd.Text(ins.L, ins.FooterY, sideW, hfH,
                    Expand(s.FooterLeftText, s, page.Index, page.SheetIndex), s.HeaderFooterSizeMm,
                    s.FontFamily, string.IsNullOrWhiteSpace(s.FooterLeftColor)
                        ? s.TextColor : s.FooterLeftColor, TextAlign.Left, VAlign.Middle));
                page.Decorations.Add(DrawCmd.Text(ins.L + hfW - sideW, ins.FooterY, sideW, hfH,
                    Expand(s.FooterRightText, s, page.Index, page.SheetIndex), s.HeaderFooterSizeMm,
                    s.FontFamily, string.IsNullOrWhiteSpace(s.FooterRightColor)
                        ? s.TextColor : s.FooterRightColor, TextAlign.Right, VAlign.Middle));
            }
        }
    }

    private static long Comb(int n, int k)
    {
        if (k < 0 || k > n || n > 60) return 0;
        k = Math.Min(k, n - k);
        long v = 1;
        for (int i = 1; i <= k; i++)
        {
            v = v * (n - k + i) / i;
            if (v > 100_000_000L) return 100_000_000L;
        }
        return v;
    }

    /// <summary>组合数系统反排名：返回 size k 的第 rank 个组合（互不相同）。</summary>
    private static int[] Unrank(int n, int k, long rank)
    {
        var result = new int[k];
        int j = k;
        for (int i = n - 1; i >= 0 && j > 0; i--)
        {
            long c = Comb(i, j);
            if (rank >= c) { rank -= c; result[--j] = i; }
            else if (c == 0 && rank == 0) { result[--j] = i; }
        }
        while (j > 0) result[--j] = 0;
        return result;
    }
}
