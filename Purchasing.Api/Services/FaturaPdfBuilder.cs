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

namespace Purchasing.Api.Services;

/// <summary>CSP fatura formundan üretilen PDF (PdfSharp 6).</summary>
public static class FaturaPdfBuilder
{
    static readonly object PdfFontResolverLock = new();

    const double Margin = 40;
    const double FooterReserve = 30;
    const double TableHeaderRowH = 26;
    const double PaymentHeaderRowH = 22;

    static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
    static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
    static readonly XPen RulePen = new(XColor.FromArgb(255, 26, 26, 26), 0.85);
    static readonly XPen LightRulePen = new(XColor.FromArgb(255, 190, 190, 190), 0.35);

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

    public static byte[] ToByteArray(FaturaExportRequest request)
    {
        using var ms = new MemoryStream();
        Write(request, ms);
        return ms.ToArray();
    }

    public static void Write(FaturaExportRequest request, Stream stream)
    {
        EnsurePdfFontResolver();

        var doc = new PdfDocument();
        doc.Info.Title = $"Fatura Belgesi — {request.FaturaBelgeNo}".Trim();

        var ctx = new PdfContext(doc, request);
        ctx.DrawDocument();
        ctx.DisposeGfx();

        AppendFooters(doc, request);

        doc.Save(stream, false);
    }

