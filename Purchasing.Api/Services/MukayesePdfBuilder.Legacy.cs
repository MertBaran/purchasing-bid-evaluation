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
/// Eski “Satın Alma Teklif Değerlendirme ve Karar Formu” PDF çıktısı.
/// Yeni çıktı <see cref="MukayesePdfBuilder"/> — Piyasa Fiyat Araştırma Formu.
/// </summary>
public static class MukayesePdfBuilderLegacy
{

    static readonly object PdfFontResolverLock = new object();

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

    const double Margin = 36;
    const double HeaderBlockH = 40;
    const double FooterReserve = 32;

    static readonly XColor MutedColor = XColor.FromArgb(255, 97, 97, 97);
    static readonly XColor WineRed = XColor.FromArgb(255, 128, 0, 32);
    static readonly XPen LinePen = new(XColor.FromArgb(255, 117, 117, 117), 0.5);
    static readonly XPen LightLinePen = new(XColor.FromArgb(255, 224, 224, 224), 0.25);
    static readonly XPen TableHeaderPen = new(XColor.FromArgb(255, 230, 230, 230), 0.5);

    /// <summary>Seçim eksik satırları (#FFEBEE) — Excel / Word ile uyumlu.</summary>
    static readonly XBrush NoSelectionRowBrush = new XSolidBrush(XColor.FromArgb(255, 255, 235, 238));

