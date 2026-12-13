using System;
using System.Collections.Generic;
using System.Globalization;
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

    static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;
    const double Margin = 40;
    const double FooterReserve = 30;
    const double LogoWidth = 130;
    const double LogoHeight = 55;
    const double FakeBoldOffset = 0.32;
    const double SectionBlockGap = 12;
    const double ContactColumnGap = 14;
    const double TableCellPadH = 3;
    const double TableCellPadV = 2;
    const double TableHeaderCellPadV = 1;
    const double TableHeaderMinHeight = 10;
    const double TableHeaderMaxHeight = 16;
    const double TableCellWrapMaxHeight = 240;
    const double TableRowMinHeight = 16;
    const double TableRowMaxHeight = 248;
    const double SignatureSheetWidth = 91.5;
    const double SignatureColA = 5.875;
    const double SignatureColB = 32.625;
    const double SignatureColsCde = 24.625;
    const double SignatureColFg = 28.375;

    /// <summary>KODU kolonu — en az bu örnek kod tek satırda sığmalı.</summary>
    const string KodColumnFitSample = "150.01.01.07.0004";
    const int ColKodIndex = 1;
    const int ColMalIndex = 2;

    // SIRA, KODU, MAL/HİZMET, MİKTAR, BİRİM, BİRİM FİYAT, TUTAR
    static readonly double[] ColWeight = new[] { 0.05, 0.17, 0.28, 0.10, 0.08, 0.14, 0.18 };
    static readonly string[] TableHeaders = new[]
    {
        "SIRA", "KODU", "MAL/HİZMET CİNSİ", "MİKTAR", "BİRİM", "BİRİM FİYAT", "TUTAR",
    };

    static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
    static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
    static readonly XPen LightRulePen = new(XColor.FromArgb(255, 190, 190, 190), 0.35);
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
            string left = $"{req.SiparisNo}    ·    {dateStr}";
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

    static void DrawFakeBoldWrappedClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
        XParagraphAlignment alignment)
    {
        DrawTextWrappedClipped(g, text, font, brush, clipRect, alignment);
        DrawTextWrappedClipped(g, text, font, brush,
            new XRect(clipRect.X + FakeBoldOffset, clipRect.Y, clipRect.Width, clipRect.Height), alignment);
    }

    static readonly Lazy<XGraphics> SharedMeasureGfx = new(() =>
    {
        var doc = new PdfDocument();
        doc.AddPage();
        return XGraphics.FromPdfPage(doc.Pages[0]);
    });

    static double MeasureTextWidth(string text, XFont font) =>
        SharedMeasureGfx.Value.MeasureString(text, font).Width;

    /// <summary>
    /// Uzun malzeme kodunu noktadan kırar; devam satırı noktayla başlar (ör. <c>.07.0004</c>).
    /// </summary>
    static string WrapCodeAtDots(string? code, XFont font, double maxWidth)
    {
        var t = (code ?? "").Trim();
        if (string.IsNullOrEmpty(t) || t == "—")
            return t;
        if (maxWidth < 8)
            maxWidth = 8;
        if (MeasureTextWidth(t, font) <= maxWidth)
            return t;

        var parts = t.Split('.');
        if (parts.Length <= 1)
            return WrapHardByWidth(t, font, maxWidth);

        var lines = new List<string>();
        var current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            var candidate = current + "." + parts[i];
            if (MeasureTextWidth(candidate, font) <= maxWidth)
            {
                current = candidate;
                continue;
            }

            if (!string.IsNullOrEmpty(current))
                lines.Add(current);

            current = "." + parts[i];
            if (MeasureTextWidth(current, font) > maxWidth)
            {
                lines.AddRange(WrapHardByWidth(current, font, maxWidth).Split('\n'));
                current = "";
            }
        }

        if (!string.IsNullOrEmpty(current))
            lines.Add(current);

        return string.Join("\n", lines);
    }

    static string WrapHardByWidth(string text, XFont font, double maxWidth)
    {
        if (MeasureTextWidth(text, font) <= maxWidth)
            return text;

        var lines = new List<string>();
        var current = "";
        foreach (var ch in text)
        {
            var candidate = current + ch;
            if (current.Length > 0 && MeasureTextWidth(candidate, font) > maxWidth)
            {
                lines.Add(current);
                current = ch.ToString();
            }
            else
            {
                current = candidate;
            }
        }

        if (!string.IsNullOrEmpty(current))
            lines.Add(current);
        return string.Join("\n", lines);
    }

    static void DrawTableHeaderCellStyled(XGraphics g, string text, double x, double y, double wCol, double hCell,
        XFont font, XParagraphAlignment alignment)
    {
        var clipRect = new XRect(
            x + TableCellPadH,
            y + TableHeaderCellPadV,
            wCol - 2 * TableCellPadH,
            hCell - 2 * TableHeaderCellPadV);
        DrawFakeBoldWrappedClipped(g, text, font, new XSolidBrush(FormText), clipRect, alignment);
    }

    static double MeasureTableHeaderRowHeight(string[] headers, double[] colWidths, XFont font,
        XParagraphAlignment[] alignments)
    {
        double h = TableHeaderMinHeight;
        for (int i = 0; i < headers.Length; i++)
        {
            double innerW = Math.Max(8, colWidths[i] - 2 * TableCellPadH);
            double textH = MeasureTextFormatterHeight(headers[i], font, innerW, 18, alignments[i]);
            h = Math.Max(h, textH + 2 * TableHeaderCellPadV);
        }

        return Math.Min(TableHeaderMaxHeight, Math.Ceiling(h));
    }

    static void DrawFakeBoldInRect(XGraphics g, string? text, XFont font, XBrush brush, XRect rect, XStringFormat format)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        g.DrawString(text, font, brush, new XRect(rect.X + FakeBoldOffset, rect.Y, rect.Width, rect.Height), format);
        g.DrawString(text, font, brush, rect, format);
    }

    static void DrawTableHeaderCell(XGraphics g, string text, double x, double y, double wCol, double hCell, XFont headFont)
        => DrawTableHeaderCellStyled(g, text, x, y, wCol, hCell, headFont, XParagraphAlignment.Center);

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
        double _tableSegmentTop;
        double[] _colW = Array.Empty<double>();
        double _tableHeaderRowH = 14;

        XGraphics Gfx => _gfx!;

        readonly XFont _f8;
        readonly XFont _f8Bold;
        readonly XFont _f9;
        readonly XFont _f12Bold;
        readonly XFont _f14Bold;
        readonly XFont _tableBody;

        double _contentWidth;
        double _maxY;

        public PdfContext(PdfDocument doc, SiparisExportRequest req)
        {
            _doc = doc;
            _req = req;
            _dateStr = SiparisExportCommon.FormatDocumentDate(req, DateTime.Today);
            _f8 = new XFont(PdfFontFamily, 8);
            _f8Bold = new XFont(PdfFontFamily, 8, XFontStyleEx.Bold);
            _f9 = new XFont(PdfFontFamily, 9);
            _f12Bold = new XFont(PdfFontFamily, 12, XFontStyleEx.Bold);
            _f14Bold = new XFont(PdfFontResolver.TitleFontFamily, 14, XFontStyleEx.Bold);
            _tableBody = new XFont(PdfFontFamily, 7);
            NewPage(false);
            _colW = ColWeight.Select(w => w * _contentWidth).ToArray();
            EnsureKodColumnMinWidth();
        }

        void EnsureKodColumnMinWidth()
        {
            double needed = MeasureTextWidth(KodColumnFitSample, _tableBody) + 2 * TableCellPadH + 2;
            if (_colW[ColKodIndex] >= needed)
                return;

            double deficit = needed - _colW[ColKodIndex];
            double takeable = Math.Max(0, _colW[ColMalIndex] - _contentWidth * 0.18);
            double take = Math.Min(deficit, takeable);
            _colW[ColKodIndex] += take;
            _colW[ColMalIndex] -= take;
        }

        double ContentWidth => _contentWidth;
        double MaxY => _maxY;

        public void DisposeGfx() => _gfx?.Dispose();

        void NewPage(bool continuation)
        {
            _gfx?.Dispose();
            _page = _doc.AddPage();
            _page.Size = PageSize.A4;
            _gfx = XGraphics.FromPdfPage(_page);
            _gfx.DrawRectangle(PageBackground, 0, 0, _page.Width.Point, _page.Height.Point);
            _contentWidth = _page.Width.Point - 2 * Margin;
            _maxY = _page.Height.Point - Margin - FooterReserve;
            _y = Margin;
            _tableHeaderDrawnOnPage = -1;
            _tableSegmentTop = _y;

            if (continuation)
            {
                DrawPageDateTopRight();
                _y += 4;
            }
            else
            {
                DrawHeader();
                DrawDocumentNumbersRow();
                DrawFirmaBilgileri();
            }
        }

        void DrawPageDateTopRight()
        {
            var brush = new XSolidBrush(MutedColor);
            var dateRect = new XRect(Margin, _y, ContentWidth, _f8.Height + 2);
            Gfx.DrawString(_dateStr, _f8, brush, dateRect, XStringFormats.TopRight);
            _y += _f8.Height + 6;
        }

        void DrawHeader()
        {
            var g = _gfx!;
            double top = _y;
            TryDrawLogo(g, _req.LogoBase64, new XRect(Margin, top, LogoWidth, LogoHeight));

            var dateBrush = new XSolidBrush(MutedColor);
            g.DrawString(_dateStr, _f8, dateBrush,
                new XRect(Margin, top, ContentWidth, _f8.Height + 2), XStringFormats.TopRight);

            double titleWidth = MeasureTextWidth(SiparisPdfConstants.DocumentTitle, _f14Bold);
            double titleX = (_page!.Width.Point - titleWidth) / 2;
            DrawSectionTitleString(g, SiparisPdfConstants.DocumentTitle, _f14Bold, new XSolidBrush(FormText),
                new XPoint(titleX, top + 12));

            _y = Math.Max(top + LogoHeight, top + 28) + 10;
        }

        void DrawDocumentNumbersRow()
        {
            EnsureSpace(14);
            var brush = new XSolidBrush(FormText);
            string siparisNo = SiparisExportCommon.Display(_req.SiparisNo);
            string teklifNo = SiparisExportCommon.Display(_req.TeklifNo);
            string grupNo = SiparisExportCommon.Display(_req.TeklifGrupNo);

            double colW = (ContentWidth - ContactColumnGap) / 2;
            double leftX = Margin;
            double rightX = Margin + colW + ContactColumnGap;

            DrawFakeBoldString(Gfx, $"{SiparisPdfConstants.SiparisNoLabel} {siparisNo}", _f8Bold, brush,
                new XPoint(leftX, _y));

            string teklifGrupValue = $"{teklifNo} / {grupNo}";
            DrawFakeBoldString(Gfx, $"{SiparisPdfConstants.TeklifGrupNoHeaderLabel} {teklifGrupValue}", _f8Bold, brush,
                new XPoint(rightX, _y));

            _y += _f8Bold.Height + SectionBlockGap;
        }

        void DrawFirmaBilgileri()
        {
            EnsureSpace(28);
            var brush = new XSolidBrush(FormText);
            DrawFakeBoldString(Gfx, SiparisPdfConstants.FirmSectionHeader, _f12Bold, brush, new XPoint(Margin, _y));
            _y += _f12Bold.Height + 2;

            string sirketAdi = BuildSirketAdi();
            string adres = SiparisExportCommon.Display(_req.Firma.Adres);
            string vergi = SiparisExportCommon.BuildTaxLine(_req.Firma);

            double colW = (ContentWidth - ContactColumnGap) / 2;
            double leftX = Margin;
            double rightX = Margin + colW + ContactColumnGap;

            EnsureSpace(56);
            double rowStart = _y;
            double leftH = DrawColumnField(leftX, rowStart, colW, SiparisPdfConstants.SirketAdiLabel, sirketAdi);
            double rightH = DrawColumnField(rightX, rowStart, colW, SiparisPdfConstants.TaxInfoLabel, vergi);
            _y = rowStart + Math.Max(leftH, rightH) + 4;

            EnsureSpace(36);
            _y += DrawColumnField(Margin, _y, ContentWidth, SiparisPdfConstants.AddressLabel, adres) + 4;
        }

        string BuildSirketAdi()
        {
            var ad = (_req.Firma.Ad ?? "").Trim();
            var kod = (_req.Firma.Kod ?? "").Trim();
            if (string.IsNullOrEmpty(ad) && string.IsNullOrEmpty(kod))
                return "";
            if (string.IsNullOrEmpty(kod))
                return ad;
            if (string.IsNullOrEmpty(ad))
                return kod;
            return $"{ad} - {kod}";
        }

        double DrawColumnField(double x, double y, double width, string label, string value)
        {
            var brush = new XSolidBrush(FormText);
            var v = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
            double labelH = MeasureTextFormatterHeight(label, _f8Bold, width, 24);
            DrawFakeBoldWrappedClipped(Gfx, label, _f8Bold, brush, new XRect(x, y, width, labelH),
                XParagraphAlignment.Left);

            double vy = y + labelH + 1;
            double valueH = Math.Max(10, MeasureTextFormatterHeight(v, _f8, width, 56));
            DrawTextWrappedClipped(Gfx, v, _f8, brush, new XRect(x, vy, width, valueH), XParagraphAlignment.Left);
            return labelH + 1 + valueH;
        }

        void DrawTableSectionTitle()
        {
            EnsureSpace(22);
            double titleWidth = MeasureTextWidth(SiparisPdfConstants.TableTitle, _f9);
            double titleX = (_page!.Width.Point - titleWidth) / 2;
            DrawSectionTitleString(Gfx, SiparisPdfConstants.TableTitle, _f9, new XSolidBrush(FormText),
                new XPoint(titleX, _y));
            _y += 16;
        }

        public void DrawDocument()
        {
            DrawTableSectionTitle();
            DrawTable();
            DrawTotals();
            DrawClosingParagraph();
            DrawSignatureBlock();
        }

        void DrawClosingParagraph()
        {
            _y += SectionBlockGap;
            var text = string.IsNullOrWhiteSpace(_req.SabitMetin)
                ? SiparisPdfConstants.DefaultClosingParagraph
                : _req.SabitMetin.Trim();
            var brush = new XSolidBrush(FormText);
            var paragraphs = text.Replace("\r\n", "\n").Split('\n');

            for (int i = 0; i < paragraphs.Length; i++)
            {
                var paragraph = paragraphs[i];
                if (string.IsNullOrWhiteSpace(paragraph))
                {
                    _y += 4;
                    continue;
                }

                // Uzun satırlarda kesilmeyi önlemek için pay; kısa satırlarda sıkı tut.
                double measured = MeasureTextFormatterHeight(paragraph, _f8, ContentWidth, 200);
                double heuristic = HeuristicWrappedHeight(paragraph, _f8, ContentWidth, 200);
                bool multiLine = Math.Max(measured, heuristic) > _f8.Size * 1.6;
                double lineH = multiLine
                    ? Math.Max(measured, heuristic) + 6
                    : Math.Max(_f8.Height + 1, measured);
                EnsureSpace(lineH + 2);
                DrawTextWrapped(Gfx, paragraph, _f8, brush,
                    new XRect(Margin, _y, ContentWidth, lineH));
                _y += lineH + (i < paragraphs.Length - 1 ? 2 : 0);
            }

            _y += 8;
        }

        void EnsureSpace(double h)
        {
            h = Math.Max(0, h);
            int guard = 0;
            while (_y + h > MaxY && guard++ < 200)
                NewPage(true);
        }

        double TableCellInnerWidth(int colIndex) => _colW[colIndex] - 2 * TableCellPadH;

        void FlushTableSegmentVerticals(double yBottom)
        {
            double x = Margin;
            for (int i = 0; i <= _colW.Length; i++)
            {
                Gfx.DrawLine(LightRulePen, x, _tableSegmentTop, x, yBottom);
                if (i < _colW.Length)
                    x += _colW[i];
            }
        }

        static string FormatMiktar(double? miktar) =>
            miktar.HasValue ? miktar.Value.ToString("N2", CultureInfo.GetCultureInfo("tr-TR")) : "";

        string[] BuildRowCells(int sira, SiparisLineItem line) => new[]
        {
            sira.ToString(CultureInfo.InvariantCulture),
            WrapCodeAtDots(SiparisExportCommon.Display(line.Kod), _tableBody, TableCellInnerWidth(ColKodIndex)),
            SiparisExportCommon.FormatMalHizmetCinsi(line),
            FormatMiktar(line.Miktar),
            SiparisExportCommon.Display(line.Birim),
            SiparisExportCommon.FormatMoney(line.BirimFiyat),
            SiparisExportCommon.FormatMoney(line.SatirToplam),
        };

        void DrawTable()
        {
            var lines = _req.Lines;
            if (lines.Count == 0)
            {
                Gfx.DrawString("Kalem satırı bulunmamaktadır.", _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
                _y += 20;
                return;
            }

            DrawTableHeaderRow();

            for (int i = 0; i < lines.Count; i++)
            {
                int sira = i + 1;
                double rowH = MeasureTableRowHeight(lines[i]);

                if (_y + rowH + 4 > MaxY && _y > _tableSegmentTop + _tableHeaderRowH)
                    FlushTableSegmentVerticals(_y);

                EnsureSpace(rowH + 4);
                if (_tableHeaderDrawnOnPage != _doc.PageCount)
                    DrawTableHeaderRow();

                DrawTableDataRow(sira, lines[i], rowH);
                _y += rowH;
                Gfx.DrawLine(LightRulePen, Margin, _y, _page!.Width.Point - Margin, _y);
                _y += 2;
            }

            FlushTableSegmentVerticals(_y - 2);
        }

        double MeasureTableRowHeight(SiparisLineItem line)
        {
            var cells = BuildRowCells(0, line);
            double hm = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                var align = i == 0 || i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                double h = MeasureTextFormatterHeight(cells[i], _tableBody, TableCellInnerWidth(i),
                    TableCellWrapMaxHeight, align);
                hm = Math.Max(hm, h);
            }

            double numericRow = Math.Max(_tableBody.Size * 1.35, 11);
            return Math.Clamp(Math.Max(numericRow, hm + 2 * TableCellPadV), TableRowMinHeight, TableRowMaxHeight);
        }

        double MeasureTableHeaderRowHeightLocal()
        {
            double h = TableHeaderMinHeight;
            for (int i = 0; i < TableHeaders.Length; i++)
            {
                var align = i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                double textH = MeasureTextFormatterHeight(
                    TableHeaders[i], _tableBody, TableCellInnerWidth(i), 18, align);
                h = Math.Max(h, textH + 2 * TableHeaderCellPadV);
            }

            return Math.Min(TableHeaderMaxHeight, Math.Ceiling(h));
        }

        void DrawTableHeaderRow()
        {
            _tableHeaderRowH = MeasureTableHeaderRowHeightLocal();
            EnsureSpace(_tableHeaderRowH + 8);
            double x = Margin;
            double y = _y;
            Gfx.DrawRectangle(TableHeaderFill, Margin, y, ContentWidth, _tableHeaderRowH);
            Gfx.DrawLine(LightRulePen, Margin, y, _page!.Width.Point - Margin, y);

            for (int i = 0; i < TableHeaders.Length; i++)
            {
                var clipRect = new XRect(x + TableCellPadH, y + TableHeaderCellPadV, _colW[i] - 2 * TableCellPadH,
                    _tableHeaderRowH - 2 * TableHeaderCellPadV);
                var align = i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                DrawFakeBoldWrappedClipped(Gfx, TableHeaders[i], _tableBody, new XSolidBrush(FormText), clipRect, align);
                x += _colW[i];
            }

            Gfx.DrawLine(LightRulePen, Margin, y + _tableHeaderRowH, _page.Width.Point - Margin, y + _tableHeaderRowH);
            _tableSegmentTop = y;
            _y += _tableHeaderRowH;
            _tableHeaderDrawnOnPage = _doc.PageCount;
        }

        void DrawTableDataRow(int sira, SiparisLineItem line, double rowH)
        {
            var cells = BuildRowCells(sira, line);
            double x = Margin;
            double y = _y;
            var rowBrush = sira % 2 == 0 ? TableRowAltFill : TableRowFill;
            Gfx.DrawRectangle(rowBrush, Margin, y, ContentWidth, rowH);
            var textBrush = new XSolidBrush(FormText);

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = new XRect(x + TableCellPadH, y + TableCellPadV, _colW[i] - 2 * TableCellPadH,
                    rowH - 2 * TableCellPadV);
                var align = i == 0 || i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                DrawTextWrappedClipped(Gfx, cells[i], _tableBody, textBrush, cell, align);
                x += _colW[i];
            }
        }

        void DrawTotals()
        {
            EnsureSpace(52);
            _y += 6;
            var brush = new XSolidBrush(FormText);
            const double labelGap = 8;
            double dipToplam = SiparisExportCommon.SumLineTotals(_req);
            var pb = SiparisExportCommon.ResolveParaBirimi(_req);
            string numericTotal = $"{SiparisExportCommon.FormatMoney(dipToplam)} {pb}";
            string wordsTotal = TurkishMoneyWords.Format(dipToplam, pb);

            double numericLabelW = MeasureTextWidth(SiparisPdfConstants.TotalNumericLabel, _f8Bold) + labelGap;
            DrawFakeBoldString(Gfx, SiparisPdfConstants.TotalNumericLabel, _f8Bold, brush, new XPoint(Margin, _y));
            Gfx.DrawString(numericTotal, _f8Bold, brush, new XPoint(Margin + numericLabelW, _y), XStringFormats.TopLeft);

            _y += 12;
            double wordsLabelW = MeasureTextWidth(SiparisPdfConstants.TotalWordsLabel, _f8Bold) + labelGap;
            DrawFakeBoldString(Gfx, SiparisPdfConstants.TotalWordsLabel, _f8Bold, brush, new XPoint(Margin, _y));
            double wordsW = ContentWidth - wordsLabelW;
            double wordsH = Math.Max(10, MeasureTextFormatterHeight(wordsTotal, _f8Bold, wordsW, 28));
            DrawTextWrappedClipped(Gfx, wordsTotal, _f8Bold, brush,
                new XRect(Margin + wordsLabelW, _y, wordsW, wordsH), XParagraphAlignment.Left);
            _y += Math.Max(12, wordsH);
        }

        void DrawSignatureBlock()
        {
            const double tightLineH = 10;
            double signX = Margin + ContentWidth *
                ((SignatureColA + SignatureColB + SignatureColsCde) / SignatureSheetWidth);
            double signW = ContentWidth * (SignatureColFg / SignatureSheetWidth);
            var brush = new XSolidBrush(FormText);

            string firmaAdi = SiparisExportCommon.Display(_req.UsrFirmaAdi);
            string genelMudur = SiparisExportCommon.Display(_req.GenelMudurAdi);

            double blockH = (string.IsNullOrEmpty(firmaAdi) || firmaAdi == "—" ? 0 : tightLineH)
                + (string.IsNullOrEmpty(genelMudur) || genelMudur == "—" ? 0 : tightLineH * 2)
                + tightLineH;
            EnsureSpace(blockH + 12);
            _y += 8;

            double y = _y;
            if (!string.IsNullOrEmpty(firmaAdi) && firmaAdi != "—")
            {
                DrawFakeBoldInRect(Gfx, firmaAdi, _f8Bold, brush,
                    new XRect(signX, y, signW, tightLineH), XStringFormats.TopCenter);
                y += tightLineH;
            }

            if (!string.IsNullOrEmpty(genelMudur) && genelMudur != "—")
            {
                Gfx.DrawString(genelMudur, _f8, brush, new XRect(signX, y, signW, tightLineH), XStringFormats.TopCenter);
                y += tightLineH;
            }

            Gfx.DrawString(SiparisPdfConstants.GenelMudurTitle, _f8, brush,
                new XRect(signX, y, signW, tightLineH), XStringFormats.TopCenter);
            _y = y + tightLineH + 8;
        }
    }
}
