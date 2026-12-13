using System;
using System.IO;
using System.Linq;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using Purchasing.Api.Models;
using System.Collections.Generic;

namespace Purchasing.Api.Services
{

    public static class TalepPdfBuilder
    {
        static readonly object PdfFontResolverLock = new();

        static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;
        const double Margin = 40;
        const double FooterReserve = 30;
        const double ContinuationHeaderReserve = 20;
        const double LogoWidth = 130;
        const double LogoHeight = 55;
        const string DocumentTitle = "ŞİRKET İÇİ İHTİYAÇ FORMU";
        const string IntroParagraph =
            "Aşağıdaki tabloda belirtilen Mal-Hizmet Alımı/Yapım İşine ihtiyaç duyulmaktadır. Gerekli işlemlerin başlatılması hususunda olurlarınıza arz ederim.";

        // --- PDF şirket özelleştirmeleri (başka firmalarda ilgili satırları yorum satırına alın) ---
        const bool IncludeApprovalSignatures = true;
        const string KikMaddesiFieldLabel = "Uygun Görülen Piyasa Alım Yöntemi:"; // Eski: "Kik Maddesi:"
        const string ApprovalOlurLabel = "Olur";
        const string ApprovalGenelMudurTitle = "GENEL MÜDÜR";
        const double ApprovalBlockTopGap = 28;
        // ---

        const double TableHeaderCellPadV = 1;
        const double TableCellPadH = 3;
        const double TableCellPadV = 2;
        const double TableCellWrapMaxHeight = 240;
        const double TableRowMinHeight = 16;
        const double TableRowMaxHeight = 248;

        static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
        static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
        static readonly XPen LightRulePen = new(XColor.FromArgb(255, 190, 190, 190), 0.35);
        static readonly XBrush PageBackground = new XSolidBrush(XColors.White);
        static readonly XBrush TableHeaderFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
        static readonly XBrush TableRowAltFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
        static readonly XBrush TableRowFill = new XSolidBrush(XColors.White);
        const double FakeBoldOffset = 0.32;

        static void EnsurePdfFontResolver()
        {
            if (GlobalFontSettings.FontResolver != null)
                return;
            lock (PdfFontResolverLock)
            {
                if (GlobalFontSettings.FontResolver != null)
                    return;
                GlobalFontSettings.FontResolver = new PdfFontResolver();
            }
        }

        public static byte[] ToByteArray(TalepExportRequest request)
        {
            using var ms = new MemoryStream();
            Write(request, ms);
            return ms.ToArray();
        }

        public static void Write(TalepExportRequest request, Stream stream)
        {
            EnsurePdfFontResolver();

            var doc = new PdfDocument();
            doc.Info.Title = $"{DocumentTitle} — {request.TalepNo}".Trim();

            var ctx = new PdfContext(doc, request);
            ctx.DrawDocument();
            ctx.DisposeGfx();

            AppendPageHeaders(doc, request);
            AppendFooters(doc, request);

            doc.Save(stream, false);
        }

        static void AppendPageHeaders(PdfDocument doc, TalepExportRequest req)
        {
            if (doc.PageCount <= 1)
                return;

            var font = new XFont(PdfFontFamily, 7.5);
            var brush = new XSolidBrush(MutedColor);
            var dateStr = TalepExportCommon.FormatDocumentDate(req);
            string header = $"{DocumentTitle} (devam)  ·  No: {req.TalepNo}  ·  {dateStr}";

            for (int i = 1; i < doc.PageCount; i++)
            {
                var page = doc.Pages[i];
                using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                double w = page.Width.Point;
                var rect = new XRect(Margin, Margin - 4, w - 2 * Margin, ContinuationHeaderReserve);
                gfx.DrawString(header, font, brush, rect, XStringFormats.TopCenter);
            }
        }

        static void AppendFooters(PdfDocument doc, TalepExportRequest req)
        {
            int total = doc.PageCount;
            var font = new XFont(PdfFontFamily, 7.5);
            var brush = new XSolidBrush(MutedColor);
            var dateStr = TalepExportCommon.FormatDocumentDate(req);
            for (int i = 0; i < total; i++)
            {
                var page = doc.Pages[i];
                using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                double w = page.Width.Point;
                double h = page.Height.Point;
                string left = $"{req.TalepNo}    {dateStr}";
                string right = $"Sayfa {i + 1} / {total}";
                var rectL = new XRect(Margin, h - Margin - 14, (w - 2 * Margin) * 0.62, 12);
                var rectR = new XRect(Margin + (w - 2 * Margin) * 0.38, h - Margin - 14, (w - 2 * Margin) * 0.62, 12);
                gfx.DrawString(left, font, brush, rectL, XStringFormats.BottomLeft);
                gfx.DrawString(right, font, brush, rectR, XStringFormats.BottomRight);
            }
        }

