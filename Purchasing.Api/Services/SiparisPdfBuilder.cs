using System;
using System.IO;
using System.Linq;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>
/// CSP flow’dan çağrılabilir sipariş belgesi PDF’i — belediye / iştirak evrak düzeni (PdfSharp 6).
/// </summary>
public static class SiparisPdfBuilder
{
    static readonly object PdfFontResolverLock = new();

    const double Margin = 40;
    const double FooterReserve = 30;
    const double TableHeaderRowH = 24;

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

    public static byte[] ToByteArray(SiparisExportRequest request)
    {
        using var ms = new MemoryStream();
        Write(request, ms);
        return ms.ToArray();
    }

    public static void Write(SiparisExportRequest request, Stream stream)
    {
        EnsurePdfFontResolver();

        var doc = new PdfDocument();
        doc.Info.Title = $"Sipariş Belgesi — {request.SiparisNo}".Trim();

        var ctx = new PdfContext(doc, request);
        ctx.DrawDocument();
        ctx.DisposeGfx();

        AppendFooters(doc, request);

        doc.Save(stream, false);
    }

    static void AppendFooters(PdfDocument doc, SiparisExportRequest req)
    {
        int total = doc.PageCount;
        var font = new XFont("Arial", 7.5);
        var brush = new XSolidBrush(MutedColor);
        var dateStr = SiparisExportCommon.FormatDocumentDate(req, DateTime.Today);
        for (int i = 0; i < total; i++)
        {
            var page = doc.Pages[i];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            double w = page.Width.Point;
            double h = page.Height.Point;
            string left = $"Belge no: {req.SiparisNo}    ·    {dateStr}";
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

    /// <summary>Çok satırlı metni hücre sınırları içinde tutar (taşmayı keser).</summary>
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

    /// <summary>Sarmalanmış metin — yatay hizaya göre çizilir, blok hücre içinde dikeyde ortalanır.</summary>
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

    /// <summary>Tek satır (veya kısa) metin — hücrede yatay ve dikey ortalı.</summary>
    static void DrawCellCenterClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect cellRect)
    {
        text ??= "";
        if (string.IsNullOrEmpty(text)) return;
        var size = g.MeasureString(text, font);
        double textH = Math.Max(size.Height, font.Size * 1.05);
        double y = cellRect.Y + Math.Max(0, (cellRect.Height - textH) / 2);
        var layout = new XRect(cellRect.X, y, cellRect.Width, textH);
        var gs = g.Save();
        try
        {
            g.IntersectClip(cellRect);
            g.DrawString(text, font, brush, layout, XStringFormats.Center);
        }
        finally
        {
            g.Restore(gs);
        }
    }

    /// <summary>Tablo başlığı — tüm sütunlarda aynı punto (küçültme yok); dar hücrede satır kırar.</summary>
    static void DrawTableHeaderCell(XGraphics g, string text, double x, double y, double wCol, double hCell, XFont headFont)
    {
        const double padH = 3;
        const double padV = 2;
        var clipRect = new XRect(x + padH, y + padV, wCol - 2 * padH, hCell - 2 * padV);
        DrawTextWrappedClippedVCentered(g, text, headFont, new XSolidBrush(FormText), clipRect,
            XParagraphAlignment.Center);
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
        readonly SiparisExportRequest _req;
        readonly string _dateStr;
        PdfPage? _page;
        XGraphics? _gfx;
        double _y;
        int _tableHeaderDrawnOnPage;
        double _tableGridTop;
        double[] _colW = Array.Empty<double>();

        XGraphics Gfx => _gfx!;

        readonly XFont _f7;
        readonly XFont _f8;
        readonly XFont _f8Bold;
        readonly XFont _f15Bold;
        /// <summary>Tablo gövdesi — tek punto, tek aile (Arial 7).</summary>
        readonly XFont _tableBody;
        readonly XFont _tableHead;

        public PdfContext(PdfDocument doc, SiparisExportRequest req)
        {
            _doc = doc;
            _req = req;
            _dateStr = SiparisExportCommon.FormatDocumentDate(req, DateTime.Today);
            _f7 = new XFont("Arial", 7);
            _f8 = new XFont("Arial", 8);
            _f8Bold = new XFont("Arial", 8, XFontStyleEx.Bold);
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
            _tableHeaderDrawnOnPage = 0;

            if (continuation)
            {
                var g = _gfx;
                string stripe = $"Sipariş belgesi (devam)  ·  No: {_req.SiparisNo}  ·  {_dateStr}";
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
            var logoRect = new XRect(left, top, logoW, logoH);
            TryDrawLogo(g, _req.LogoBase64, logoRect);

            double titleX = left + logoW + 18;
            double titleY = top + 10;
            g.DrawString("SİPARİŞ BELGESİ", _f15Bold, new XSolidBrush(FormText), new XPoint(titleX, titleY));
            g.DrawString(
                "Satın alma ve tedarik işlemlerine ilişkin kayıt belgesi",
                _f8,
                new XSolidBrush(MutedColor),
                new XPoint(titleX, titleY + 22));

            _y = top + Math.Max(logoH, 52) + 14;

            g.DrawLine(RulePen, Margin, _y, page.Width.Point - Margin, _y);
            _y += 10;

            var textBrush = new XSolidBrush(FormText);
            var labelBrush = new XSolidBrush(FormText);
            const double gutter = 16;
            double half = (ContentWidth - gutter) / 2;
            double leftColX = Margin;
            double rightColX = Margin + half + gutter;
            const double labelW = 82;
            const double rowSingleH = 11;
            double yL = _y;
            double yR = _y;

            void PairLeft(string label, string value, bool wrap, double valueMaxW, double wrapMaxH)
            {
                double rowTop = yL;
                g.DrawString(label, _f8Bold, labelBrush,
                    new XRect(leftColX, rowTop, labelW - 2, wrap ? wrapMaxH : rowSingleH), XStringFormats.TopLeft);
                var v = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
                if (!wrap)
                {
                    g.DrawString(v, _f8, textBrush,
                        new XRect(leftColX + labelW, rowTop, valueMaxW, rowSingleH), XStringFormats.TopLeft);
                    yL = rowTop + rowSingleH + 5;
                }
                else
                {
                    double h = MeasureTextFormatterHeight(v, _f8, valueMaxW, wrapMaxH);
                    h = Math.Max(h, rowSingleH);
                    DrawTextWrappedClipped(g, v, _f8, textBrush,
                        new XRect(leftColX + labelW, rowTop, valueMaxW, h), XParagraphAlignment.Left);
                    yL = rowTop + h + 6;
                }
            }

            void PairRight(string label, string value, bool wrap, double valueMaxW, double wrapMaxH)
            {
                double rowTop = yR;
                g.DrawString(label, _f8Bold, labelBrush,
                    new XRect(rightColX, rowTop, labelW - 2, wrap ? wrapMaxH : rowSingleH), XStringFormats.TopLeft);
                var v = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
                if (!wrap)
                {
                    g.DrawString(v, _f8, textBrush,
                        new XRect(rightColX + labelW, rowTop, valueMaxW, rowSingleH), XStringFormats.TopLeft);
                    yR = rowTop + rowSingleH + 5;
                }
                else
                {
                    double h = MeasureTextFormatterHeight(v, _f8, valueMaxW, wrapMaxH);
                    h = Math.Max(h, rowSingleH);
                    DrawTextWrappedClipped(g, v, _f8, textBrush,
                        new XRect(rightColX + labelW, rowTop, valueMaxW, h), XParagraphAlignment.Left);
                    yR = rowTop + h + 6;
                }
            }

            double valWLeft = half - labelW - 4;
            double valWRight = half - labelW - 4;

            PairLeft("Sipariş No:", _req.SiparisNo, false, valWLeft, 20);
            PairRight("Tarih:", _dateStr, false, valWRight, 20);

            PairLeft("Teklif No:", SiparisExportCommon.Display(_req.TeklifNo), false, valWLeft, 20);
            yL = yR = Math.Max(yL, yR);

            string unvan = SiparisExportCommon.Display(_req.Firma.Ad);
            var kod = (_req.Firma.Kod ?? "").Trim();
            string firmaGosterim = string.IsNullOrEmpty(kod) ? unvan : $"{unvan}  ({kod})";
            PairLeft("Tedarikçi:", firmaGosterim, true, valWLeft, 56);

            PairRight("Yetkili:", SiparisExportCommon.Display(_req.Firma.Yetkili), true, valWRight, 56);

            _y = Math.Max(yL, yR) + 8;
            g.DrawLine(LightRulePen, Margin, _y, page.Width.Point - Margin, _y);
            _y += 14;
        }

        public void DrawDocument()
        {
            NewPage(false);
            DrawTable();
            DrawGenelAciklama();
            DrawSabitMetin();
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

            // Açıklama daraltıldı (sarma); Kod/Tanım genişletildi — toplam 1.0
            // KDV / İskonto başlıkları ("KDV(%)", "İskonto(%)") dar sütunda kırpılmasın diye 8–9 geniş tutulur.
            double[] ratios =
            {
                0.028, 0.092, 0.118, 0.050, 0.050, 0.040, 0.036, 0.078, 0.052, 0.066, 0.084, 0.054, 0.252,
            };
            double sum = ratios.Sum();
            _colW = ratios.Select(r => ContentWidth * r / sum).ToArray();

            DrawTableHeaderRow();
            _tableGridTop = _y - TableHeaderRowH;

            int tableStartPage = _doc.PageCount;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                int sira = i + 1;
                double rowH = MeasureTableRowHeight(line);
                EnsureSpace(rowH + 4);
                if (_tableHeaderDrawnOnPage != _doc.PageCount)
                    DrawTableHeaderRow();

                DrawTableDataRow(sira, line, rowH);
                _y += rowH;
                _gfx!.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
                _y += 2;
            }

            DrawTableGrandTotals(lines);

            double tableBottom = _y - 2;

            if (_doc.PageCount == tableStartPage)
                DrawColumnVerticals(Gfx, Margin, _tableGridTop, tableBottom, _colW);
        }

        void DrawTableGrandTotals(System.Collections.Generic.IReadOnlyList<SiparisLineItem> lines)
        {
            if (lines.Count == 0) return;

            var sums = lines
                .GroupBy(l =>
                {
                    var p = (l.ParaBirimi ?? "").Trim();
                    return string.IsNullOrEmpty(p) ? "TRY" : p;
                })
                .Select(g => (Code: g.Key, Sum: g.Sum(x => x.SatirToplam ?? 0)))
                .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();

            const double totalsRowH = 20;
            var brush = new XSolidBrush(FormText);

            foreach (var s in sums)
            {
                EnsureSpace(totalsRowH + 10);
                double y0 = _y;
                Gfx.DrawLine(new XPen(FormText, 0.95), Margin, y0, _page!.Width.Point - Margin, y0);
                _y += 5;
                double y = _y;
                double x = Margin;

                x += _colW[0];
                DrawTextWrappedClippedVCentered(Gfx, "TOPLAM", _tableHead, brush,
                    new XRect(x + 3, y + 2, _colW[1] - 6, totalsRowH - 4), XParagraphAlignment.Left);
                x += _colW[1];
                string sub = $"({s.Code})";
                DrawTextWrappedClippedVCentered(Gfx, sub, _tableHead, brush,
                    new XRect(x + 3, y + 2, _colW[2] - 6, totalsRowH - 4), XParagraphAlignment.Left);
                x += _colW[2];
                for (int c = 3; c < 10; c++)
                    x += _colW[c];

                string amt = SiparisExportCommon.FormatMoneyWithCurrency(s.Sum, s.Code);
                DrawCellCenterClipped(Gfx, amt, _tableHead, brush, new XRect(x + 1, y + 1, _colW[10] - 2, totalsRowH - 2));

                _y = y + totalsRowH + 4;
            }
        }

        double MeasureTableRowHeight(SiparisLineItem line)
        {
            double[] cw = _colW;
            const double pad = 3;
            double inner(int i) => Math.Max(8, cw[i] - 2 * pad);

            // Sütun başına üst sınır; Açıklama çok satıra yayılabilir
            const double maxH = 220;
            double hKod = MeasureTextFormatterHeight(SiparisExportCommon.Display(line.Kod), _tableBody, inner(1), maxH);
            double hTan = MeasureTextFormatterHeight(SiparisExportCommon.Display(line.Tanim), _tableBody, inner(2), maxH);
            double hMar = MeasureTextFormatterHeight(SiparisExportCommon.Display(line.Marka), _tableBody, inner(3), maxH);
            double hMod = MeasureTextFormatterHeight(SiparisExportCommon.Display(line.Model), _tableBody, inner(4), maxH);
            double hAck = MeasureTextFormatterHeight(SiparisExportCommon.Display(line.SatirAciklamasi), _tableBody,
                inner(12), maxH);
            double hm = Math.Max(hKod, Math.Max(hTan, Math.Max(hMar, Math.Max(hMod, hAck))));
            double numericRow = Math.Max(_tableBody.Size * 1.35, 11);
            return Math.Clamp(Math.Max(numericRow, hm + 2 * pad), 16, 200);
        }

        void DrawTableHeaderRow()
        {
            EnsureSpace(TableHeaderRowH + 8);
            var page = _page!;
            double x = Margin;
            double y = _y;
            string[] hdr =
            {
                "Sıra No", "Kod", "Tanım", "Marka", "Model", "Miktar", "Birim", "Birim Fiyat", "KDV(%)", "İskonto(%)",
                "Toplam Tutar", "Teslim", "Açıklama",
            };
            for (int i = 0; i < hdr.Length; i++)
            {
                DrawTableHeaderCell(Gfx, hdr[i], x, y, _colW[i], TableHeaderRowH, _tableHead);
                x += _colW[i];
            }

            Gfx.DrawLine(RulePen, Margin, y + TableHeaderRowH, page.Width.Point - Margin, y + TableHeaderRowH);
            _y += TableHeaderRowH;
            _tableHeaderDrawnOnPage = _doc.PageCount;
        }

        void DrawTableDataRow(int sira, SiparisLineItem line, double rowH)
        {
            double x = Margin;
            double y = _y;
            var textBrush = new XSolidBrush(FormText);
            var para = string.IsNullOrWhiteSpace(line.ParaBirimi) ? "TRY" : line.ParaBirimi!.Trim();
            const double ph = 3;
            const double pv = 2;
            DrawCellCenterClipped(Gfx, sira.ToString(), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[0] - 2 * ph, rowH - 2 * pv));
            x += _colW[0];
            DrawTextWrappedClippedVCentered(Gfx, SiparisExportCommon.Display(line.Kod), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[1] - 2 * ph, rowH - 2 * pv), XParagraphAlignment.Left);
            x += _colW[1];
            DrawTextWrappedClippedVCentered(Gfx, SiparisExportCommon.Display(line.Tanim), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[2] - 2 * ph, rowH - 2 * pv), XParagraphAlignment.Left);
            x += _colW[2];
            DrawTextWrappedClippedVCentered(Gfx, SiparisExportCommon.Display(line.Marka), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[3] - 2 * ph, rowH - 2 * pv), XParagraphAlignment.Left);
            x += _colW[3];
            DrawTextWrappedClippedVCentered(Gfx, SiparisExportCommon.Display(line.Model), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[4] - 2 * ph, rowH - 2 * pv), XParagraphAlignment.Left);
            x += _colW[4];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.FormatQty(line.Miktar), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[5] - 2 * ph, rowH - 2 * pv));
            x += _colW[5];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.Display(line.Birim), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[6] - 2 * ph, rowH - 2 * pv));
            x += _colW[6];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.FormatMoneyWithCurrency(line.BirimFiyat, para), _tableBody,
                textBrush, new XRect(x + ph, y + pv, _colW[7] - 2 * ph, rowH - 2 * pv));
            x += _colW[7];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.FormatPercent(line.KdvYuzde), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[8] - 2 * ph, rowH - 2 * pv));
            x += _colW[8];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.FormatPercent(line.IskontoYuzde), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[9] - 2 * ph, rowH - 2 * pv));
            x += _colW[9];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.FormatMoneyWithCurrency(line.SatirToplam, para), _tableBody,
                textBrush, new XRect(x + ph, y + pv, _colW[10] - 2 * ph, rowH - 2 * pv));
            x += _colW[10];
            DrawCellCenterClipped(Gfx, SiparisExportCommon.FmtLineDate(line.TeslimTarihi), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[11] - 2 * ph, rowH - 2 * pv));
            x += _colW[11];
            DrawTextWrappedClippedVCentered(Gfx, SiparisExportCommon.Display(line.SatirAciklamasi), _tableBody, textBrush,
                new XRect(x + ph, y + pv, _colW[12] - 2 * ph, rowH - 2 * pv), XParagraphAlignment.Left);
        }

        void DrawGenelAciklama()
        {
            var text = (_req.GenelAciklama ?? "").Trim();
            if (string.IsNullOrEmpty(text)) return;

            EnsureSpace(28);
            _y += 12;
            const double maxH = 200;
            double th = MeasureTextFormatterHeight(text, _f8, ContentWidth, maxH, XParagraphAlignment.Left);
            double blockH = Math.Clamp(th + 4, 20, maxH + 8);
            EnsureSpace(blockH + 16);

            DrawTextWrapped(Gfx, text, _f8, new XSolidBrush(FormText), new XRect(Margin, _y, ContentWidth, blockH),
                XParagraphAlignment.Left);
            _y += blockH + 16;
        }

        void DrawSabitMetin()
        {
            var text = (_req.SabitMetin ?? "").Trim();
            if (string.IsNullOrEmpty(text)) return;

            EnsureSpace(40);
            _y += 6;
            Gfx.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
            _y += 10;

            const double maxH = 220;
            double th = MeasureTextFormatterHeight(text, _f7, ContentWidth, maxH, XParagraphAlignment.Left);
            double blockH = Math.Clamp(th + 6, 24, maxH + 12);
            EnsureSpace(blockH + 12);

            DrawTextWrapped(Gfx, text, _f7, new XSolidBrush(MutedColor), new XRect(Margin, _y, ContentWidth, blockH),
                XParagraphAlignment.Left);
            _y += blockH + 12;
        }
    }
}