    static void AppendFooters(PdfDocument doc, FaturaExportRequest req)
    {
        int total = doc.PageCount;
        var font = new XFont("Arial", 7.5);
        var brush = new XSolidBrush(MutedColor);
        var dateStr = FaturaExportCommon.FormatDocumentDate(req, DateTime.Today);
        for (int i = 0; i < total; i++)
        {
            var page = doc.Pages[i];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            double w = page.Width.Point;
            double h = page.Height.Point;
            string left = $"Belge no: {req.FaturaBelgeNo}    ·    {dateStr}";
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
        double h = tf.LayoutRectangle.Height;
        if (h <= 0 || double.IsNaN(h) || double.IsInfinity(h))
            h = font.Size * 1.15;
        if (h >= maxHeight * 0.82)
            h = HeuristicWrappedHeight(text, font, maxWidth, maxHeight);
        return Math.Clamp(h + 2, font.Size * 1.05, maxHeight);
    }

    static double HeuristicWrappedHeight(string text, XFont font, double maxWidth, double maxHeight)
    {
        double approxCharW = Math.Max(font.Size * 0.48, 3.5);
        int charsPerLine = Math.Max(4, (int)(maxWidth / approxCharW));
        int lines = Math.Max(1, (int)Math.Ceiling(text.Length / (double)charsPerLine));
        double lineH = font.Size * 1.28;
        return Math.Min(lines * lineH, maxHeight);
    }

    static void DrawTextWrapped(XGraphics g, string? text, XFont font, XBrush brush, XRect rect,
        XParagraphAlignment alignment = XParagraphAlignment.Left)
    {
        text ??= "";
        var tf = new XTextFormatter(g);
        tf.Alignment = alignment;
        tf.DrawString(text, font, brush, rect, XStringFormats.TopLeft);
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

    static void DrawCellCenterClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect cellRect)
    {
        text ??= "";
        if (string.IsNullOrEmpty(text)) return;
        var gs = g.Save();
        try
        {
            g.IntersectClip(cellRect);
            g.DrawString(text, font, brush, cellRect, XStringFormats.TopCenter);
        }
        finally
        {
            g.Restore(gs);
        }
    }

    static void DrawTableHeaderCell(XGraphics g, string text, double x, double y, double wCol, double hCell, XFont headFont)
        => PdfCellDrawing.DrawTableHeaderCell(g, text, x, y, wCol, hCell, headFont, new XSolidBrush(FormText));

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

    static bool TryDrawLogo(XGraphics g, string? logoBase64, XRect bounds)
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
        readonly FaturaExportRequest _req;
        readonly string _dateStr;
        readonly string _paraBirimi;
        PdfPage? _page;
        XGraphics? _gfx;
        double _y;
        int _linesHeaderDrawnOnPage;
        int _paymentHeaderDrawnOnPage;
        int _paymentTitleDrawnOnPage;
        double _linesTableSegmentTop;
        double[] _lineColW = Array.Empty<double>();
        double[] _lineColLeft = Array.Empty<double>();
        double[] _payColW = Array.Empty<double>();
        double[] _payColLeft = Array.Empty<double>();
        double _paymentGridTop;

        XGraphics Gfx => _gfx!;

        readonly XFont _f8;
        readonly XFont _f8Bold;
        readonly XFont _f9Bold;
        readonly XFont _f15Bold;
        readonly XFont _tableBody;
        readonly XFont _tableHead;

        public PdfContext(PdfDocument doc, FaturaExportRequest req)
        {
            _doc = doc;
            _req = req;
            _dateStr = FaturaExportCommon.FormatDocumentDate(req, DateTime.Today);
            _paraBirimi = FaturaExportCommon.ResolveParaBirimi(req);
            _f8 = new XFont("Arial", 8);
            _f8Bold = new XFont("Arial", 8, XFontStyleEx.Bold);
            _f9Bold = new XFont("Arial", 9, XFontStyleEx.Bold);
            _f15Bold = new XFont("Arial", 15, XFontStyleEx.Bold);
            _tableBody = new XFont("Arial", 7);
            _tableHead = new XFont("Arial", 7, XFontStyleEx.Bold);
        }

        double ContentWidth => _page!.Width.Point - 2 * Margin;
        double MaxY => _page!.Height.Point - Margin - FooterReserve;

        public void DisposeGfx() => _gfx?.Dispose();

        void NewPage(bool continuation)
        {
            _gfx?.Dispose();
            _page = _doc.AddPage();
            _page.Size = PageSize.A4;
            _page.Orientation = PageOrientation.Landscape;
            _gfx = XGraphics.FromPdfPage(_page);
            _y = Margin;
            _linesHeaderDrawnOnPage = 0;
            _paymentHeaderDrawnOnPage = 0;
            _paymentTitleDrawnOnPage = 0;

            if (continuation)
            {
                var g = _gfx;
                string stripe = $"Fatura belgesi (devam)  ·  No: {_req.FaturaBelgeNo}  ·  {_dateStr}";
                g.DrawString(stripe, _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
                _y += 18;
                g.DrawLine(RulePen, Margin, _y, _page.Width.Point - Margin, _y);
                _y += 12;
            }
            else
            {
                DrawMainHeader();
            }
        }

        void DrawMainHeader()
        {
            var g = _gfx!;
            var page = _page!;
            double left = Margin;
            double top = _y;

            const double logoW = 168;
            const double logoH = 76;
            TryDrawLogo(g, _req.LogoBase64, new XRect(left, top, logoW, logoH));

            double titleX = left + logoW + 18;
            double titleY = top + 10;
            g.DrawString("FATURA BELGESİ", _f15Bold, new XSolidBrush(FormText), new XPoint(titleX, titleY));
            g.DrawString(
                "Satın alma fatura kayıt belgesi",
                _f8,
                new XSolidBrush(MutedColor),
                new XPoint(titleX, titleY + 22));

            _y = top + Math.Max(logoH, 52) + 14;
            g.DrawLine(RulePen, Margin, _y, page.Width.Point - Margin, _y);
            _y += 10;

            var textBrush = new XSolidBrush(FormText);
            var labelBrush = new XSolidBrush(FormText);
            const double gutter = 16;
            double third = (ContentWidth - 2 * gutter) / 3;
            double col1X = Margin;
            double col2X = Margin + third + gutter;
            double col3X = Margin + 2 * (third + gutter);
            const double labelW = 78;
            const double rowH = 11;
            double y1 = _y;
            double y2 = _y;
            double y3 = _y;

            void ColPair(int col, ref double y, string label, string? value)
            {
                if (!FaturaExportCommon.HasText(value))
                    return;
                double x = col switch
                {
                    1 => col1X,
                    2 => col2X,
                    _ => col3X,
                };
                double valW = third - labelW - 4;
                g.DrawString(label, _f8Bold, labelBrush, new XRect(x, y, labelW - 2, rowH), XStringFormats.TopLeft);
                g.DrawString(value!.Trim(), _f8, textBrush, new XRect(x + labelW, y, valW, rowH), XStringFormats.TopLeft);
                y += rowH + 5;
            }

            void DocRow(string noLabel, string? no, string dateLabel, string? dateRaw, string refLabel, string? refVal)
            {
                bool showNo = FaturaExportCommon.HasText(no);
                bool showDate = FaturaExportCommon.HasText(dateRaw);
                bool showRef = FaturaExportCommon.HasText(refVal);
                if (!showNo && !showDate && !showRef)
                    return;

                if (showNo)
                    ColPair(1, ref y1, noLabel, no);
                if (showDate)
                {
                    var d = FaturaExportCommon.FmtDateOnly(dateRaw);
                    if (FaturaExportCommon.HasText(d))
                        ColPair(2, ref y2, dateLabel, d);
                }
                if (showRef)
                    ColPair(3, ref y3, refLabel, refVal);
            }

            DocRow("Fatura No:", _req.FaturaNo, "Fatura Tarihi:", _req.FaturaTarihi, "Sipariş No:", _req.SiparisNo);
            DocRow("Fiş No:", _req.FisNo, "Fiş Tarihi:", _req.FisTarihi, "Teklif Grup No:", _req.TeklifGrupNo);
            DocRow("İrsaliye No:", _req.IrsaliyeNo, "İrsaliye Tarihi:", _req.IrsaliyeTarihi, "Teklif No:", _req.TeklifNo);

            _y = Math.Max(y1, Math.Max(y2, y3)) + 4;

            const double halfGutter = 16;
            double half = (ContentWidth - halfGutter) / 2;
            double leftColX = Margin;
            double rightColX = Margin + half + halfGutter;
            double yL = _y;
            double yR = _y;

            g.DrawString("Belge No:", _f8Bold, labelBrush, new XRect(leftColX, yL, labelW - 2, rowH), XStringFormats.TopLeft);
            g.DrawString(_req.FaturaBelgeNo, _f8, textBrush, new XRect(leftColX + labelW, yL, half - labelW - 4, rowH),
                XStringFormats.TopLeft);
            yL += rowH + 5;

            g.DrawString("Tarih:", _f8Bold, labelBrush, new XRect(rightColX, yR, labelW - 2, rowH), XStringFormats.TopLeft);
            g.DrawString(_dateStr, _f8, textBrush, new XRect(rightColX + labelW, yR, half - labelW - 4, rowH),
                XStringFormats.TopLeft);
            yR += rowH + 5;

            string firmaKod = FaturaExportCommon.Display(_req.Firma.Kod);
            g.DrawString("Firma Kodu:", _f8Bold, labelBrush, new XRect(leftColX, yL, labelW - 2, rowH), XStringFormats.TopLeft);
            g.DrawString(firmaKod, _f8, textBrush, new XRect(leftColX + labelW, yL, half - labelW - 4, rowH),
                XStringFormats.TopLeft);
            yL += rowH + 5;

            string firmaAd = FaturaExportCommon.Display(_req.Firma.Ad);
            g.DrawString("Firma Adı:", _f8Bold, labelBrush, new XRect(leftColX, yL, labelW - 2, 40), XStringFormats.TopLeft);
            double th = MeasureTextFormatterHeight(firmaAd, _f8, half - labelW - 4, 48);
            DrawTextWrappedClipped(g, firmaAd, _f8, textBrush,
                new XRect(leftColX + labelW, yL, half - labelW - 4, th), XParagraphAlignment.Left);
            yL += th + 6;

            var yetkiliAd = FaturaExportCommon.FirmaYetkiliAdSoyad(_req.Firma);
            g.DrawString("Firma Yetkilisi:", _f8Bold, labelBrush, new XRect(rightColX, yR, labelW - 2, rowH),
                XStringFormats.TopLeft);
            g.DrawString(yetkiliAd, _f8, textBrush, new XRect(rightColX + labelW, yR, half - labelW - 4, rowH),
                XStringFormats.TopLeft);
            yR += rowH + 5;

            var yetkiliMail = FaturaExportCommon.FirmaYetkiliEmail(_req.Firma);
            g.DrawString("Yetkili E-posta:", _f8Bold, labelBrush, new XRect(rightColX, yR, labelW - 2, rowH),
                XStringFormats.TopLeft);
            g.DrawString(yetkiliMail, _f8, textBrush, new XRect(rightColX + labelW, yR, half - labelW - 4, rowH),
                XStringFormats.TopLeft);
            yR += rowH + 5;

            _y = Math.Max(yL, yR) + 8;
            g.DrawLine(LightRulePen, Margin, _y, page.Width.Point - Margin, _y);
            _y += 14;
        }

        public void DrawDocument()
        {
            NewPage(false);
            DrawLinesTable();
            DrawOdemeTakvimi();
            DrawGenelAciklama();
        }

        void EnsureSpace(double h)
        {
            h = Math.Max(0, h);
            int guard = 0;
            while (_y + h > MaxY && guard++ < 200)
                NewPage(true);
        }

        void FlushLinesTableSegmentVerticals(double bottom)
        {
            if (_lineColW.Length == 0 || _linesTableSegmentTop <= 0 || bottom <= _linesTableSegmentTop)
                return;
            DrawColumnVerticals(Gfx, Margin, _linesTableSegmentTop, bottom, _lineColW);
        }

        XRect LineCellRect(int col, double y, double rowH)
        {
            const double ph = 3;
            const double pv = 2;
            return new XRect(_lineColLeft[col] + ph, y + pv, _lineColW[col] - 2 * ph, rowH - 2 * pv);
        }

        void DrawLinesTable()
        {
            var lines = _req.Lines;
            if (lines.Count == 0)
            {
                _gfx!.DrawString("Kalem satırı bulunmamaktadır.", _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
                _y += 20;
                return;
            }

            double[] ratios =
            {
                0.027, 0.080, 0.063, 0.063, 0.040, 0.058, 0.036, 0.032, 0.062, 0.060, 0.034, 0.046, 0.048, 0.072,
                0.238,
            };
            double sum = ratios.Sum();
            _lineColW = ratios.Select(r => ContentWidth * r / sum).ToArray();
            BuildColumnLeftEdges(_lineColW, out _lineColLeft);

            DrawLinesHeaderRow();

            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                double rowH = MeasureLineRowHeight(line);

                if (_y + rowH + 4 > MaxY && _y > _linesTableSegmentTop + TableHeaderRowH)
                    FlushLinesTableSegmentVerticals(_y);

                EnsureSpace(rowH + 4);
                if (_linesHeaderDrawnOnPage != _doc.PageCount)
                    DrawLinesHeaderRow();

                DrawLineDataRow(i + 1, line, rowH);
                _y += rowH;
                _gfx!.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
                _y += 2;
            }

            DrawLinesGrandTotal(lines);
            FlushLinesTableSegmentVerticals(_y - 2);
        }

        void DrawLinesGrandTotal(IReadOnlyList<FaturaLineItem> lines)
        {
            if (lines.Count == 0) return;

            var sum = lines.Sum(x => x.SatirToplam ?? 0);
            const double totalsRowH = 20;
            var brush = new XSolidBrush(FormText);

            EnsureSpace(totalsRowH + 10);
            double y0 = _y;
            Gfx.DrawLine(new XPen(FormText, 0.95), Margin, y0, _page!.Width.Point - Margin, y0);
            _y += 5;
            double y = _y;

            DrawTextWrappedClipped(Gfx, "TOPLAM", _tableHead, brush,
                new XRect(_lineColLeft[1] + 3, y + 2, _lineColW[1] - 6, totalsRowH - 4), XParagraphAlignment.Left);

            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatMoney(sum), _tableHead, brush,
                LineCellRect(9, y, totalsRowH));
            DrawCellCenterClipped(Gfx, _paraBirimi, _tableHead, brush,
                LineCellRect(10, y, totalsRowH));

            _y = y + totalsRowH + 14;
        }

        double MeasureLineRowHeight(FaturaLineItem line)
        {
            double[] cw = _lineColW;
            const double pad = 3;
            double inner(int i) => Math.Max(8, cw[i] - 2 * pad);
            const double maxH = 220;
            double hKod = MeasureTextFormatterHeight(FaturaExportCommon.Display(line.Kod), _tableBody, inner(1), maxH);
            double hTan = MeasureTextFormatterHeight(FaturaExportCommon.Display(line.Tanim), _tableBody, inner(2), maxH);
            double hTek = MeasureTextFormatterHeight(FaturaExportCommon.Display(line.TeknikTanim), _tableBody, inner(3), maxH);
            double hMar = MeasureTextFormatterHeight(FaturaExportCommon.Display(line.Marka), _tableBody, inner(4), maxH);
            double hMod = MeasureTextFormatterHeight(FaturaExportCommon.Display(line.Model), _tableBody, inner(5), maxH);
            double hTes = PdfCellDrawing.MeasureDateTimeStackHeight(_tableBody);
            double hAck = MeasureTextFormatterHeight(FaturaExportCommon.DisplayCellText(line.SatirAciklamasi), _tableBody,
                inner(14), maxH);
            double hm = Math.Max(hKod, Math.Max(hTan, Math.Max(hTek, Math.Max(hMar, Math.Max(hMod, Math.Max(hTes, hAck))))));
            double numericRow = Math.Max(_tableBody.Size * 1.35, 11);
            return Math.Clamp(Math.Max(numericRow, hm + 2 * pad), 16, 200);
        }

        void DrawLinesHeaderRow()
        {
            EnsureSpace(TableHeaderRowH + 8);
            var page = _page!;
            double y = _y;
            string[] hdr =
            {
                "Sıra No", "Kod", "Tanım", "Teknik Tanım", "Marka", "Model", "Miktar", "Birim", "Birim Fiyat",
                "Toplam Tutar", "Para Birimi", "KDV (%)", "İskonto", "Teslim", "Açıklama",
            };
            for (int i = 0; i < hdr.Length; i++)
                DrawTableHeaderCell(Gfx, hdr[i], _lineColLeft[i], y, _lineColW[i], TableHeaderRowH, _tableHead);

            Gfx.DrawLine(RulePen, Margin, y + TableHeaderRowH, page.Width.Point - Margin, y + TableHeaderRowH);
            _linesTableSegmentTop = y;
            _y += TableHeaderRowH;
            _linesHeaderDrawnOnPage = _doc.PageCount;
        }

        void DrawLineDataRow(int sira, FaturaLineItem line, double rowH)
        {
            double y = _y;
            var textBrush = new XSolidBrush(FormText);
            DrawCellCenterClipped(Gfx, sira.ToString(), _tableBody, textBrush, LineCellRect(0, y, rowH));
            DrawTextWrappedClipped(Gfx, FaturaExportCommon.Display(line.Kod), _tableBody, textBrush,
                LineCellRect(1, y, rowH), XParagraphAlignment.Left);
            DrawTextWrappedClipped(Gfx, FaturaExportCommon.Display(line.Tanim), _tableBody, textBrush,
                LineCellRect(2, y, rowH), XParagraphAlignment.Left);
            DrawTextWrappedClipped(Gfx, FaturaExportCommon.Display(line.TeknikTanim), _tableBody, textBrush,
                LineCellRect(3, y, rowH), XParagraphAlignment.Left);
            DrawTextWrappedClipped(Gfx, FaturaExportCommon.Display(line.Marka), _tableBody, textBrush,
                LineCellRect(4, y, rowH), XParagraphAlignment.Left);
            DrawTextWrappedClipped(Gfx, FaturaExportCommon.Display(line.Model), _tableBody, textBrush,
                LineCellRect(5, y, rowH), XParagraphAlignment.Left);
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatQty(line.Miktar), _tableBody, textBrush,
                LineCellRect(6, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.Display(line.Birim), _tableBody, textBrush,
                LineCellRect(7, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatMoney(line.BirimFiyat), _tableBody, textBrush,
                LineCellRect(8, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatMoney(line.SatirToplam), _tableBody, textBrush,
                LineCellRect(9, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.Display(line.ParaBirimi), _tableBody, textBrush,
                LineCellRect(10, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatPercent(line.KdvYuzde), _tableBody, textBrush,
                LineCellRect(11, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatPercent(line.IskontoYuzde), _tableBody, textBrush,
                LineCellRect(12, y, rowH));
            FaturaExportCommon.FmtGridTeslimLines(line.TeslimTarihi, out var teslimDate, out var teslimTime);
            PdfCellDrawing.DrawCellCenterDateTimeStack(Gfx, teslimDate, teslimTime, _tableBody, textBrush,
                LineCellRect(13, y, rowH));
            DrawTextWrappedClipped(Gfx, FaturaExportCommon.DisplayCellText(line.SatirAciklamasi), _tableBody, textBrush,
                LineCellRect(14, y, rowH), XParagraphAlignment.Left);
        }

        void DrawOdemeTakvimi()
        {
            var rows = _req.OdemeTakvimi;
            if (rows == null || rows.Count == 0)
                return;

            _y += 18;

            double[] ratios = { 0.08, 0.20, 0.14, 0.11, 0.47 };
            double sum = ratios.Sum();
            _payColW = ratios.Select(r => ContentWidth * r / sum).ToArray();
            BuildColumnLeftEdges(_payColW, out _payColLeft);

            _paymentGridTop = 0;

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                double rowH = MeasurePaymentRowHeight(row);
                EnsurePaymentTableSpace(rowH + 4);

                DrawPaymentDataRow(row, rowH);
                _y += rowH;
                Gfx.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
                _y += 2;
            }

            DrawPaymentGrandTotal(rows);

            if (_paymentGridTop > 0)
                DrawColumnVerticals(Gfx, Margin, _paymentGridTop, _y - 2, _payColW);

            _y += 12;
        }

        void EnsurePaymentTableSpace(double rowBlockH)
        {
            const double titleBlockH = 16;
            bool needTitle = _paymentTitleDrawnOnPage != _doc.PageCount;
            bool needHeader = _paymentHeaderDrawnOnPage != _doc.PageCount;
            double need = rowBlockH;
            if (needHeader)
                need += PaymentHeaderRowH + 2;
            if (needTitle)
                need += titleBlockH + 4;
            EnsureSpace(need);

            if (needTitle)
            {
                Gfx.DrawString("Ödeme Takvimi", _f9Bold, new XSolidBrush(FormText), new XPoint(Margin, _y));
                _y += titleBlockH;
                _paymentTitleDrawnOnPage = _doc.PageCount;
            }

            if (needHeader)
                DrawPaymentHeaderRow();
        }

        double MeasurePaymentRowHeight(FaturaOdemeTakvimiItem row)
        {
            const double pad = 3;
            const double minH = 18;
            const double maxH = 120;
            double inner = Math.Max(8, _payColW[4] - 2 * pad);
            double hAck = PdfCellDrawing.MeasureWrappedHeight(Gfx,
                FaturaExportCommon.DisplayCellText(row.Aciklama), _tableBody, inner, maxH);
            return Math.Clamp(Math.Max(minH, hAck + 2 * pad), minH, maxH);
        }

        void DrawPaymentHeaderRow()
        {
            EnsureSpace(PaymentHeaderRowH + 8);
            double y = _y;
            _paymentGridTop = y;
            string[] hdr = { "Sıra No", "Ödeme Tarihi", "Tutar", "Para Birimi", "Açıklama" };
            var headBrush = new XSolidBrush(FormText);
            for (int i = 0; i < hdr.Length - 1; i++)
                PdfCellDrawing.DrawTableHeaderCell(Gfx, hdr[i], _payColLeft[i], y, _payColW[i], PaymentHeaderRowH,
                    _tableHead, headBrush);
            PdfCellDrawing.DrawTableHeaderCellLeft(Gfx, hdr[4], _payColLeft[4], y, _payColW[4], PaymentHeaderRowH,
                _tableHead, headBrush);

            Gfx.DrawLine(RulePen, Margin, y + PaymentHeaderRowH, _page!.Width.Point - Margin, y + PaymentHeaderRowH);
            _y += PaymentHeaderRowH;
            _paymentHeaderDrawnOnPage = _doc.PageCount;
        }

        XRect PaymentCellRect(int col, double y, double rowH)
        {
            const double ph = 3;
            const double pv = 2;
            return new XRect(_payColLeft[col] + ph, y + pv, _payColW[col] - 2 * ph, rowH - 2 * pv);
        }

        void DrawPaymentDataRow(FaturaOdemeTakvimiItem row, double rowH)
        {
            double y = _y;
            var brush = new XSolidBrush(FormText);
            var sira = row.SiraNo.HasValue ? row.SiraNo.Value.ToString() : "—";
            DrawCellCenterClipped(Gfx, sira, _tableBody, brush, PaymentCellRect(0, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FmtLineDateTime(row.OdemeTarihi), _tableBody, brush,
                PaymentCellRect(1, y, rowH));
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatMoney(row.Tutar), _tableBody, brush,
                PaymentCellRect(2, y, rowH));
            DrawCellCenterClipped(Gfx, _paraBirimi, _tableBody, brush, PaymentCellRect(3, y, rowH));
            PdfCellDrawing.DrawCellLeftWrapped(Gfx, FaturaExportCommon.DisplayCellText(row.Aciklama), _tableBody, brush,
                PaymentCellRect(4, y, rowH));
        }

        void DrawPaymentGrandTotal(IReadOnlyList<FaturaOdemeTakvimiItem> rows)
        {
            var sum = rows.Sum(r => r.Tutar ?? 0);
            const double rowH = 18;
            var brush = new XSolidBrush(FormText);

            EnsureSpace(rowH + 8);
            double y0 = _y;
            Gfx.DrawLine(new XPen(FormText, 0.95), Margin, y0, _page!.Width.Point - Margin, y0);
            _y += 4;
            double y = _y;
            DrawTextWrappedClippedVCentered(Gfx, "TOPLAM", _tableHead, brush,
                new XRect(_payColLeft[0] + 3, y + 2, _payColW[0] - 6, rowH - 4), XParagraphAlignment.Left);
            DrawCellCenterClipped(Gfx, FaturaExportCommon.FormatMoney(sum), _tableHead, brush,
                PaymentCellRect(2, y, rowH));
            DrawCellCenterClipped(Gfx, _paraBirimi, _tableHead, brush, PaymentCellRect(3, y, rowH));
            _y = y + rowH + 4;
        }

        void DrawGenelAciklama()
        {
            var text = (_req.GenelAciklama ?? "").Trim();
            if (string.IsNullOrEmpty(text)) return;

            EnsureSpace(28);
            _y += 8;
            Gfx.DrawString("Ek Açıklama", _f9Bold, new XSolidBrush(FormText), new XPoint(Margin, _y));
            _y += 14;

            const double maxH = 200;
            double th = MeasureTextFormatterHeight(text, _f8, ContentWidth, maxH, XParagraphAlignment.Left);
            double blockH = Math.Clamp(th + 4, 20, maxH + 8);
            EnsureSpace(blockH + 16);

            DrawTextWrapped(Gfx, text, _f8, new XSolidBrush(FormText), new XRect(Margin, _y, ContentWidth, blockH),
                XParagraphAlignment.Left);
            _y += blockH + 16;
        }
    }
}