        static double MeasureTextFormatterHeight(string text, XFont font, double maxWidth, double maxHeight,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            if (string.IsNullOrEmpty(text))
                return Math.Max(font.Size * 1.2, 8);
            if (maxWidth < 8)
                maxWidth = 8;
            maxHeight = Math.Clamp(maxHeight, 12, 400);

            using var d = new PdfDocument();
            d.AddPage();
            using var gfx = XGraphics.FromPdfPage(d.Pages[0]);
            var tf = new XTextFormatter(gfx);
            tf.Alignment = alignment;
            var rect = new XRect(0, 0, maxWidth, maxHeight);
            tf.DrawString(text, font, XBrushes.Black, rect, XStringFormats.TopLeft);
            double hx = tf.LayoutRectangle.Height;
            double heuristic = HeuristicWrappedHeight(text, font, maxWidth, maxHeight);
            if (hx <= 0 || double.IsNaN(hx) || double.IsInfinity(hx) || text.Contains('\n', StringComparison.Ordinal))
                hx = heuristic;
            else if (hx >= maxHeight * 0.82)
                hx = heuristic;
            else if (MeasureTextWidth(text, font) > maxWidth * 0.92)
                hx = Math.Max(hx, heuristic);
            return Math.Clamp(hx + 2, font.Size * 1.05, maxHeight);
        }

        static readonly Lazy<XGraphics> SharedMeasureGfx = new(() =>
        {
            var doc = new PdfDocument();
            doc.AddPage();
            return XGraphics.FromPdfPage(doc.Pages[0]);
        });

        static double MeasureTextWidth(string text, XFont font) =>
            SharedMeasureGfx.Value.MeasureString(text, font).Width;

        static double EffectiveWrapWidth(double maxWidth) => Math.Max(8, maxWidth * 0.88);

        static List<string> WrapCharRunLines(string s, XFont font, double maxWidth, bool preferDelimiterBreak)
        {
            var lines = new List<string>();
            double wrapWidth = EffectiveWrapWidth(maxWidth);
            int pos = 0;
            while (pos < s.Length)
            {
                int lo = 1;
                int hi = s.Length - pos;
                int best = 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    if (MeasureTextWidth(s.Substring(pos, mid), font) <= wrapWidth)
                    {
                        best = mid;
                        lo = mid + 1;
                    }
                    else
                        hi = mid - 1;
                }

                if (preferDelimiterBreak && best < s.Length - pos)
                {
                    int breakAfter = -1;
                    for (int i = pos + best - 1; i > pos; i--)
                    {
                        if (s[i] is '-' or '_' or '.' or '/')
                        {
                            breakAfter = i + 1;
                            break;
                        }
                    }

                    if (breakAfter > pos)
                        best = breakAfter - pos;
                }

                lines.Add(s.Substring(pos, best));
                pos += best;
            }

            return lines;
        }

        static string WrapCodeForCell(string? code, XFont font, double maxWidth)
        {
            if (string.IsNullOrWhiteSpace(code))
                return "—";

            var s = code.Trim();
            if (MeasureTextWidth(s, font) <= EffectiveWrapWidth(maxWidth))
                return s;

            return string.Join('\n', WrapCharRunLines(s, font, maxWidth, preferDelimiterBreak: true));
        }

        static string WrapWordsForCell(string text, XFont font, double maxWidth)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text;

            text = text.Trim();
            if (MeasureTextWidth(text, font) <= EffectiveWrapWidth(maxWidth))
                return text;

            if (!text.Contains(' ', StringComparison.Ordinal))
                return MeasureTextWidth(text, font) <= EffectiveWrapWidth(maxWidth)
                    ? text
                    : string.Join('\n', WrapCharRunLines(text, font, maxWidth, preferDelimiterBreak: true));