    /// <summary>
    /// Geçici sayfada ölçüm — ana PDF’e çizmez (hayalet metin önlenir).
    /// LayoutRectangle bazen tüm maxHeight’i doldurur; bu durumda satır sayısı tahmini kullanılır.
    /// </summary>
    static double MeasureTextFormatterHeight(string text, XFont font, double maxWidth, double maxHeight,
        XParagraphAlignment alignment = XParagraphAlignment.Center)
    {
        if (string.IsNullOrEmpty(text))
            return Math.Max(font.Size * 1.2, 8);
        if (maxWidth < 8)
            maxWidth = 8;
        maxHeight = Math.Clamp(maxHeight, 12, 200);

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

        // Layout tüm dikdörtgeni “doldurduysa” güvenilmez — heuristik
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

    static void DrawTextWrapped(XGraphics g, string text, XFont font, XBrush brush, XRect rect)
    {
        DrawTextWrappedAlignedVerticalCenter(g, text, font, brush, rect, XParagraphAlignment.Center);
    }

    static void DrawTextWrappedAligned(XGraphics g, string text, XFont font, XBrush brush, XRect rect,
        XParagraphAlignment alignment)
    {
        var tf = new XTextFormatter(g);
        tf.Alignment = alignment;
        tf.DrawString(text ?? "", font, brush, rect, XStringFormats.TopLeft);
    }

    /// <summary>
    /// Tablo hücresinde XTextFormatter ile çizilen metni (satır kaydırmalı) dikey ortalar.
    /// </summary>
    static void DrawTextWrappedAlignedVerticalCenter(XGraphics g, string? text, XFont font, XBrush brush, XRect cellRect,
        XParagraphAlignment alignment)
    {
        text ??= "";
        double rowH = cellRect.Height;
        double maxW = Math.Max(8, cellRect.Width - 2);
        if (rowH <= 1 || cellRect.Width < 2)
            return;
        if (string.IsNullOrWhiteSpace(text))
            return;
        double contentH = MeasureTextFormatterHeight(text, font, maxW, rowH, alignment);
        contentH = Math.Min(contentH, rowH);
        double yOff = Math.Max(0, (rowH - contentH) / 2);
        var r = new XRect(cellRect.X, cellRect.Y + yOff, cellRect.Width, contentH);
        DrawTextWrappedAligned(g, text, font, brush, r, alignment);
    }

    /// <summary>Tek satır <see cref="XGraphics.DrawString"/>; hücre yüksekliğine göre dikey ortalar (tablo özet satırları).</summary>
    static void DrawStringVerticalCenterInRect(XGraphics g, string text, XFont font, XBrush brush, XRect cellRect)
    {
        if (string.IsNullOrEmpty(text)) return;
        double h = g.MeasureString(text, font).Height;
        h = Math.Min(h, cellRect.Height);
        double yOff = Math.Max(0, (cellRect.Height - h) / 2);
        g.DrawString(text, font, brush, new XRect(cellRect.X, cellRect.Y + yOff, cellRect.Width, h),
            XStringFormats.Center);
    }

    /// <summary>PDF’te Arial alt kümesinde olmayan sembol (ör. ₺) yerine ISO kod kullan.</summary>
    static string PdfCurrencySuffix(ExportRequest req)
    {
        var code = (req.Currency ?? "").Trim();
        var sym = (req.CurrencySymbol ?? "").Trim();
        if (sym.Length == 0)
            return string.IsNullOrEmpty(code) ? "" : code;
        foreach (var c in sym)
        {
            if (c > 127)
                return string.IsNullOrEmpty(code) ? sym : code;
        }

        return sym;
    }

    public static void Write(ExportRequest request, Stream stream)
    {
        EnsurePdfFontResolver();

        var doc = new PdfDocument();
        doc.Info.Title = "Satın Alma Teklif Değerlendirme ve Karar Formu";

        var ctx = new PdfContext(doc, request);
        ctx.DrawDocument();
        ctx.DisposeGfx();

        AppendFooters(doc);

        doc.Save(stream, false);
    }

    /// <summary>
    /// ExportDebug: (1) font çözümleyici (2) tam PDF bellekte — hangi adımda kırıldığını ayırır.
    /// </summary>
    public static (
        bool FontResolverOk,
        string? FontResolverDetail,
        bool PdfWriteOk,
        long? StreamLengthBytes,
        string? PdfError) RunDiagnostics(ExportRequest request)
    {
        try
        {
            EnsurePdfFontResolver();
        }
        catch (Exception ex)
        {
            return (false, FormatDiagnosticException(ex), false, null, null);
        }

        var resolverName = GlobalFontSettings.FontResolver?.GetType().Name ?? "null";

        try
        {
            using var ms = new MemoryStream();
            Write(request, ms);
            return (true, resolverName, true, ms.Length, null);
        }
        catch (Exception ex)
        {
            return (true, resolverName, false, null, FormatDiagnosticException(ex));
        }
    }

    /// <summary>A4 dikey genişlik (pt) − 2×<see cref="Margin"/> — PdfSharp sürümüne göre <see cref="PageSize"/> API’si değişebilir.</summary>
    static double A4ContentWidthPoints() => 595.276 - 2 * Margin;

    static string FormatDiagnosticException(Exception ex)
    {
        var s = $"{ex.GetType().Name}: {ex.Message}";
        if (ex.InnerException != null)
            s += " | Inner: " + ex.InnerException.Message;
        return s;
    }

    static void AppendFooters(PdfDocument doc)
    {
        int total = doc.PageCount;
        var font = new XFont("Arial", 7);
        var brush = new XSolidBrush(MutedColor);
        for (int i = 0; i < total; i++)
        {
            var page = doc.Pages[i];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            double w = page.Width.Point;
            double h = page.Height.Point;
            var pageRect = new XRect(Margin, h - Margin - 12, w - 2 * Margin, 12);
            gfx.DrawString($"Sayfa {i + 1} / {total}", font, brush, pageRect, XStringFormats.BottomCenter);
        }
    }

    sealed class PdfContext
    {
        readonly PdfDocument _doc;
        readonly ExportRequest _req;
        readonly string _headerValuesLine;
        readonly string _documentMetaLine;
        readonly string _pdfCurrencySuffix;
        PdfPage? _page;
        XGraphics? _gfx;
        double _y;

        readonly XFont _f7;
        readonly XFont _f7Bold;
        readonly XFont _f8;
        readonly XFont _f8Bold;
        readonly XFont _f9;
        readonly XFont _f11Bold;
        /// <summary>Kart tabloları ve Karar Özeti — sığdırma için.</summary>
        readonly XFont _f65;
        readonly XFont _f65Bold;
        readonly XFont _f6;
        readonly XFont _f6Bold;
        readonly string _rateNote;
        readonly double _rateNoteDrawHeight;
        readonly double _headerValuesDrawHeight;

        public PdfContext(PdfDocument doc, ExportRequest req)
        {
            _doc = doc;
            _req = req;
            _headerValuesLine = MukayeseExportCommon.FormatDocumentHeaderValuesLine(req);
            _documentMetaLine = MukayeseExportCommon.FormatDocumentMetaLine(req);
            _pdfCurrencySuffix = PdfCurrencySuffix(req);
            _rateNote = (req.CurrencyExchangeRateNote ?? "").Trim();
            if (string.IsNullOrEmpty(_rateNote))
            {
                _rateNoteDrawHeight = 0;
            }
            else
            {
                var f8m = new XFont("Arial", 8);
                double h = MeasureTextFormatterHeight(_rateNote, f8m, A4ContentWidthPoints(), 80,
                    XParagraphAlignment.Left);
                _rateNoteDrawHeight = Math.Clamp(h, 10, 72);
            }

            var f9m = new XFont("Arial", 9);
            double headerH = MeasureTextFormatterHeight(_headerValuesLine, f9m, A4ContentWidthPoints(), 40,
                XParagraphAlignment.Right);
            _headerValuesDrawHeight = Math.Clamp(headerH, 12, 28);

            _f7 = new XFont("Arial", 7);
            _f7Bold = new XFont("Arial", 7, XFontStyleEx.Bold);
            _f8 = new XFont("Arial", 8);
            _f8Bold = new XFont("Arial", 8, XFontStyleEx.Bold);
            _f9 = new XFont("Arial", 9);
            _f11Bold = new XFont("Arial", 11, XFontStyleEx.Bold);
            _f65 = new XFont("Arial", 6.5);
            _f65Bold = new XFont("Arial", 6.5, XFontStyleEx.Bold);
            _f6 = new XFont("Arial", 6);
            _f6Bold = new XFont("Arial", 6, XFontStyleEx.Bold);
        }

        double ContentWidth => _page!.Width.Point - 2 * Margin;
        double MaxY => _page!.Height.Point - Margin - FooterReserve;

        public void DisposeGfx() => _gfx?.Dispose();

        /// <summary>Hafif dikey kolon çizgileri (sol kenar + her sütun sonu).</summary>
        void DrawColumnVerticals(XGraphics g, double left, double top, double bottom, double[] colWidths)
        {
            if (bottom <= top || colWidths.Length == 0) return;
            double x = left;
            g.DrawLine(LightLinePen, x, top, x, bottom);
            foreach (var w in colWidths)
            {
                x += w;
                g.DrawLine(LightLinePen, x, top, x, bottom);
            }
        }

        /// <summary>"Toplam Tutar (TRY)" başlığını tek satırda sığdırır; gerekirce punto küçültülür.</summary>
        void DrawToplamColumnHeader(XGraphics g, string currencyCode, double x, double y, double wCol, double hCell)
        {
            string full = $"Toplam Tutar ({currencyCode})";
            const double innerPad = 6;
            var f = _f6Bold;
            for (int guard = 0; guard < 14 && g.MeasureString(full, f).Width > wCol - innerPad; guard++)
            {
                double sz = f.Size - 0.5;
                if (sz < 5.0) break;
                f = new XFont("Arial", sz, XFontStyleEx.Bold);
            }

            g.DrawString(full, f, XBrushes.Black, new XRect(x, y, wCol, hCell), XStringFormats.Center);
        }

        /// <summary>Dar sütun başlıkları (ör. İskonto %) taşmasın — gerekirce punto küçültülür.</summary>
        void DrawShrinkingCenteredHeader(XGraphics g, string text, double x, double y, double wCol, double hCell)
        {
            var f = _f6Bold;
            for (int guard = 0; guard < 12 && g.MeasureString(text, f).Width > wCol - 6; guard++)
            {
                double sz = f.Size - 0.5;
                if (sz < 5.0) break;
                f = new XFont("Arial", sz, XFontStyleEx.Bold);
            }

            g.DrawString(text, f, XBrushes.Black, new XRect(x, y, wCol, hCell), XStringFormats.Center);
        }

        /// <summary>Tek satır, ortalı hücre — metin genişlikten taşmasın (Teslim tarihi vb.); gerekirse punto düşer.</summary>
        void DrawStringCenteredCell(XGraphics g, string? text, XFont startFont, XBrush brush, XRect rect, double innerPad = 5)
        {
            text ??= "";
            if (string.IsNullOrEmpty(text)) return;
            if (rect.Width <= innerPad + 2) return;
            var f = startFont;
            var style = startFont.Style;
            for (int guard = 0; guard < 22 && g.MeasureString(text, f).Width > rect.Width - innerPad; guard++)
            {
                double sz = f.Size - 0.5;
                if (sz < 5.0) break;
                f = new XFont("Arial", sz, style);
            }

            g.DrawString(text, f, brush, rect, XStringFormats.Center);
        }

        /// <summary>PDF tablo Teslim hücresi — tarih/saat ayrı satır; her satır hücre genişliğine sığana kadar punto düşer.</summary>
        static void DrawPdfDateCell(XGraphics g, string? text, XFont startFont, XBrush brush, XRect rect, double innerPad = 3)
        {
            text ??= "";
            if (string.IsNullOrWhiteSpace(text)) return;
            if (rect.Width <= innerPad + 2) return;

            var lines = text.Split('\n');
            var f = startFont;
            var style = startFont.Style;
            for (int guard = 0; guard < 22; guard++)
            {
                bool fits = true;
                foreach (var line in lines)
                {
                    if (g.MeasureString(line, f).Width > rect.Width - innerPad)
                    {
                        fits = false;
                        break;
                    }
                }

                if (fits) break;
                double sz = f.Size - 0.5;
                if (sz < 4.5) break;
                f = new XFont("Arial", sz, style);
            }

            double lineH = f.Size * 1.28;
            double blockH = lines.Length * lineH;
            double yStart = rect.Y + Math.Max(0, (rect.Height - blockH) / 2);
            for (var i = 0; i < lines.Length; i++)
            {
                g.DrawString(lines[i], f, brush, new XRect(rect.X, yStart + i * lineH, rect.Width, lineH),
                    XStringFormats.Center);
            }
        }

        void DrawFirmaOzetMiddleHeader(XGraphics g, double x, double y, double wCol, double hCell, XFont startFont)
        {
            const string s = "Malzeme (Kod), Alınacak Birim, Teslim";
            var f = startFont;
            for (int guard = 0; guard < 12 && g.MeasureString(s, f).Width > wCol - 6; guard++)
            {
                double sz = f.Size - 0.5;
                if (sz < 5.0) break;
                f = new XFont("Arial", sz, XFontStyleEx.Bold);
            }

            g.DrawString(s, f, XBrushes.Black, new XRect(x, y, wCol, hCell), XStringFormats.Center);
        }

        void NewPage()
        {
            _gfx?.Dispose();
            _page = _doc.AddPage();
            _page.Size = PageSize.A4;
            _gfx = XGraphics.FromPdfPage(_page);
            _y = Margin;
            DrawPageHeader();
            var headerUsedH = _headerValuesDrawHeight;
            if (_rateNoteDrawHeight > 0)
                headerUsedH += 4 + _rateNoteDrawHeight;
            headerUsedH = Math.Max(headerUsedH, HeaderBlockH);
            _y += headerUsedH + 8;
        }

        void DrawPageHeader()
        {
            if (_gfx == null || _page == null) return;
            var g = _gfx;
            double top = _y;
            DrawTextWrappedAligned(g, _headerValuesLine, _f9, new XSolidBrush(MutedColor),
                new XRect(Margin, top, ContentWidth, _headerValuesDrawHeight),
                XParagraphAlignment.Right);
            if (!string.IsNullOrEmpty(_rateNote) && _rateNoteDrawHeight > 0)
            {
                DrawTextWrappedAligned(g, _rateNote, _f8, new XSolidBrush(MutedColor),
                    new XRect(Margin, top + _headerValuesDrawHeight + 4, ContentWidth, _rateNoteDrawHeight),
                    XParagraphAlignment.Left);
            }
        }

        void EnsureSpace(double h)
        {
            h = Math.Max(0, h);
            int guard = 0;
            while (_y + h > MaxY && guard++ < 120)
                NewPage();
        }

        public void DrawDocument()
        {
            NewPage();
            DrawTitleBlock();

            foreach (var item in _req.Items)
            {
                EnsureSpace(200);
                DrawItemCard(item);
            }

            EnsureSpace(40);
            _gfx!.DrawLine(LinePen, Margin, _y, _page!.Width.Point - Margin, _y);
            _y += 16;
            NewPage();
            DrawOzetSection();
            DrawFirmaOzetTable();
            DrawKararSonucuSection();
        }

        void DrawTitleBlock()
        {
            if (_gfx == null || _page == null) return;
            var g = _gfx;
            const string t = "Satın Alma Teklif Değerlendirme ve Karar Formu";
            double titleH = MeasureTextFormatterHeight(t, _f11Bold, ContentWidth, 64, XParagraphAlignment.Left);
            titleH = Math.Max(titleH, 24);
            DrawTextWrappedAligned(g, t, _f11Bold, XBrushes.Black, new XRect(Margin, _y, ContentWidth, titleH),
                XParagraphAlignment.Left);
            _y += titleH + 6;
            double metaH = MeasureTextFormatterHeight(_documentMetaLine, _f8, ContentWidth, 48,
                XParagraphAlignment.Left);
            metaH = Math.Max(metaH, 12);
            DrawTextWrappedAligned(g, _documentMetaLine, _f8, new XSolidBrush(MutedColor),
                new XRect(Margin, _y, ContentWidth, metaH), XParagraphAlignment.Left);
            _y += metaH + 6;

            _y += 10;
            g.DrawLine(LinePen, Margin, _y, _page.Width.Point - Margin, _y);
            _y += 16;
        }

        double MeasureTitleHeight(string text, double maxW)
        {
            if (string.IsNullOrEmpty(text)) return 18;
            double h = MeasureTextFormatterHeight(text, _f11Bold, maxW, 120, XParagraphAlignment.Left);
            return Math.Clamp(h + 4, 18, 130);
        }

        void DrawItemCard(ExportItem item)
        {
            if (_gfx == null || _page == null) return;
            var g = _gfx;
            const double pad = 12;
            double innerW = ContentWidth - 2 * pad;
            double x0 = Margin;
            double y0 = _y;

            // [7] Toplam / [8] Teslim / [9] Seçim — toplam oran sabit; Teslim dar kalınca tarih taşıyordu
            // [7] Toplam / [8] Teslim / [9] Seçim — Teslim: dd.MM.yyyy + HH:mm iki satır; dar kolonda taşmasın
            double[] colRatios = { 0.16, 1.22, 0.95, 0.45, 0.45, 0.45, 0.50, 0.62, 0.50, 0.30 };
            double sumR = colRatios.Sum();
            double[] cw = colRatios.Select(r => innerW * r / sumR).ToArray();

            var quotes = item.Quotes.OrderBy(q => q.SupplierId).ToList();
            double titleBlockH = MeasureTitleHeight(item.Material, innerW - (!item.SelectedSupplierId.HasValue ? 120 : 0));

            string curForToplam = string.IsNullOrWhiteSpace(_req.Currency)
                ? _pdfCurrencySuffix
                : _req.Currency.Trim();
            const double tableHdrRowH = 26;

            string talepStr = MukayeseExportCommon.DisplayRequestNumbers(item);
            string gerekceText = MukayeseExportCommon.DisplayJustification(item);
            const string metaDot = " · ";
            string metaBlock = string.Join(metaDot, new[]
            {
                $"Kod: {item.Code}",
                $"İhtiyaç: {item.Quantity} {item.Unit}",
                $"İstenen teslim: {MukayeseExportCommon.FmtDate(item.RequestTerminDate)}",
                $"KDV: {MukayeseExportCommon.FmtKdv(item.VatRate)}",
                $"Tipi: {MukayeseExportCommon.DisplayMetaField(item.ItemType)}",
                $"Ana Grubu: {MukayeseExportCommon.DisplayMetaField(item.MainGroup)}",
                $"Alt Grubu: {MukayeseExportCommon.DisplayMetaField(item.SubGroup)}",
                $"Marka: {MukayeseExportCommon.DisplayMetaField(item.Brand)}",
                $"Model: {MukayeseExportCommon.DisplayMetaField(item.Model)}",
            });
            string talepLine = $"Talep No(lar): {talepStr}";

            double metaBlockH = MeasureTextFormatterHeight(metaBlock, _f7, innerW, 200, XParagraphAlignment.Left);
            metaBlockH = Math.Max(metaBlockH, 12);
            double talepH = MeasureTextFormatterHeight(talepLine, _f7, innerW, 40, XParagraphAlignment.Left);
            talepH = Math.Max(talepH, 11);
            const double metaLineGap = 5;

            double tableHeaderH = tableHdrRowH;
            double tableRowsH = 0;
            foreach (var q in quotes)
            {
                string cariCombo = MukayeseExportCommon.FormatCariAdiKodu(q);
                string tn = MukayeseExportCommon.DisplayTeklifTalepNo(q);
                double h0 = MeasureTextFormatterHeight(cariCombo, _f6, cw[1] - 2, 56, XParagraphAlignment.Left);
                double h1 = MeasureTextFormatterHeight(tn, _f6, cw[2] - 2, 56, XParagraphAlignment.Center);
                double hTeslim = MeasureTextFormatterHeight(MukayeseExportCommon.FmtDatePdfCell(q.QuoteTerminDate), _f6,
                    cw[8] - 2, 56, XParagraphAlignment.Center);
                double fh = Math.Max(Math.Max(h0, h1), hTeslim);
                tableRowsH += Math.Max(14, fh + 2);
            }

            double tableH = tableHeaderH + tableRowsH + 2;
            double infoBlockAfterTitle = 6 + metaBlockH + metaLineGap + talepH + 8;
            double gerekceBodyH = MeasureTextFormatterHeight(gerekceText, _f8, innerW - 8, 80, XParagraphAlignment.Left);
            gerekceBodyH = Math.Clamp(gerekceBodyH + 6, 36, 76);
            const double gerekceLabelH = 13;
            const double gapAfterTable = 8;
            const double itemSelectedTotalLineH = 18;
            const double gapBeforeGerekceLabel = 10;
            double gerekceSectionH = gapAfterTable + itemSelectedTotalLineH + gapBeforeGerekceLabel + gerekceLabelH +
                                   gerekceBodyH + 8;

            double boxH = pad * 2 + titleBlockH + infoBlockAfterTitle + tableH + gerekceSectionH + 4;
            {
                double room = Math.Max(0, MaxY - _y - 8);
                boxH = Math.Min(boxH, room);
            }

            EnsureSpace(boxH + 12);

            g.DrawRectangle(new XPen(XColor.FromArgb(255, 117, 117, 117), 0.5), x0, _y, ContentWidth, boxH);

            double cx = x0 + pad;
            double cy = _y + pad;

            if (MukayeseExportCommon.ItemSelectionMissing(item))
            {
                string badge = "SEÇİM YAPILMADI";
                var bw = g.MeasureString(badge, _f8Bold).Width;
                g.DrawString(badge, _f8Bold, new XSolidBrush(WineRed),
                    new XPoint(x0 + ContentWidth - pad - bw, cy));
            }

            var titleRect = new XRect(cx, cy, innerW - (MukayeseExportCommon.ItemSelectionMissing(item) ? 120 : 0), Math.Max(titleBlockH, 18));
            DrawTextWrappedAligned(g, item.Material, _f11Bold, XBrushes.Black, titleRect, XParagraphAlignment.Left);
            cy += titleBlockH + 6;

            DrawTextWrappedAligned(g, metaBlock, _f7, XBrushes.Black, new XRect(cx, cy, innerW, metaBlockH),
                XParagraphAlignment.Left);
            cy += metaBlockH + metaLineGap;
            DrawTextWrappedAligned(g, talepLine, _f7, XBrushes.Black, new XRect(cx, cy, innerW, talepH),
                XParagraphAlignment.Left);
            cy += talepH + 8;

            double tableGridTop = cy;

            string[] hdr =
            {
                "#", "Cari Adı - Kodu", "Teklif No", "Teklif Miktarı", "Alınacak", "Birim Fiyat", "İskonto (%)", "",
                "Teslim", "Seçim",
            };
            double hx = cx;
            double rowY = cy;
            for (int i = 0; i < 10; i++)
            {
                if (i == 7)
                    DrawToplamColumnHeader(g, curForToplam, hx, rowY, cw[i], tableHdrRowH);
                else
                    DrawShrinkingCenteredHeader(g, hdr[i], hx, rowY, cw[i], tableHdrRowH);
                hx += cw[i];
            }

            rowY += tableHdrRowH;
            g.DrawLine(TableHeaderPen, cx, rowY - 2, cx + innerW, rowY - 2);

            bool quoteRowsNeedBg = MukayeseExportCommon.ItemSelectionMissing(item);

            var quoteSıra = 0;
            foreach (var q in quotes)
            {
                quoteSıra++;
                bool sel = MukayeseExportCommon.IsQuoteSelected(item, q.SupplierId);
                string cariCombo = MukayeseExportCommon.FormatCariAdiKodu(q);
                string tn = MukayeseExportCommon.DisplayTeklifTalepNo(q);
                string teslimCell = MukayeseExportCommon.FmtDatePdfCell(q.QuoteTerminDate);
                double rowH = Math.Max(14,
                    Math.Max(
                        Math.Max(
                            MeasureTextFormatterHeight(cariCombo, _f6, cw[1] - 2, 56, XParagraphAlignment.Left),
                            MeasureTextFormatterHeight(tn, _f6, cw[2] - 2, 56, XParagraphAlignment.Center)),
                        MeasureTextFormatterHeight(teslimCell, _f6, cw[8] - 2, 56, XParagraphAlignment.Center)) + 2);
                if (quoteRowsNeedBg)
                    g.DrawRectangle(NoSelectionRowBrush, cx, rowY, innerW, rowH);
                hx = cx;
                DrawStringCenteredCell(g, quoteSıra.ToString(), _f6, XBrushes.Black, new XRect(hx, rowY, cw[0], rowH));
                hx += cw[0];
                DrawTextWrappedAlignedVerticalCenter(g, cariCombo, _f6, XBrushes.Black, new XRect(hx, rowY, cw[1], rowH),
                    XParagraphAlignment.Left);
                hx += cw[1];
                DrawTextWrappedAlignedVerticalCenter(g, tn, _f6, XBrushes.Black, new XRect(hx, rowY, cw[2], rowH),
                    XParagraphAlignment.Center);
                hx += cw[2];
                DrawStringCenteredCell(g, MukayeseExportCommon.FormatQty(q.TeklifMiktari), _f6, XBrushes.Black,
                    new XRect(hx, rowY, cw[3], rowH));
                hx += cw[3];
                DrawStringCenteredCell(g,
                    sel ? MukayeseExportCommon.FormatQty(MukayeseExportCommon.EffectiveAlinacak(q)) : "—",
                    _f6, XBrushes.Black, new XRect(hx, rowY, cw[4], rowH));
                hx += cw[4];
                DrawStringCenteredCell(g, MukayeseExportCommon.FormatMoney(q.UnitPrice), _f6, XBrushes.Black,
                    new XRect(hx, rowY, cw[5], rowH));
                hx += cw[5];
                DrawStringCenteredCell(g, MukayeseExportCommon.FormatIskontoOrani(q.IskontoOrani), _f6, XBrushes.Black,
                    new XRect(hx, rowY, cw[6], rowH));
                hx += cw[6];
                DrawStringCenteredCell(g, MukayeseExportCommon.FormatQuoteRowTotalCell(item, q, sel), _f6, XBrushes.Black,
                    new XRect(hx, rowY, cw[7], rowH));
                hx += cw[7];
                DrawPdfDateCell(g, teslimCell, _f6, XBrushes.Black, new XRect(hx, rowY, cw[8], rowH));
                hx += cw[8];
                DrawStringCenteredCell(g, sel ? "Evet" : "", _f6, XBrushes.Black, new XRect(hx, rowY, cw[9], rowH));
                g.DrawLine(LightLinePen, cx, rowY + rowH, cx + innerW, rowY + rowH);
                rowY += rowH;
            }

            DrawColumnVerticals(g, cx, tableGridTop, rowY, cw);

            double summaryY = rowY + gapAfterTable;
            if (MukayeseExportCommon.ItemSelectionMissing(item))
            {
                DrawTextWrappedAlignedVerticalCenter(
                    g,
                    "Malzeme Toplamı: —",
                    _f8,
                    new XSolidBrush(MutedColor),
                    new XRect(cx, summaryY, innerW, itemSelectedTotalLineH),
                    XParagraphAlignment.Left);
            }
            else
            {
                var itTot = MukayeseExportCommon.SelectedLineTotalForItem(item);
                DrawTextWrappedAlignedVerticalCenter(
                    g,
                    $"Malzeme Toplamı: {MukayeseExportCommon.FormatMoney(itTot)} {curForToplam}",
                    _f8,
                    XBrushes.Black,
                    new XRect(cx, summaryY, innerW, itemSelectedTotalLineH),
                    XParagraphAlignment.Left);
            }

            double gerekceY = summaryY + itemSelectedTotalLineH + gapBeforeGerekceLabel;
            g.DrawString("Gerekçe:", _f8Bold, XBrushes.Black, new XPoint(cx, gerekceY));
            gerekceY += gerekceLabelH;
            DrawTextWrappedAligned(g, gerekceText, _f8, XBrushes.Black, new XRect(cx, gerekceY, innerW, gerekceBodyH),
                XParagraphAlignment.Left);

            _y = y0 + boxH + 12;
        }

        void DrawOzetSection()
        {
            if (_gfx == null || _page == null) return;
            var g = _gfx;
            g.DrawString("Karar Özeti", new XFont("Arial", 11, XFontStyleEx.Bold), XBrushes.Black, new XPoint(Margin, _y));
            _y += 16;
            int totalTeklif = MukayeseExportCommon.CountDistinctSuppliersWithQuotes(_req);
            int gecerliTeklif = MukayeseExportCommon.CountDistinctSelectedSuppliers(_req);
            g.DrawString(
                $"Toplam teklif sayısı: {totalTeklif}     ·     Geçerli teklif sayısı: {gecerliTeklif}",
                _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
            _y += 16;

            // 12 sütun (# + önceki 11); [10] İskonto % — dar kalınca başlık taşıyordu
            double[] ratios = { 0.14, 1.18, 0.88, 0.55, 0.34, 0.72, 0.54, 0.44, 0.46, 0.26, 0.42, 0.46 };
            double sumR = ratios.Sum();
            double tw = ContentWidth;
            double[] cw = ratios.Select(r => tw * r / sumR).ToArray();

            string[] h =
            {
                "#", "Malzeme", "Kod", "İstenen Teslim", "KDV (%)", "Anlaşılan Cari", "Teslim", "İhtiyaç", "Alınacak",
                "Birim", "İskonto (%)", "Toplam Tutar",
            };

            const double ozetHdrH = 22;
            double ozetGridTop = _y;
            double hx = Margin;
            double rowY = _y;
            for (int i = 0; i < 12; i++)
            {
                DrawShrinkingCenteredHeader(g, h[i], hx, rowY, cw[i], ozetHdrH);
                hx += cw[i];
            }

            _y += ozetHdrH;
            g.DrawLine(TableHeaderPen, Margin, _y, _page.Width.Point - Margin, _y);
            _y += 4;

            var ozetSıra = 0;
            foreach (var item in _req.Items)
            {
                void DrawOzetDataRow(ExportQuote? sel, bool missingRow)
                {
                    ozetSıra++;
                    string reqTeslimCell = MukayeseExportCommon.FmtDatePdfCell(item.RequestTerminDate);
                    string quoteTeslimCell = sel == null ? "—" : MukayeseExportCommon.FmtDatePdfCell(sel.QuoteTerminDate);
                    double h0 = MeasureTextFormatterHeight(item.Material, _f65, cw[1] - 2, 72, XParagraphAlignment.Left);
                    double h1 = MeasureTextFormatterHeight(item.Code, _f65, cw[2] - 2, 36);
                    double hReqTeslim = MeasureTextFormatterHeight(reqTeslimCell, _f65, cw[3] - 2, 48, XParagraphAlignment.Center);
                    string cariCell = sel == null ? "—" : MukayeseExportCommon.FormatCariAdiKodu(sel);
                    double h4 = sel == null
                        ? 12
                        : MeasureTextFormatterHeight(cariCell, _f65, cw[5] - 2, 48);
                    double hQuoteTeslim = sel == null
                        ? 12
                        : MeasureTextFormatterHeight(quoteTeslimCell, _f65, cw[6] - 2, 48, XParagraphAlignment.Center);
                    double rowH = Math.Clamp(Math.Max(16, Math.Max(h0, Math.Max(h1, Math.Max(h4, Math.Max(hReqTeslim, hQuoteTeslim)))) + 2), 16, 96);
                    EnsureSpace(rowH + 6);

                    hx = Margin;
                    rowY = _y;
                    if (missingRow)
                        g.DrawRectangle(NoSelectionRowBrush, Margin, rowY, tw, rowH);
                    DrawStringCenteredCell(g, ozetSıra.ToString(), _f65, XBrushes.Black, new XRect(hx, rowY, cw[0], rowH));
                    hx += cw[0];
                    DrawTextWrappedAlignedVerticalCenter(g, item.Material, _f65, XBrushes.Black, new XRect(hx, rowY, cw[1], rowH),
                        XParagraphAlignment.Left);
                    hx += cw[1];
                    DrawTextWrapped(g, item.Code, _f65, XBrushes.Black, new XRect(hx, rowY, cw[2], rowH));
                    hx += cw[2];
                    DrawPdfDateCell(g, reqTeslimCell, _f65, XBrushes.Black, new XRect(hx, rowY, cw[3], rowH));
                    hx += cw[3];
                    DrawStringCenteredCell(g, MukayeseExportCommon.FmtKdv(item.VatRate), _f65, XBrushes.Black,
                        new XRect(hx, rowY, cw[4], rowH));
                    hx += cw[4];
                    if (sel == null)
                    {
                        DrawStringCenteredCell(g, "—", _f65, XBrushes.Black, new XRect(hx, rowY, cw[5], rowH));
                        hx += cw[5];
                        DrawStringCenteredCell(g, "—", _f65, XBrushes.Black, new XRect(hx, rowY, cw[6], rowH));
                        hx += cw[6];
                        DrawStringCenteredCell(g, MukayeseExportCommon.FormatQty(item.Quantity), _f65, XBrushes.Black,
                            new XRect(hx, rowY, cw[7], rowH));
                        hx += cw[7];
                        DrawStringCenteredCell(g, "—", _f65, XBrushes.Black, new XRect(hx, rowY, cw[8], rowH));
                        hx += cw[8];
                        DrawStringCenteredCell(g, item.Unit, _f65, XBrushes.Black, new XRect(hx, rowY, cw[9], rowH));
                        hx += cw[9];
                        DrawStringCenteredCell(g, "—", _f65, XBrushes.Black, new XRect(hx, rowY, cw[10], rowH));
                        hx += cw[10];
                        DrawStringCenteredCell(g, "—", _f65, XBrushes.Black, new XRect(hx, rowY, cw[11], rowH));
                    }
                    else
                    {
                        DrawTextWrapped(g, cariCell, _f65, XBrushes.Black, new XRect(hx, rowY, cw[5], rowH));
                        hx += cw[5];
                        DrawPdfDateCell(g, quoteTeslimCell, _f65, XBrushes.Black, new XRect(hx, rowY, cw[6], rowH));
                        hx += cw[6];
                        DrawStringCenteredCell(g, MukayeseExportCommon.FormatQty(item.Quantity), _f65, XBrushes.Black,
                            new XRect(hx, rowY, cw[7], rowH));
                        hx += cw[7];
                        DrawStringCenteredCell(g,
                            MukayeseExportCommon.FormatQty(MukayeseExportCommon.EffectiveAlinacak(sel)), _f65,
                            XBrushes.Black, new XRect(hx, rowY, cw[8], rowH));
                        hx += cw[8];
                        DrawStringCenteredCell(g, item.Unit, _f65, XBrushes.Black, new XRect(hx, rowY, cw[9], rowH));
                        hx += cw[9];
                        DrawStringCenteredCell(g, MukayeseExportCommon.FormatIskontoOrani(sel.IskontoOrani), _f65,
                            XBrushes.Black, new XRect(hx, rowY, cw[10], rowH));
                        hx += cw[10];
                        DrawStringCenteredCell(g,
                            MukayeseExportCommon.FormatMoney(MukayeseExportCommon.SelectedAmount(sel)), _f65,
                            XBrushes.Black, new XRect(hx, rowY, cw[11], rowH));
                    }

                    g.DrawLine(LightLinePen, Margin, rowY + rowH, _page.Width.Point - Margin, rowY + rowH);
                    _y += rowH + 2;
                }

                if (MukayeseExportCommon.ItemSelectionMissing(item))
                {
                    DrawOzetDataRow(null, true);
                    continue;
                }

                if (item.SupplierAllocations is { Count: > 0 } alloc)
                {
                    foreach (var a in alloc)
                    {
                        var sel = item.Quotes.FirstOrDefault(x => x.SupplierId == a.SupplierId);
                        if (sel != null) DrawOzetDataRow(sel, false);
                    }

                    continue;
                }

                DrawOzetDataRow(MukayeseExportCommon.SelectedQuote(item), false);
            }

            double lastOzetDataBottom = _y - 2;
            DrawColumnVerticals(g, Margin, ozetGridTop, lastOzetDataBottom, cw);

            var grand = _req.SelectedTotal ?? MukayeseExportCommon.SumSelected(_req);
            const double ozetGapAfterTable = 8;
            const double ozetGrandRowH = 14;
            const double ozetGapBeforeDivider = 6;
            const double ozetGapAfterDivider = 10;
            EnsureSpace(ozetGapAfterTable + ozetGrandRowH + ozetGapBeforeDivider + ozetGapAfterDivider + 4);

            _y += ozetGapAfterTable;
            double sumCwLabel = cw.Skip(1).Take(10).Sum();
            DrawStringVerticalCenterInRect(g, "GENEL TOPLAM (seçilen teklifler)", _f8, XBrushes.Black,
                new XRect(Margin + cw[0], _y, sumCwLabel, ozetGrandRowH));
            DrawStringVerticalCenterInRect(g, $"{MukayeseExportCommon.FormatMoney(grand)} {_pdfCurrencySuffix}", _f8Bold,
                XBrushes.Black, new XRect(Margin + cw[0] + sumCwLabel, _y, cw[11], ozetGrandRowH));
            _y += ozetGrandRowH + ozetGapBeforeDivider;
            g.DrawLine(LinePen, Margin, _y, _page!.Width.Point - Margin, _y);
            _y += ozetGapAfterDivider;
        }

        void DrawKararSonucuSection()
        {
            if (_gfx == null || _page == null) return;
            var g = _gfx;
            EnsureSpace(28);
            _y += 8;
            g.DrawLine(LinePen, Margin, _y, _page!.Width.Point - Margin, _y);
            _y += 14;

            string kararMetni = MukayeseExportCommon.DisplayKararSonucu(_req);
            double kararH = MeasureTextFormatterHeight(kararMetni, _f8, ContentWidth, 180, XParagraphAlignment.Left);
            kararH = Math.Clamp(kararH + 8, 36, 220);
            EnsureSpace(kararH + 32);
            g.DrawString("Karar Sonucu", _f8Bold, XBrushes.Black, new XPoint(Margin, _y));
            _y += 14;
            DrawTextWrappedAligned(g, kararMetni, _f8, XBrushes.Black, new XRect(Margin, _y, ContentWidth, kararH),
                XParagraphAlignment.Left);
            _y += kararH + 16;
        }

        void DrawFirmaOzetTable()
        {
            if (_gfx == null || _page == null) return;
            var g = _gfx;
            double tw = ContentWidth;
            // # dar; Teklif No tipik TKF... tam sığsın (önceki 0.55 taşıyordu); tutar dar; malzeme hâlâ en geniş
            // Toplam oran 5.12: 0.20 + 0.86 + 1.12 + 2.00 + 0.94
            double[] cw = { tw * 0.20 / 5.12, tw * 0.86 / 5.12, tw * 1.12 / 5.12, tw * 2.00 / 5.12, tw * 0.94 / 5.12 };

            EnsureSpace(36);
            const double firmaHdrH = 28;
            double firmaGridTop = _y;
            double hx = Margin;
            double rowY = _y;
            DrawShrinkingCenteredHeader(g, "#", hx, rowY, cw[0], firmaHdrH);
            hx += cw[0];
            DrawShrinkingCenteredHeader(g, "Cari Adı - Kodu", hx, rowY, cw[1], firmaHdrH);
            hx += cw[1];
            DrawShrinkingCenteredHeader(g, "Teklif No", hx, rowY, cw[2], firmaHdrH);
            hx += cw[2];
            DrawFirmaOzetMiddleHeader(g, hx, rowY, cw[3], firmaHdrH, _f6Bold);
            hx += cw[3];
            DrawShrinkingCenteredHeader(g, $"Tutar ({_pdfCurrencySuffix})", hx, rowY, cw[4], firmaHdrH);
            _y += firmaHdrH;
            g.DrawLine(TableHeaderPen, Margin, _y, _page.Width.Point - Margin, _y);
            _y += 4;

            var supplierGroups = MukayeseExportCommon.EnumerateSelectedItemQuotes(_req)
                .GroupBy(x => x.Quote.SupplierId)
                .OrderBy(gr => gr.First().Quote.SupplierName)
                .ToList();

            if (supplierGroups.Count == 0)
            {
                g.DrawString("Bu dokümanda firmadan seçilmiş kalem yok.", _f7, new XSolidBrush(MutedColor),
                    new XRect(Margin, _y, tw, 14), XStringFormats.Center);
                _y += 18;
                return;
            }

            var firmaSıra = 0;
            foreach (var grp in supplierGroups)
            {
                firmaSıra++;
                var q0 = grp.First().Quote;
                string firmCell = MukayeseExportCommon.FormatCariAdiKodu(q0);
                var materialsList = string.Join(Environment.NewLine,
                    grp.Select(x => MukayeseExportCommon.FirmaOzetMalzemeSatir(x.Item, x.Quote)));
                var rowSum = grp.Sum(x => MukayeseExportCommon.SelectedAmount(x.Quote));
                string teklifNoCell = MukayeseExportCommon.DisplayTeklifTalepNo(q0);
                // Firma/Teklif: malzeme ile aynı üst sınır (48 kısaydı; kısa malzeme satırında satır yüksekliği yetmeyip kod kesiliyordu)
                const double firmaOzetCellMaxH = 140;
                double matH = MeasureTextFormatterHeight(materialsList, _f65, cw[3] - 2, firmaOzetCellMaxH, XParagraphAlignment.Left);
                double firmH = MeasureTextFormatterHeight(firmCell, _f65, cw[1] - 2, firmaOzetCellMaxH, XParagraphAlignment.Left);
                double teklifH = MeasureTextFormatterHeight(teklifNoCell, _f65, cw[2] - 2, firmaOzetCellMaxH, XParagraphAlignment.Center);
                double rowH = Math.Clamp(Math.Max(18, Math.Max(matH, Math.Max(firmH, teklifH)) + 4), 18, 160);

                EnsureSpace(rowH + 8);
                hx = Margin;
                rowY = _y;
                DrawStringCenteredCell(g, firmaSıra.ToString(), _f65, XBrushes.Black, new XRect(hx, rowY, cw[0], rowH));
                hx += cw[0];
                // Tam hücre yüksekliği + üst hizalı: dikey-ortada contentH küçük kalınca uzun cari satırları kırpılıyordu
                DrawTextWrappedAligned(g, firmCell, _f65, XBrushes.Black, new XRect(hx + 1, rowY, cw[1] - 2, rowH),
                    XParagraphAlignment.Left);
                hx += cw[1];
                DrawTextWrappedAlignedVerticalCenter(g, teklifNoCell, _f65, XBrushes.Black, new XRect(hx, rowY, cw[2], rowH),
                    XParagraphAlignment.Center);
                hx += cw[2];
                DrawTextWrappedAlignedVerticalCenter(g, materialsList, _f65, XBrushes.Black, new XRect(hx, rowY, cw[3], rowH),
                    XParagraphAlignment.Left);
                hx += cw[3];
                DrawStringCenteredCell(g, MukayeseExportCommon.FormatMoney(rowSum), _f65, XBrushes.Black,
                    new XRect(hx, rowY, cw[4], rowH));
                g.DrawLine(LightLinePen, Margin, rowY + rowH, _page.Width.Point - Margin, rowY + rowH);
                _y += rowH + 4;
            }

            double lastFirmaDataBottom = _y - 4;
            DrawColumnVerticals(g, Margin, firmaGridTop, lastFirmaDataBottom, cw);

            var sumByFirm = supplierGroups.Sum(gr => gr.Sum(x => MukayeseExportCommon.SelectedAmount(x.Quote)));
            EnsureSpace(20);
            rowY = _y;
            const double firmaTotalRowH = 14;
            DrawStringVerticalCenterInRect(g, "TOPLAM", _f7Bold, XBrushes.Black,
                new XRect(Margin + cw[0], rowY, cw[1] + cw[2] + cw[3], firmaTotalRowH));
            DrawStringCenteredCell(g, $"{MukayeseExportCommon.FormatMoney(sumByFirm)} {_pdfCurrencySuffix}", _f7Bold,
                XBrushes.Black, new XRect(Margin + cw[0] + cw[1] + cw[2] + cw[3], rowY, cw[4], firmaTotalRowH));
            _y += 18;
        }
    }
}