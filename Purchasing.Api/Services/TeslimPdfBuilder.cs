using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services
{
    /// <summary>
    /// Mal Alımı Kabul Tutanağı PDF — Talep/Sipariş ile aynı font, renk ve kompakt tablo stili.
    /// Miktar = kaliteli miktar; kod mal/hizmet metninde tire ile.
    /// </summary>
    public static class TeslimPdfBuilder
    {
        static readonly object PdfFontResolverLock = new object();

        static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;

        const double Margin = 40;
        const double FooterReserve = 30;
        const double LogoWidth = 130;
        const double LogoHeight = 55;
        const double FakeBoldOffset = 0.32;
        const double TableCellPadH = 3;
        const double TableCellPadV = 2;
        const double TableHeaderCellPadV = 1;
        const double TableRowMinHeight = 16;
        const double TableRowMaxHeight = 120;

        // SIRA, KODU, MAL/HİZMET CİNSİ, MİKTAR, BİRİM
        static readonly double[] ColWeight = { 0.06, 0.20, 0.42, 0.16, 0.16 };
        static readonly string[] TableHeaders = { "SIRA", "KODU", "MAL/HİZMET CİNSİ", "MİKTAR", "BİRİM" };

        static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
        static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
        static readonly XPen LightRulePen = new XPen(XColor.FromArgb(255, 190, 190, 190), 0.35);
        static readonly XBrush PageBackground = new XSolidBrush(XColors.White);
        static readonly XBrush TableHeaderFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
        static readonly XBrush TableRowAltFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
        static readonly XBrush TableRowFill = new XSolidBrush(XColors.White);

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

        public static byte[] ToByteArray(TeslimExportRequest request)
        {
            using var ms = new MemoryStream();
            Write(request, ms);
            return ms.ToArray();
        }

        public static void Write(TeslimExportRequest request, Stream stream)
        {
            EnsurePdfFontResolver();
            var doc = new PdfDocument();
            doc.Info.Title = TeslimPdfConstants.DocumentTitle + " — " + (request.BelgeNo ?? "").Trim();

            var ctx = new PdfContext(doc, request);
            ctx.DrawDocument();
            ctx.DisposeGfx();
            AppendFooters(doc, request);
            doc.Save(stream, false);
        }

        static void AppendFooters(PdfDocument doc, TeslimExportRequest req)
        {
            int total = doc.PageCount;
            var font = new XFont(PdfFontFamily, 7.5);
            var brush = new XSolidBrush(MutedColor);
            var dateStr = TeslimExportCommon.FormatDocumentDate(req, DateTime.Today);
            for (int i = 0; i < total; i++)
            {
                var page = doc.Pages[i];
                using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                double w = page.Width.Point;
                double h = page.Height.Point;
                string left = (req.BelgeNo ?? "").Trim() + "    ·    " + dateStr;
                string right = "Sayfa " + (i + 1) + " / " + total;
                gfx.DrawString(left, font, brush,
                    new XRect(Margin, h - Margin - 14, (w - 2 * Margin) * 0.62, 12), XStringFormats.BottomLeft);
                gfx.DrawString(right, font, brush,
                    new XRect(Margin + (w - 2 * Margin) * 0.38, h - Margin - 14, (w - 2 * Margin) * 0.62, 12),
                    XStringFormats.BottomRight);
            }
        }

        static double MeasureTextFormatterHeight(string text, XFont font, double maxWidth, double maxHeight,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            if (string.IsNullOrEmpty(text))
                return Math.Max(font.Size * 1.2, 8);
            if (maxWidth < 8) maxWidth = 8;
            maxHeight = Math.Clamp(maxHeight, 12, 400);
            using var d = new PdfDocument();
            d.AddPage();
            using var gfx = XGraphics.FromPdfPage(d.Pages[0]);
            var tf = new XTextFormatter(gfx) { Alignment = alignment };
            tf.DrawString(text, font, XBrushes.Black, new XRect(0, 0, maxWidth, maxHeight), XStringFormats.TopLeft);
            double hx = tf.LayoutRectangle.Height;
            double heuristic = HeuristicWrappedHeight(text, font, maxWidth, maxHeight);
            if (hx <= 0 || double.IsNaN(hx) || double.IsInfinity(hx) || text.Contains('\n'))
                hx = heuristic;
            else if (hx >= maxHeight * 0.82)
                hx = heuristic;
            else if (MeasureTextWidth(text, font) > maxWidth * 0.92)
                hx = Math.Max(hx, heuristic);
            return Math.Clamp(hx + 2, font.Size * 1.05, maxHeight);
        }

        static double HeuristicWrappedHeight(string text, XFont font, double maxWidth, double maxHeight)
        {
            double approxCharW = Math.Max(font.Size * 0.48, 3.5);
            int charsPerLine = Math.Max(4, (int)(maxWidth / approxCharW));
            int lines = Math.Max(1, (int)Math.Ceiling(text.Length / (double)charsPerLine));
            return Math.Clamp(lines * font.Size * 1.25, font.Size * 1.05, maxHeight);
        }

        static readonly Lazy<XGraphics> SharedMeasureGfx = new Lazy<XGraphics>(() =>
        {
            var doc = new PdfDocument();
            doc.AddPage();
            return XGraphics.FromPdfPage(doc.Pages[0]);
        });

        static double MeasureTextWidth(string text, XFont font) =>
            SharedMeasureGfx.Value.MeasureString(text ?? "", font).Width;

        static List<string> WrapMetaLines(string text, XFont font, double maxWidth)
        {
            var lines = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                lines.Add("—");
                return lines;
            }

            var normalized = TeslimExportCommon.ForPdfSingleLine(text.Trim());
            var words = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var current = "";

            foreach (var word in words)
            {
                var candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
                if (MeasureTextWidth(candidate, font) <= maxWidth * 0.98)
                {
                    current = candidate;
                    continue;
                }

                if (!string.IsNullOrEmpty(current))
                    lines.Add(current);

                current = word;
            }

            if (!string.IsNullOrEmpty(current))
                lines.Add(current);

            return lines.Count > 0 ? lines : new List<string> { "—" };
        }

        static double MeasureMetaWrappedHeight(string text, XFont font, double maxWidth)
        {
            const double lineH = 10.5;
            var lines = WrapMetaLines(text, font, maxWidth);
            return Math.Max(lineH, lines.Count * lineH);
        }

        /// <summary>Üst bilgi değerleri — XTextFormatter tireli metinlerde boş bırakabiliyor; satır satır DrawString.</summary>
        static double DrawMetaValueWrapped(XGraphics g, string text, XFont font, XBrush brush,
            double x, double y, double maxWidth)
        {
            const double lineH = 10.5;
            var lines = WrapMetaLines(text, font, maxWidth);
            for (int i = 0; i < lines.Count; i++)
            {
                g.DrawString(lines[i], font, brush, new XPoint(x, y + i * lineH), XStringFormats.TopLeft);
            }
            return Math.Max(lineH, lines.Count * lineH);
        }

        static void DrawTextWrappedClipped(XGraphics g, string text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            text ??= "";
            var gs = g.Save();
            try
            {
                g.IntersectClip(clipRect);
                var tf = new XTextFormatter(g) { Alignment = alignment };
                tf.DrawString(text, font, brush, clipRect, XStringFormats.TopLeft);
            }
            finally { g.Restore(gs); }
        }

        static void DrawTextWrappedClippedVCentered(XGraphics g, string text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            text ??= "";
            if (string.IsNullOrEmpty(text)) return;
            double textH = Math.Min(MeasureTextFormatterHeight(text, font, clipRect.Width, clipRect.Height), clipRect.Height);
            double yOffset = Math.Max(0, (clipRect.Height - textH) / 2);
            var layoutRect = new XRect(clipRect.X, clipRect.Y + yOffset, clipRect.Width, textH);
            var gs = g.Save();
            try
            {
                g.IntersectClip(clipRect);
                var tf = new XTextFormatter(g) { Alignment = alignment };
                tf.DrawString(text, font, brush, layoutRect, XStringFormats.TopLeft);
            }
            finally { g.Restore(gs); }
        }

        static void DrawCellCenterClipped(XGraphics g, string text, XFont font, XBrush brush, XRect cellRect)
        {
            text ??= "";
            if (string.IsNullOrEmpty(text)) return;
            var gs = g.Save();
            try
            {
                g.IntersectClip(cellRect);
                g.DrawString(text, font, brush, cellRect, XStringFormats.Center);
            }
            finally { g.Restore(gs); }
        }

        static void DrawFakeBoldString(XGraphics g, string text, XFont font, XBrush brush, XPoint point)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            g.DrawString(text, font, brush, new XPoint(point.X + FakeBoldOffset, point.Y), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, point, XStringFormats.TopLeft);
        }

        static void DrawSectionTitleString(XGraphics g, string text, XFont font, XBrush brush, XPoint point)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            const double d = 0.5;
            g.DrawString(text, font, brush, new XPoint(point.X + d, point.Y), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, new XPoint(point.X + d * 0.5, point.Y + 0.12), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, new XPoint(point.X, point.Y + 0.08), XStringFormats.TopLeft);
            g.DrawString(text, font, brush, point, XStringFormats.TopLeft);
        }

        static void DrawFakeBoldWrappedClipped(XGraphics g, string text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            DrawTextWrappedClipped(g, text, font, brush, clipRect, alignment);
            DrawTextWrappedClipped(g, text, font, brush,
                new XRect(clipRect.X + FakeBoldOffset, clipRect.Y, clipRect.Width, clipRect.Height), alignment);
        }

        static bool TryDrawLogo(XGraphics g, string logoBase64, XRect bounds)
        {
            if (string.IsNullOrWhiteSpace(logoBase64)) return false;
            var b64 = logoBase64.Trim();
            if (b64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var idx = b64.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) b64 = b64.Substring(idx + 7).Trim();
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
                g.DrawImage(img, new XRect(bounds.X, bounds.Y + (bounds.Height - ih * s) / 2, iw * s, ih * s));
                return true;
            }
            catch { return false; }
        }

        static void BuildColumnLeftEdges(double[] colW, out double[] colLeft)
        {
            colLeft = new double[colW.Length];
            colLeft[0] = Margin;
            for (int i = 1; i < colW.Length; i++)
                colLeft[i] = colLeft[i - 1] + colW[i - 1];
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

        sealed class PdfContext
        {
            readonly PdfDocument _doc;
            readonly TeslimExportRequest _req;
            readonly string _dateStr;
            PdfPage _page;
            XGraphics _gfx;
            double _y;
            double _contentWidth;
            double _maxY;
            double _tableSegmentTop;
            double[] _colW = Array.Empty<double>();
            double[] _colLeft = Array.Empty<double>();
            double _tableHeaderRowH = 14;
            int _headerDrawnOnPage = -1;

            readonly XFont _f8;
            readonly XFont _f8Bold;
            readonly XFont _f14Bold;
            readonly XFont _tableBody;

            public PdfContext(PdfDocument doc, TeslimExportRequest req)
            {
                _doc = doc;
                _req = req;
                _dateStr = TeslimExportCommon.FormatDocumentDate(req, DateTime.Today);
                _f8 = new XFont(PdfFontFamily, 8);
                _f8Bold = new XFont(PdfFontFamily, 8, XFontStyleEx.Bold);
                _f14Bold = new XFont(PdfFontResolver.TitleFontFamily, 14, XFontStyleEx.Bold);
                _tableBody = new XFont(PdfFontFamily, 7);
            }

            XGraphics Gfx => _gfx;
            double ContentWidth => _contentWidth;
            double MaxY => _maxY;

            public void DisposeGfx() => _gfx?.Dispose();

            public void DrawDocument()
            {
                NewPage(false);
                DrawLinesTable();
            }

            void NewPage(bool continuation)
            {
                _gfx?.Dispose();
                _page = _doc.AddPage();
                _page.Size = PageSize.A4;
                _gfx = XGraphics.FromPdfPage(_page);
                Gfx.DrawRectangle(PageBackground, 0, 0, _page.Width.Point, _page.Height.Point);
                _contentWidth = _page.Width.Point - 2 * Margin;
                _maxY = _page.Height.Point - Margin - FooterReserve;
                _y = Margin;
                _headerDrawnOnPage = -1;
                _tableSegmentTop = _y;

                if (continuation)
                {
                    Gfx.DrawString(
                        TeslimPdfConstants.DocumentTitle + " (devam)  ·  " + (_req.BelgeNo ?? "") + "  ·  " + _dateStr,
                        _f8, new XSolidBrush(MutedColor),
                        new XRect(Margin, _y, ContentWidth, 12), XStringFormats.TopCenter);
                    _y += 18;
                }
                else
                {
                    DrawMainHeader();
                }
            }

            void DrawMainHeader()
            {
                var g = Gfx;
                double top = _y;
                TryDrawLogo(g, _req.LogoBase64, new XRect(Margin, top, LogoWidth, LogoHeight));

                double titleWidth = MeasureTextWidth(TeslimPdfConstants.DocumentTitle, _f14Bold);
                double titleX = (_page.Width.Point - titleWidth) / 2;
                DrawSectionTitleString(g, TeslimPdfConstants.DocumentTitle, _f14Bold, new XSolidBrush(FormText),
                    new XPoint(titleX, top + 12));

                _y = Math.Max(top + LogoHeight, top + 28) + 10;

                var brush = new XSolidBrush(FormText);
                // Tüm satırlarda değerler aynı x'ten başlasın (en uzun etiket: Firma/Depo Adı/Kodu)
                const double labelW = 112;
                const double gutter = 16;
                const double rowSingleH = 11;
                const double rowGap = 6;
                double half = (ContentWidth - gutter) / 2;
                double leftX = Margin;
                double rightX = Margin + half + gutter;
                double valW = half - labelW - 4;
                double yL = _y;
                double yR = _y;

                void DrawField(double colX, double rowTop, string label, string value, out double rowH)
                {
                    var v = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
                    var pdfText = TeslimExportCommon.ForPdfSingleLine(v);
                    DrawFakeBoldString(g, label, _f8Bold, brush, new XPoint(colX, rowTop));

                    if (MeasureTextWidth(pdfText, _f8) <= valW * 0.98)
                    {
                        rowH = rowSingleH;
                        g.DrawString(pdfText, _f8, brush,
                            new XRect(colX + labelW, rowTop, valW, rowH), XStringFormats.TopLeft);
                        return;
                    }

                    rowH = DrawMetaValueWrapped(g, v, _f8, brush, colX + labelW, rowTop, valW);
                    rowH = Math.Max(rowH, rowSingleH);
                }

                void Pair(string leftLabel, string leftValue, string rightLabel, string rightValue)
                {
                    double rowTop = Math.Max(yL, yR);
                    double hL = rowSingleH;
                    if (!string.IsNullOrEmpty(leftLabel))
                        DrawField(leftX, rowTop, leftLabel, leftValue, out hL);
                    double hR = rowSingleH;
                    if (!string.IsNullOrEmpty(rightLabel))
                        DrawField(rightX, rowTop, rightLabel, rightValue, out hR);
                    yL = yR = rowTop + Math.Max(hL, hR) + rowGap;
                }

                Pair("Belge No:", _req.BelgeNo, "Sipariş No:", _req.SiparisNo);

                string depo = TeslimExportCommon.FormatDepoDisplay(_req.DepoKodu, _req.DepoAdi);
                string firma = TeslimExportCommon.FormatNameWithKod(_req.FirmaAdi, _req.FirmaKodu);
                if (TeslimExportCommon.HasText(depo) || TeslimExportCommon.HasText(firma))
                {
                    Pair(
                        TeslimExportCommon.HasText(depo) ? "Depo Adı/Kodu:" : "",
                        depo,
                        TeslimExportCommon.HasText(firma) ? "Firma Adı/Kodu:" : "",
                        firma);
                }

                if (TeslimExportCommon.HasText(_req.IrsaliyeNo) || TeslimExportCommon.HasText(_req.IrsaliyeTarihi))
                {
                    Pair(
                        TeslimExportCommon.HasText(_req.IrsaliyeNo) ? "İrsaliye No:" : "",
                        _req.IrsaliyeNo,
                        TeslimExportCommon.HasText(_req.IrsaliyeTarihi) ? "İrsaliye Tarihi:" : "",
                        TeslimExportCommon.HasText(_req.IrsaliyeTarihi)
                            ? TeslimExportCommon.FmtDateOnly(_req.IrsaliyeTarihi)
                            : "");
                }

                if (TeslimExportCommon.HasText(_req.FaturaNo) || TeslimExportCommon.HasText(_req.FaturaTarihi))
                {
                    Pair(
                        TeslimExportCommon.HasText(_req.FaturaNo) ? "Fatura No:" : "",
                        _req.FaturaNo,
                        TeslimExportCommon.HasText(_req.FaturaTarihi) ? "Fatura Tarihi:" : "",
                        TeslimExportCommon.HasText(_req.FaturaTarihi)
                            ? TeslimExportCommon.FmtDateOnly(_req.FaturaTarihi)
                            : "");
                }

                if (TeslimExportCommon.HasText(_req.FisNo) || TeslimExportCommon.HasText(_req.FisTarihi))
                {
                    Pair(
                        TeslimExportCommon.HasText(_req.FisNo) ? "Fiş No:" : "",
                        _req.FisNo,
                        TeslimExportCommon.HasText(_req.FisTarihi) ? "Fiş Tarihi:" : "",
                        TeslimExportCommon.HasText(_req.FisTarihi)
                            ? TeslimExportCommon.FmtDateOnly(_req.FisTarihi)
                            : "");
                }

                if (TeslimExportCommon.HasText(_req.TeslimTarihi))
                {
                    Pair(
                        "Teslim Tarihi:",
                        TeslimExportCommon.FmtDateTime(_req.TeslimTarihi),
                        "",
                        "");
                }

                _y = Math.Max(yL, yR) + 14;
                DrawIntroParagraph();
            }

            void DrawIntroParagraph()
            {
                const double maxH = 60;
                double th = MeasureTextFormatterHeight(TeslimPdfConstants.IntroParagraph, _f8, ContentWidth, maxH);
                double blockH = Math.Clamp(th + 2, 18, maxH + 4);
                EnsureSpace(blockH + 10);
                DrawTextWrappedClipped(Gfx, TeslimPdfConstants.IntroParagraph, _f8, new XSolidBrush(FormText),
                    new XRect(Margin, _y, ContentWidth, blockH));
                _y += blockH + 10;
            }

            void EnsureSpace(double h)
            {
                h = Math.Max(0, h);
                int guard = 0;
                while (_y + h > MaxY && guard++ < 200)
                    NewPage(true);
            }

            XRect CellRect(int col, double y, double rowH)
            {
                return new XRect(
                    _colLeft[col] + TableCellPadH,
                    y + TableCellPadV,
                    _colW[col] - 2 * TableCellPadH,
                    rowH - 2 * TableCellPadV);
            }

            void DrawLinesTable()
            {
                var lines = _req.Lines ?? new List<TeslimLineItem>();
                if (lines.Count == 0)
                {
                    Gfx.DrawString("Kalem satırı bulunmamaktadır.", _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
                    _y += 16;
                    return;
                }

                _colW = ColWeight.Select(w => w * ContentWidth).ToArray();
                BuildColumnLeftEdges(_colW, out _colLeft);
                _tableHeaderRowH = MeasureHeaderHeight();
                DrawHeaderRow();

                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    double rowH = MeasureRowHeight(line);
                    if (_y + rowH + 2 > MaxY && _y > _tableSegmentTop + _tableHeaderRowH)
                        FlushVerticals(_y);
                    EnsureSpace(rowH + 2);
                    if (_headerDrawnOnPage != _doc.PageCount)
                        DrawHeaderRow();
                    DrawDataRow(i + 1, line, rowH);
                    _y += rowH;
                    Gfx.DrawLine(LightRulePen, Margin, _y, _page.Width.Point - Margin, _y);
                }

                FlushVerticals(_y);
            }

            double MeasureHeaderHeight()
            {
                double maxH = 14;
                for (int i = 0; i < TableHeaders.Length; i++)
                {
                    double inner = Math.Max(8, _colW[i] - 2 * TableCellPadH);
                    double h = MeasureTextFormatterHeight(TableHeaders[i], _tableBody, inner, 28);
                    maxH = Math.Max(maxH, h + 2 * TableHeaderCellPadV);
                }
                return Math.Clamp(maxH, 12, 22);
            }

            string MalText(TeslimLineItem line) =>
                TeslimExportCommon.FormatMalHizmetCinsi(line.Tanim, line.TeknikTanim);

            double MeasureRowHeight(TeslimLineItem line)
            {
                double innerKod = Math.Max(8, _colW[1] - 2 * TableCellPadH);
                double innerMal = Math.Max(8, _colW[2] - 2 * TableCellPadH);
                double hKod = MeasureTextFormatterHeight(TeslimExportCommon.Display(line.Kod), _tableBody, innerKod, 48);
                double hMal = MeasureTextFormatterHeight(MalText(line), _tableBody, innerMal, 48);
                double numeric = Math.Max(_tableBody.Size * 1.35, 11);
                return Math.Clamp(Math.Max(numeric, Math.Max(hKod, hMal) + 2 * TableCellPadV), TableRowMinHeight, 48);
            }

            void DrawHeaderRow()
            {
                EnsureSpace(_tableHeaderRowH + 4);
                double y = _y;
                Gfx.DrawRectangle(TableHeaderFill, Margin, y, ContentWidth, _tableHeaderRowH);
                Gfx.DrawLine(LightRulePen, Margin, y, _page.Width.Point - Margin, y);
                Gfx.DrawLine(LightRulePen, Margin, y + _tableHeaderRowH, _page.Width.Point - Margin, y + _tableHeaderRowH);
                var brush = new XSolidBrush(FormText);
                for (int i = 0; i < TableHeaders.Length; i++)
                {
                    var align = (i == 1 || i == 2) ? XParagraphAlignment.Left : XParagraphAlignment.Center;
                    var rect = new XRect(
                        _colLeft[i] + TableCellPadH,
                        y + TableHeaderCellPadV,
                        _colW[i] - 2 * TableCellPadH,
                        _tableHeaderRowH - 2 * TableHeaderCellPadV);
                    DrawFakeBoldWrappedClipped(Gfx, TableHeaders[i], _tableBody, brush, rect, align);
                }
                _tableSegmentTop = y;
                _y = y + _tableHeaderRowH;
                _headerDrawnOnPage = _doc.PageCount;
            }

            void DrawDataRow(int sira, TeslimLineItem line, double rowH)
            {
                double y = _y;
                Gfx.DrawRectangle((sira % 2 == 0) ? TableRowAltFill : TableRowFill, Margin, y, ContentWidth, rowH);
                var brush = new XSolidBrush(FormText);
                DrawCellCenterClipped(Gfx, sira.ToString(TeslimExportCommon.TurkishNumberCulture), _tableBody, brush, CellRect(0, y, rowH));
                DrawTextWrappedClippedVCentered(Gfx, TeslimExportCommon.Display(line.Kod), _tableBody, brush, CellRect(1, y, rowH), XParagraphAlignment.Left);
                DrawTextWrappedClippedVCentered(Gfx, MalText(line), _tableBody, brush, CellRect(2, y, rowH), XParagraphAlignment.Left);
                DrawCellCenterClipped(Gfx, TeslimExportCommon.FormatQty(line.Miktar), _tableBody, brush, CellRect(3, y, rowH));
                DrawCellCenterClipped(Gfx, TeslimExportCommon.Display(line.Birim), _tableBody, brush, CellRect(4, y, rowH));
            }

            void FlushVerticals(double bottom)
            {
                if (_colW.Length == 0 || _tableSegmentTop <= 0 || bottom <= _tableSegmentTop)
                    return;
                DrawColumnVerticals(Gfx, Margin, _tableSegmentTop, bottom, _colW);
            }
        }
    }
}