            var lines = new List<string>();
            double wrapWidth = EffectiveWrapWidth(maxWidth);
            var current = "";
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = current.Length == 0 ? word : current + " " + word;
                if (MeasureTextWidth(candidate, font) <= wrapWidth)
                {
                    current = candidate;
                    continue;
                }

                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = "";
                }

                if (MeasureTextWidth(word, font) <= wrapWidth)
                    current = word;
                else
                    lines.AddRange(WrapCharRunLines(word, font, maxWidth, preferDelimiterBreak: false));
            }

            if (current.Length > 0)
                lines.Add(current);

            return string.Join('\n', lines);
        }

        /// <summary>Başlık — yalnızca boşlukta veya önceden tanımlı \\n ile kırılır; harf harf kırılmaz.</summary>
        static string PrepareHeaderText(string header, XFont font, double maxWidth)
        {
            if (string.IsNullOrEmpty(header))
                return header;

            if (header.Contains('\n', StringComparison.Ordinal))
                return header;

            if (MeasureTextWidth(header, font) <= maxWidth)
                return header;

            int breakAt = header.LastIndexOf(' ');
            while (breakAt > 0)
            {
                var line1 = header[..breakAt].TrimEnd();
                var line2 = header[(breakAt + 1)..].TrimStart();
                if (line1.Length > 0 && line2.Length > 0
                    && MeasureTextWidth(line1, font) <= maxWidth
                    && MeasureTextWidth(line2, font) <= maxWidth)
                    return line1 + "\n" + line2;

                breakAt = header.LastIndexOf(' ', breakAt - 1);
            }

            if (MeasureTextWidth(header, font) > maxWidth)
                return string.Join('\n', WrapCharRunLines(header, font, maxWidth, preferDelimiterBreak: true));


            return header;
        }

        static string WrapTableBodyText(TalepPdfColumn column, string text, XFont font, double maxWidth)
        {
            if (string.IsNullOrEmpty(text) || text == "—")
                return text;

            return column switch
            {
                TalepPdfColumn.Kodu => WrapCodeForCell(text == "—" ? null : text, font, maxWidth),
                TalepPdfColumn.MalHizmetCinsi
                    or TalepPdfColumn.TeslimAmbari => WrapWordsForCell(text, font, maxWidth),
                _ => text,
            };
        }

        static double FormLineHeight(XFont font) => font.Size * 1.25;

        static int CountWrappedLines(string? text) =>
            string.IsNullOrEmpty(text) ? 1 : text.Split('\n').Length;

        static string WrapFormFieldLabel(string label, XFont font, double maxWidth) =>
            WrapWordsForCell(label, font, maxWidth);

        static void DrawFakeBoldString(XGraphics g, string? text, XFont font, XBrush brush, XPoint point)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;
            g.DrawString(text, font, brush, new XPoint(point.X + FakeBoldOffset, point.Y), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, point, XStringFormats.TopLeft);
        }

        static void DrawSectionTitleString(XGraphics g, string? text, XFont font, XBrush brush, XPoint point)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;
            const double d = 0.5;
            g.DrawString(text, font, brush, new XPoint(point.X + d, point.Y), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, new XPoint(point.X + d * 0.5, point.Y + 0.12), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, new XPoint(point.X, point.Y + 0.08), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, point, XStringFormats.TopLeft);
        }

        static void DrawFakeBoldInRect(XGraphics g, string? text, XFont font, XBrush brush, XRect rect, XStringFormat format)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;
            g.DrawString(text, font, brush, new XRect(rect.X + FakeBoldOffset, rect.Y, rect.Width, rect.Height), format);
            g.DrawString(text, font, brush, rect, format);
        }

        static void DrawFakeBoldWrappedClippedVCentered(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            DrawTextWrappedClippedVCentered(g, text, font, brush, clipRect, alignment);
            DrawTextWrappedClippedVCentered(g, text, font, brush,
                new XRect(clipRect.X + FakeBoldOffset, clipRect.Y, clipRect.Width, clipRect.Height), alignment);
        }

        static void DrawFakeBoldWrappedClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            DrawTextWrappedClipped(g, text, font, brush, clipRect, alignment);
            DrawTextWrappedClipped(g, text, font, brush,
                new XRect(clipRect.X + FakeBoldOffset, clipRect.Y, clipRect.Width, clipRect.Height), alignment);
        }

        static void DrawTableHeaderCell(XGraphics g, TalepPdfColumn column, string text, double x, double y, double wCol,
            double hCell, XFont font)
        {
            var clipRect = new XRect(
                x + TableCellPadH,
                y + TableHeaderCellPadV,
                wCol - 2 * TableCellPadH,
                hCell - 2 * TableHeaderCellPadV);
            text = PrepareHeaderText(text, font, clipRect.Width);
            var alignment = TalepExportCommon.IsCenteredTableColumn(column)
                ? XParagraphAlignment.Center
                : XParagraphAlignment.Left;
            DrawFakeBoldWrappedClippedVCentered(g, text, font, new XSolidBrush(FormText), clipRect, alignment);
        }

        static double HeuristicWrappedHeight(string text, XFont font, double maxWidth, double maxHeight)
        {
            double lineH = font.Size * 1.28;
            if (text.Contains('\n', StringComparison.Ordinal))
            {
                int lines = 0;
                foreach (var segment in text.Split('\n'))
                {
                    if (segment.Trim().Length > 0)
                        lines++;
                }

                return Math.Min(Math.Max(1, lines) * lineH, maxHeight);
            }

            double approxCharW = Math.Max(font.Size * 0.48, 3.5);
            int charsPerLine = Math.Max(4, (int)(maxWidth / approxCharW));
            int lineCount = (int)Math.Ceiling(Math.Max(1, text.Length) / (double)charsPerLine);
            return Math.Min(Math.Max(1, lineCount) * lineH, maxHeight);
        }

        static void DrawTextWrappedClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            text ??= "";
            var gs = g.Save();
            try
            {
                g.IntersectClip(clipRect);
                var tf = new XTextFormatter(g);
                tf.Alignment = alignment;
                tf.DrawString(text, font, brush, clipRect, XStringFormats.TopLeft);
            }
            finally
            {
                g.Restore(gs);
            }
        }

        static void DrawTextWrappedClippedVCentered(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            text ??= "";
            if (string.IsNullOrEmpty(text)) return;

            double textH = MeasureTextFormatterHeight(text, font, clipRect.Width, clipRect.Height, alignment);
            textH = Math.Min(textH, clipRect.Height);
            double yOffset = Math.Max(0, (clipRect.Height - textH) / 2);
            var layoutRect = new XRect(clipRect.X, clipRect.Y + yOffset, clipRect.Width, textH);

            var gs = g.Save();
            try
            {
                g.IntersectClip(clipRect);
                var tf = new XTextFormatter(g);
                tf.Alignment = alignment;
                tf.DrawString(text, font, brush, layoutRect, XStringFormats.TopLeft);
            }
            finally
            {
                g.Restore(gs);
            }
        }

        static void DrawTableBodyCell(
            XGraphics g,
            string? text,
            XFont font,
            XBrush brush,
            XRect cellRect,
            XParagraphAlignment alignment)
        {
            text ??= "";
            if (string.IsNullOrEmpty(text))
                return;

            if (alignment == XParagraphAlignment.Center)
                DrawTextWrappedClippedVCentered(g, text, font, brush, cellRect, alignment);
            else
                DrawTextWrappedClipped(g, text, font, brush, cellRect, alignment);
        }

        static void DrawColumnVerticals(XGraphics g, double left, double top, double bottom, double[] colWidths)
        {
            if (bottom <= top || colWidths.Length == 0) return;
            double x = left;
            g.DrawLine(LightRulePen, x, top, x, bottom);
            foreach (var w in colWidths)
            {
                x += w;
                g.DrawLine(LightRulePen, x, top, x, bottom);
            }
        }

        static bool TryDrawLogo(XGraphics g, string? logoBase64, XRect bounds)
        {
            if (string.IsNullOrWhiteSpace(logoBase64)) return false;
            var b64 = logoBase64.Trim();
            if (b64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var idx = b64.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) b64 = b64[(idx + 7)..].Trim();
            }

            try
            {
                var bytes = Convert.FromBase64String(b64);
                if (bytes.Length > 512 * 1024) return false;
                using var ms = new MemoryStream(bytes);
                using var img = XImage.FromStream(ms);
                double iw = img.PixelWidth * 72.0 / Math.Max(img.HorizontalResolution, 96);
                double ih = img.PixelHeight * 72.0 / Math.Max(img.VerticalResolution, 96);
                if (iw <= 0 || ih <= 0) return false;
                double s = Math.Min(bounds.Width / iw, bounds.Height / ih);
                double dw = iw * s;
                double dh = ih * s;
                var r = new XRect(bounds.X, bounds.Y + (bounds.Height - dh) / 2, dw, dh);
                g.DrawImage(img, r);
                return true;
            }
            catch
            {
                return false;
            }
        }

        sealed class PdfContext
        {
            readonly PdfDocument _doc;
            readonly TalepExportRequest _req;
            readonly string _dateStr;
            PdfPage? _page;
            XGraphics? _gfx;
            double _y;
            int _tableHeaderDrawnOnPage;
            double _tableSegmentTop;
            double _tableHeaderRowH = 14;
            TalepPdfTableLayout? _tableLayout;
            double[] _colW = Array.Empty<double>();

            XGraphics Gfx => _gfx!;

            readonly XFont _f7;
            readonly XFont _f8;
            readonly XFont _f9;
            readonly XFont _f14;
            readonly XFont _tableBody;

            public PdfContext(PdfDocument doc, TalepExportRequest req)
            {
                _doc = doc;
                _req = req;
                _dateStr = TalepExportCommon.FormatDocumentDate(req);
                _f7 = new XFont(PdfFontFamily, 7);
                _f8 = new XFont(PdfFontFamily, 8);
                _f9 = new XFont(PdfFontFamily, 9);
                _f14 = new XFont(PdfFontResolver.TitleFontFamily, 14, XFontStyleEx.Bold);
                _tableBody = new XFont(PdfFontFamily, 7);
            }

            double ContentWidth => _page!.Width.Point - 2 * Margin;
            double MaxY => _page!.Height.Point - Margin - FooterReserve;

            double TableCellInnerWidth(int colIndex) =>
                Math.Max(8, _colW[colIndex] - 2 * TableCellPadH);

            string GetTableCellText(TalepPdfColumn col, TalepLineItem line, int siraNo, int colIndex)
            {
                double innerW = TableCellInnerWidth(colIndex);

                string text = col == TalepPdfColumn.Sira
                    ? siraNo.ToString()
                    : TalepExportCommon.IsCenteredTableColumn(col)
                        ? TalepExportCommon.TableCellCentered(col, line)
                        : TalepExportCommon.TableCellText(col, line, siraNo);

                return WrapTableBodyText(col, text, _tableBody, innerW);
            }

            void FlushTableSegmentVerticals(double bottom)
            {
                if (_colW.Length == 0 || _tableSegmentTop <= 0 || bottom <= _tableSegmentTop)
                    return;
                DrawColumnVerticals(Gfx, Margin, _tableSegmentTop, bottom, _colW);
            }

            public void DisposeGfx() => _gfx?.Dispose();

            void NewPage(bool continuation)
            {
                _gfx?.Dispose();
                _page = _doc.AddPage();
                _page.Size = PageSize.A4;
                _page.Orientation = PageOrientation.Portrait;
                _gfx = XGraphics.FromPdfPage(_page);
                _gfx.DrawRectangle(PageBackground, 0, 0, _page.Width.Point, _page.Height.Point);
                _y = continuation ? Margin + ContinuationHeaderReserve : Margin;
                _tableHeaderDrawnOnPage = 0;

                if (!continuation)
                    DrawMainHeader();
            }

            void DrawMainHeader()
            {
                var g = _gfx!;
                var page = _page!;
                double left = Margin;
                double top = _y;

                TryDrawLogo(g, _req.LogoBase64, new XRect(left, top, LogoWidth, LogoHeight));

                double titleWidth = MeasureTextWidth(DocumentTitle, _f14);
                double titleX = (page.Width.Point - titleWidth) / 2;
                DrawSectionTitleString(g, DocumentTitle, _f14, new XSolidBrush(FormText), new XPoint(titleX, top + 12));

                _y = Math.Max(top + LogoHeight, top + 28) + 10;

                var textBrush = new XSolidBrush(FormText);
                var labelBrush = new XSolidBrush(FormText);
                const double labelW = 118;
                const double rowSingleH = 11;

                string Display(string? s) => TalepExportCommon.Display(s);
                string pozBirim = string.Join(" / ",
                    new[] { Display(_req.Pozisyon), Display(_req.Birim) }.Where(s => s != "—"));
                if (pozBirim.Length == 0) pozBirim = "—";

                double leftColX = left;
                double rightColX = 0;
                double valWLeft = 0;
                double valWRight = 0;
                double halfColW = 0;
                double yL = _y;
                double yR = _y;

                void SetColumns(double areaLeft, double areaWidth, double gutter)
                {
                    double half = (areaWidth - gutter) / 2;
                    halfColW = half;
                    leftColX = areaLeft;
                    rightColX = areaLeft + half + gutter;
                    valWLeft = half - labelW - 4;
                    valWRight = half - labelW - 4;
                }

                void DrawField(double colX, double rowTop, string label, string value, double valueMaxW, double wrapMaxH,
                    out double rowH, double fieldLabelW = labelW, bool valueOnLastLabelLine = false)
                {
                    var v = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
                    double labelWrapW = fieldLabelW - 2;
                    string wrappedLabel = valueOnLastLabelLine
                        ? WrapFormFieldLabel(label, _f8, labelWrapW)
                        : label;
                    double lineH = FormLineHeight(_f8);
                    int labelLines = valueOnLastLabelLine
                        ? CountWrappedLines(wrappedLabel)
                        : 1;
                    double labelH = valueOnLastLabelLine
                        ? labelLines * lineH
                        : MeasureTextFormatterHeight(label, _f8, labelWrapW, wrapMaxH);
                    double valueTop = valueOnLastLabelLine
                        ? rowTop + (labelLines - 1) * lineH
                        : rowTop;
                    double valueH = valueOnLastLabelLine
                        ? lineH
                        : MeasureTextFormatterHeight(v, _f8, valueMaxW, wrapMaxH);
                    rowH = Math.Max(Math.Max(labelH, valueTop + valueH - rowTop), rowSingleH);
                    DrawFakeBoldWrappedClipped(g, wrappedLabel, _f8, labelBrush,
                        new XRect(colX, rowTop, labelWrapW, rowH), XParagraphAlignment.Left);
                    DrawTextWrappedClipped(g, v, _f8, textBrush,
                        new XRect(colX + fieldLabelW, valueTop, valueMaxW, valueH), XParagraphAlignment.Left);
                }

                void PairRow(string leftLabel, string leftValue, string rightLabel, string rightValue,
                    double leftWrapMaxH = 36, double rightWrapMaxH = 36, double? leftLabelW = null, double? rightLabelW = null,
                    bool rightValueOnLastLabelLine = false)
                {
                    double rowTop = Math.Max(yL, yR);
                    double hL = rowSingleH;
                    if (!string.IsNullOrEmpty(leftLabel))
                    {
                        double lw = leftLabelW ?? labelW;
                        DrawField(leftColX, rowTop, leftLabel, leftValue, valWLeft, leftWrapMaxH, out hL, lw);
                    }

                    double hR = rowSingleH;
                    if (!string.IsNullOrEmpty(rightLabel))
                    {
                        double rw = rightLabelW ?? labelW;
                        double rvw = halfColW - rw - 4;
                        DrawField(rightColX, rowTop, rightLabel, rightValue, rvw, rightWrapMaxH, out hR, rw,
                            rightValueOnLastLabelLine);
                    }

                    double rowH = Math.Max(hL, hR);
                    yL = yR = rowTop + rowH + 6;
                }

                // void DrawSectionDivider()
                // {
                //     yL = yR = Math.Max(yL, yR) + 4;
                //     g.DrawLine(LightRulePen, Margin, yL, page.Width.Point - Margin, yL);
                //     yL = yR += 10;
                // }

                const double fullGutter = 16;
                SetColumns(Margin, ContentWidth, fullGutter);

                PairRow("Talep Açan Adı Soyadı:", Display(_req.AdSoyad), "Talep No:", _req.TalepNo, 36, 28);
                PairRow("Pozisyonu / Departmanı:", pozBirim, "Talep Tarihi:", _dateStr, 40, 28);
                // DrawSectionDivider();
                // PairRow("Departman (Cost Center):", Display(_req.Departman), "İstenen Teslim Tarihi:",
                //     TalepExportCommon.FmtLineDateTime(_req.IstenenTeslimTarihi), 48, 28);
                // PairRow("Alım Tipi:", Display(_req.AlimTipi), "Teslim Ambarı:", Display(_req.TeslimAmbari), 36, 36);
                // PairRow("Alım Türü:", Display(_req.AlimTuru), "Talep Önceliği:", Display(_req.TalepOnceligi), 28, 28);
                PairRow(
                    "Şartname gerekli mi?",
                    TalepExportCommon.FormatSartname(_req.SartnameGerekli),
                    string.IsNullOrWhiteSpace(_req.KikMaddesi) ? "" : KikMaddesiFieldLabel,
                    string.IsNullOrWhiteSpace(_req.KikMaddesi)
                        ? ""
                        : $"4734 Sayılı K.İ.K. {Display(_req.KikMaddesi)}",
                    28,
                    56,
                    rightValueOnLastLabelLine: !string.IsNullOrWhiteSpace(_req.KikMaddesi));

                // PairRow("İşin Adı:", Display(_req.IsinAdi), "", "");
                // TalepExportRequest.IsinAdi alanı eklendiğinde yukarıdaki satır aktif edilecek.

                // DrawSectionDivider();
                _y = Math.Max(yL, yR) + 14;
                DrawIntroParagraph();
            }

            void DrawIntroParagraph()
            {
                const double maxH = 80;
                _y += 4;
                double th = MeasureTextFormatterHeight(IntroParagraph, _f8, ContentWidth, maxH, XParagraphAlignment.Left);
                double blockH = Math.Clamp(th + 4, 20, maxH + 8);
                EnsureSpace(blockH + 10);
                DrawTextWrappedClipped(Gfx, IntroParagraph, _f8, new XSolidBrush(FormText),
                    new XRect(Margin, _y, ContentWidth, blockH), XParagraphAlignment.Left);
                _y += blockH + 10;
            }

            void DrawTableSectionTitle()
            {
                EnsureSpace(22);
                const string title = "İHTİYAÇ TABLOSU";
                double titleWidth = MeasureTextWidth(title, _f9);
                double titleX = (_page!.Width.Point - titleWidth) / 2;
                DrawSectionTitleString(Gfx, title, _f9, new XSolidBrush(FormText), new XPoint(titleX, _y));
                _y += 16;
            }

            public void DrawDocument()
            {
                NewPage(false);
                DrawTableSectionTitle();
                DrawTable();
                // DrawTalepNedeni();
                DrawClosingApprovalBlock();
            }

            void EnsureSpace(double h)
            {
                h = Math.Max(0, h);
                int guard = 0;
                while (_y + h > MaxY && guard++ < 200)
                    NewPage(true);
            }

            void DrawTable()
            {
                var lines = _req.Lines;
                if (lines.Count == 0)
                {
                    _gfx!.DrawString("Kalem satırı bulunmamaktadır.", _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
                    _y += 20;
                    return;
                }

                _tableLayout = TalepPdfTableLayout.Build(lines, ContentWidth);
                _colW = _tableLayout.Widths;

                DrawTableHeaderRow();

                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    int sira = i + 1;
                    double rowH = MeasureTableRowHeight(line, sira);

                    if (_y + rowH + 4 > MaxY && _y > _tableSegmentTop + _tableHeaderRowH)
                        FlushTableSegmentVerticals(_y);

                    EnsureSpace(rowH + 4);
                    if (_tableHeaderDrawnOnPage != _doc.PageCount)
                        DrawTableHeaderRow();

                    DrawTableDataRow(sira, line, rowH);
                    _y += rowH;
                    _gfx!.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
                    _y += 2;
                }

                FlushTableSegmentVerticals(_y - 2);
            }

            double MeasureTableRowHeight(TalepLineItem line, int sira)
            {
                var layout = _tableLayout!;

                double H(int colIndex, string text, XParagraphAlignment alignment) =>
                    MeasureTextFormatterHeight(text, _tableBody, TableCellInnerWidth(colIndex), TableCellWrapMaxHeight, alignment);

                double hm = 0;
                for (int i = 0; i < layout.Columns.Length; i++)
                {
                    var col = layout.Columns[i];
                    var alignment = TalepExportCommon.IsCenteredTableColumn(col)
                        ? XParagraphAlignment.Center
                        : XParagraphAlignment.Left;
                    string text = GetTableCellText(col, line, sira, i);
                    hm = Math.Max(hm, H(i, text, alignment));
                }

                double numericRow = Math.Max(_tableBody.Size * 1.35, 11);
                return Math.Clamp(
                    Math.Max(numericRow, hm + 2 * TableCellPadV),
                    TableRowMinHeight,
                    TableRowMaxHeight);
            }

            double MeasureTableHeaderRowHeight()
            {
                const double minH = 10;
                const double maxH = 16;
                var layout = _tableLayout!;
                double h = minH;
                for (int i = 0; i < layout.Headers.Length; i++)
                {
                    var align = TalepExportCommon.IsCenteredTableColumn(layout.Columns[i])
                        ? XParagraphAlignment.Center
                        : XParagraphAlignment.Left;
                    var text = PrepareHeaderText(layout.Headers[i], _tableBody, TableCellInnerWidth(i));
                    double textH = MeasureTextFormatterHeight(
                        text, _tableBody, TableCellInnerWidth(i), 18, align);
                    h = Math.Max(h, textH + 2 * TableHeaderCellPadV);
                }

                return Math.Min(maxH, Math.Ceiling(h));
            }

            void DrawTableHeaderRow()
            {
                _tableHeaderRowH = MeasureTableHeaderRowHeight();
                EnsureSpace(_tableHeaderRowH + 8);
                var page = _page!;
                var layout = _tableLayout!;
                double x = Margin;
                double y = _y;
                Gfx.DrawRectangle(TableHeaderFill, Margin, y, ContentWidth, _tableHeaderRowH);
                Gfx.DrawLine(LightRulePen, Margin, y, page.Width.Point - Margin, y);
                for (int i = 0; i < layout.Headers.Length; i++)
                {
                    DrawTableHeaderCell(Gfx, layout.Columns[i], layout.Headers[i], x, y, _colW[i], _tableHeaderRowH, _tableBody);
                    x += _colW[i];
                }

                Gfx.DrawLine(LightRulePen, Margin, y + _tableHeaderRowH, page.Width.Point - Margin, y + _tableHeaderRowH);
                _tableSegmentTop = y;
                _y += _tableHeaderRowH;
                _tableHeaderDrawnOnPage = _doc.PageCount;
            }

            void DrawTableDataRow(int sira, TalepLineItem line, double rowH)
            {
                var layout = _tableLayout!;
                double x = Margin;
                double y = _y;
                var rowBrush = sira % 2 == 0 ? TableRowAltFill : TableRowFill;
                Gfx.DrawRectangle(rowBrush, Margin, y, ContentWidth, rowH);
                var textBrush = new XSolidBrush(FormText);

                for (int i = 0; i < layout.Columns.Length; i++)
                {
                    var col = layout.Columns[i];
                    var cell = new XRect(
                        x + TableCellPadH,
                        y + TableCellPadV,
                        _colW[i] - 2 * TableCellPadH,
                        rowH - 2 * TableCellPadV);

                    var alignment = TalepExportCommon.IsCenteredTableColumn(col)
                        ? XParagraphAlignment.Center
                        : XParagraphAlignment.Left;
                    var text = GetTableCellText(col, line, sira, i);

                    DrawTableBodyCell(Gfx, text, _tableBody, textBrush, cell, alignment);
                    x += _colW[i];
                }
            }

            void DrawTalepNedeni()
            {
                var text = (_req.TalepNedeni ?? "").Trim();
                var hasNedeni = !string.IsNullOrEmpty(text);
                if (hasNedeni || IncludeApprovalSignatures)
                {
                    const double labelRowH = 11;
                    EnsureSpace(labelRowH * 2 + 24);
                    _y += 8;
                    Gfx.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
                    _y += 12;

                    if (hasNedeni)
                    {
                        DrawFakeBoldString(Gfx, "Talep Nedeni", _f8, new XSolidBrush(FormText), new XPoint(Margin, _y));
                        _y += labelRowH;

                        const double maxH = 200;
                        double th = MeasureTextFormatterHeight(text, _f8, ContentWidth, maxH, XParagraphAlignment.Left);
                        double blockH = Math.Clamp(th + 4, 20, maxH + 8);
                        EnsureSpace(blockH + 16);

                        DrawTextWrappedClipped(Gfx, text, _f8, new XSolidBrush(FormText),
                            new XRect(Margin, _y, ContentWidth, blockH), XParagraphAlignment.Left);
                        _y += blockH + 8;
                    }

                    DrawClosingApprovalBlock();
                }
            }

            void DrawClosingApprovalBlock()
            {
                if (IncludeApprovalSignatures)
                {
                    const double lineGap = 4;
                    const double lineH = 13;
                    double step = lineH + lineGap;
                    var depManager = (_req.DepManagerFullName ?? "").Trim();
                    bool hasDepManager = !string.IsNullOrEmpty(depManager);

                    _y += ApprovalBlockTopGap;
                    EnsureSpace(step * (hasDepManager ? 5 : 3) + 20);

                    double halfW = ContentWidth / 2;
                    double leftX = Margin;
                    double rightX = Margin + halfW;
                    var brush = new XSolidBrush(FormText);
                    double y0 = _y;
                    double yEnd;

                    if (hasDepManager)
                    {
                        // Sol: talep eden | Sağ: departman yöneticisi (isimler aynı hizada)
                        Gfx.DrawString(TalepExportCommon.Display(_req.AdSoyad), _f8, brush,
                            new XRect(leftX + 8, y0, halfW - 16, lineH), XStringFormats.TopCenter);
                        Gfx.DrawString(depManager, _f8, brush,
                            new XRect(rightX + 8, y0, halfW - 16, lineH), XStringFormats.TopCenter);

                        Gfx.DrawString(TalepExportCommon.Display(_req.Unvan), _f8, brush,
                            new XRect(leftX + 8, y0 + step, halfW - 16, lineH), XStringFormats.TopCenter);
                        Gfx.DrawString(TalepExportCommon.Display(_req.DepManagerProfession), _f8, brush,
                            new XRect(rightX + 8, y0 + step, halfW - 16, lineH), XStringFormats.TopCenter);

                        // Altta ortada: Olur → Genel Müdür
                        double yGm = y0 + step * 2 + 8;
                        DrawFakeBoldInRect(Gfx, ApprovalOlurLabel, _f8, brush,
                            new XRect(Margin, yGm, ContentWidth, lineH), XStringFormats.TopCenter);
                        Gfx.DrawString(TalepExportCommon.Display(_req.GenelMudurAdi), _f8, brush,
                            new XRect(Margin, yGm + step, ContentWidth, lineH), XStringFormats.TopCenter);
                        Gfx.DrawString(ApprovalGenelMudurTitle, _f8, brush,
                            new XRect(Margin, yGm + step * 2, ContentWidth, lineH), XStringFormats.TopCenter);
                        yEnd = yGm + step * 3;
                    }
                    else
                    {
                        // GM sağda; "Olur" bir satır yukarıda, isimler aynı hizada.
                        DrawFakeBoldInRect(Gfx, ApprovalOlurLabel, _f8, brush,
                            new XRect(rightX + 8, y0, halfW - 16, lineH), XStringFormats.TopCenter);

                        double yNames = y0 + step;
                        Gfx.DrawString(TalepExportCommon.Display(_req.AdSoyad), _f8, brush,
                            new XRect(leftX + 8, yNames, halfW - 16, lineH), XStringFormats.TopCenter);
                        Gfx.DrawString(TalepExportCommon.Display(_req.GenelMudurAdi), _f8, brush,
                            new XRect(rightX + 8, yNames, halfW - 16, lineH), XStringFormats.TopCenter);

                        double yTitles = y0 + step * 2;
                        Gfx.DrawString(TalepExportCommon.Display(_req.Unvan), _f8, brush,
                            new XRect(leftX + 8, yTitles, halfW - 16, lineH), XStringFormats.TopCenter);
                        Gfx.DrawString(ApprovalGenelMudurTitle, _f8, brush,
                            new XRect(rightX + 8, yTitles, halfW - 16, lineH), XStringFormats.TopCenter);
                        yEnd = y0 + step * 3;
                    }

                    _y = yEnd + 12;
                }
            }
        }
    }
}