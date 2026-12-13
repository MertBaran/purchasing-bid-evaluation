using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Purchasing.Api.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace Purchasing.Api.Services;

public static class TeklifVermePdfBuilder
{
    static readonly object PdfFontResolverLock = new();

    static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;
    const double Margin = 40;
    const double FooterReserve = 30;
    const double LogoWidth = 130;
    const double LogoHeight = 55;
    const double FakeBoldOffset = 0.32;
    const double SectionBlockGap = 12;
    const double TableCellPadH = 3;
    const double TableCellPadV = 2;
    const double TableHeaderCellPadV = 1;
    const double TableCellWrapMaxHeight = 240;
    const double TableRowMinHeight = 16;
    const double TableRowMaxHeight = 248;
    const double ConditionNumWidth = 18;
    const double ConditionNumGap = 3;
    const double ContactColumnGap = 14;
    // ANA ŞABLON_6046 TEKLİF YENİ — imza bloğu A–G kolon genişlikleri
    const double SignatureSheetWidth = 91.5;
    const double SignatureColA = 5.875;
    const double SignatureColB = 32.625;
    const double SignatureColsCde = 24.625;
    const double SignatureColFg = 28.375;

    // SIRA, KODU, MAL/HİZMET, MİKTAR, BİRİM, BİRİM FİYAT, TUTAR
    static readonly double[] ColWeight = new[] { 0.05, 0.12, 0.33, 0.10, 0.08, 0.14, 0.18 };
    const string KodColumnFitSample = "150.01.01.07.0004";
    const int ColKodIndex = 1;
    const int ColMalIndex = 2;

    static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
    static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
    static readonly XPen LightRulePen = new(XColor.FromArgb(255, 190, 190, 190), 0.35);
    static readonly XBrush PageBackground = new XSolidBrush(XColors.White);
    static readonly XBrush TableHeaderFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
    static readonly XBrush TableRowAltFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
    static readonly XBrush TableRowFill = new XSolidBrush(XColors.White);

    static readonly string[] TableHeaders = new[]
    {
        "SIRA",
        "KODU",
        "MAL/HİZMET CİNSİ",
        "MİKTAR",
        "BİRİM",
        "BİRİM FİYAT",
        "TUTAR",
    };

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

    public static byte[] ToByteArray(TeklifVermeExportRequest request)
    {
        using var ms = new MemoryStream();
        Write(request, ms);
        return ms.ToArray();
    }

    public static void Write(TeklifVermeExportRequest request, Stream stream)
    {
        EnsurePdfFontResolver();

        var doc = new PdfDocument();
        ApplyPdfMetadata(doc, request);

        var ctx = new PdfContext(doc, request);
        ctx.DrawDocument();
        ctx.DisposeGfx();

        AppendFooters(doc, request);
        doc.Save(stream, false);
    }

    static void ApplyPdfMetadata(PdfDocument doc, TeklifVermeExportRequest request)
    {
        doc.Info.Title = TeklifVermeExportCommon.BuildPdfFileName(request);
        doc.Info.Creator = "Purchasing.Api";
        if (!request.FirmaAdina)
            return;

        doc.Info.Keywords = "chcFirmaAdina=true;FirmaAdina=true";
        doc.Info.Subject = "Firma adına doldurulmuştur";
    }

    static string FormatAdSoyadUnvan(string? adSoyad, string? unvan)
    {
        var ad = TeklifVermeExportCommon.Display(adSoyad);
        var unv = TeklifVermeExportCommon.Display(unvan);
        if (string.IsNullOrEmpty(ad) && string.IsNullOrEmpty(unv))
            return "";
        if (string.IsNullOrEmpty(unv))
            return ad;
        if (string.IsNullOrEmpty(ad))
            return unv;
        return $"{ad}/{unv}";
    }

    static string BuildSirketAdi(TeklifVermeExportRequest req)
    {
        var ad = TeklifVermeExportCommon.Display(req.FirmaAdi);
        var kod = TeklifVermeExportCommon.Display(req.FirmaKodu);
        if (string.IsNullOrEmpty(ad) && string.IsNullOrEmpty(kod))
            return "";
        if (string.IsNullOrEmpty(kod))
            return ad;
        if (string.IsNullOrEmpty(ad))
            return kod;
        return $"{ad} - {kod}";
    }

    static string FormatTeklifAlinmaTarihi(TeklifVermeExportRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.TeklifAlinmaTarihi))
            return "";

        if (TeklifVermeExportCommon.TryParseFormDateTimeToTurkeyWallClock(req.TeklifAlinmaTarihi, out var dt))
            return dt.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

        return TeklifVermeExportCommon.Display(req.TeklifAlinmaTarihi);
    }

    static void AppendFooters(PdfDocument doc, TeklifVermeExportRequest req)
    {
        int total = doc.PageCount;
        var font = new XFont(PdfFontFamily, 7.5);
        var brush = new XSolidBrush(MutedColor);
        var dateStr = FormatDocumentDate(req);

        for (int i = 0; i < total; i++)
        {
            var page = doc.Pages[i];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            double w = page.Width.Point;
            double h = page.Height.Point;
            string left = $"{TeklifVermeExportCommon.ResolveFooterBelgeNo(req)}    ·    {dateStr}";
            string right = $"Sayfa {i + 1} / {total}";
            var rectL = new XRect(Margin, h - Margin - 14, (w - 2 * Margin) * 0.62, 12);
            var rectR = new XRect(Margin + (w - 2 * Margin) * 0.38, h - Margin - 14, (w - 2 * Margin) * 0.62, 12);
            gfx.DrawString(left, font, brush, rectL, XStringFormats.BottomLeft);
            gfx.DrawString(right, font, brush, rectR, XStringFormats.BottomRight);
        }
    }

    static string FormatDocumentDate(TeklifVermeExportRequest req)
    {
        if (DateTime.TryParse(req.BelgeTarihi, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        if (DateTime.TryParse(req.BelgeTarihi, new CultureInfo("tr-TR"), DateTimeStyles.None, out d))
            return d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        return TeklifVermeExportCommon.Display(req.BelgeTarihi);
    }

    static string FormatDeadlineDate(TeklifVermeExportRequest req) =>
        TeklifVermeExportCommon.FormatTeklifGecerlilikTarihi(req.TeklifGecerlilikTarihi);

    static string FormatMiktar(double? miktar) =>
        miktar.HasValue ? miktar.Value.ToString("N2", new CultureInfo("tr-TR")) : "";

    static double? ResolveOfferedMiktar(TeklifVermeLineItem line) =>
        line.TeklifVerilenMiktar ?? line.TalepMiktari;

    static double? ResolveBirimFiyat(TeklifVermeLineItem line) =>
        line.TeklifVerilenBirimFiyat ?? line.TahminiFiyat;

    static string FormatBirimFiyat(TeklifVermeLineItem line)
    {
        var price = ResolveBirimFiyat(line);
        return price.HasValue ? TeklifVermeExportCommon.FormatMoney(price) : "";
    }

    static string FormatTutar(TeklifVermeLineItem line)
    {
        var price = ResolveBirimFiyat(line);
        var qty = ResolveOfferedMiktar(line);
        if (!price.HasValue || !qty.HasValue)
            return "";
        return TeklifVermeExportCommon.FormatMoney(price.Value * qty.Value);
    }

    static bool TryDrawLogo(XGraphics g, string? logoBase64, XRect bounds)
    {
        if (string.IsNullOrWhiteSpace(logoBase64))
            return false;

        var b64 = logoBase64.Trim();
        if (b64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var idx = b64.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
                b64 = b64[(idx + 7)..].Trim();
        }

        try
        {
            var bytes = Convert.FromBase64String(b64);
            if (bytes.Length > 512 * 1024)
                return false;
            using var ms = new MemoryStream(bytes);
            using var img = XImage.FromStream(ms);
            double iw = img.PixelWidth * 72.0 / Math.Max(img.HorizontalResolution, 96);
            double ih = img.PixelHeight * 72.0 / Math.Max(img.VerticalResolution, 96);
            if (iw <= 0 || ih <= 0)
                return false;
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

    static double EffectiveWrapWidth(double maxWidth) => Math.Max(8, maxWidth * 0.88);

    static double HeuristicWrappedHeight(string text, XFont font, double maxWidth, double maxHeight)
    {
        double lineH = font.Size * 1.28;
        if (text.Contains('\n', StringComparison.Ordinal))
        {
            int lines = text.Split('\n').Count(s => s.Trim().Length > 0);
            return Math.Min(Math.Max(1, lines) * lineH, maxHeight);
        }

        double approxCharW = Math.Max(font.Size * 0.48, 3.5);
        int charsPerLine = Math.Max(4, (int)(maxWidth / approxCharW));
        int lineCount = (int)Math.Ceiling(Math.Max(1, text.Length) / (double)charsPerLine);
        return Math.Min(Math.Max(1, lineCount) * lineH, maxHeight);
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

    static void DrawFakeBoldWrappedClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
        XParagraphAlignment alignment)
    {
        DrawTextWrappedClipped(g, text, font, brush, clipRect, alignment);
        DrawTextWrappedClipped(g, text, font, brush,
            new XRect(clipRect.X + FakeBoldOffset, clipRect.Y, clipRect.Width, clipRect.Height), alignment);
    }

    sealed class PdfContext
    {
        readonly PdfDocument _doc;
        readonly TeklifVermeExportRequest _req;
        readonly XFont _f8;
        readonly XFont _f8b;
        readonly XFont _f10b;
        readonly XFont _f12b;
        readonly XFont _f9;
        readonly XFont _f14;
        readonly XFont _tableBody;
        double[] _colW = Array.Empty<double>();

        PdfPage _page = null!;
        XGraphics _g = null!;
        double _y;
        double _contentWidth;
        double _maxY;
        double _tableSegmentTop;
        int _tableHeaderDrawnOnPage;
        double _tableHeaderRowH = 14;

        public PdfContext(PdfDocument doc, TeklifVermeExportRequest req)
        {
            _doc = doc;
            _req = req;
            _f8 = new XFont(PdfFontFamily, 8);
            _f8b = new XFont(PdfFontFamily, 8, XFontStyleEx.Bold);
            _f10b = new XFont(PdfFontFamily, 10, XFontStyleEx.Bold);
            _f12b = new XFont(PdfFontFamily, 12, XFontStyleEx.Bold);
            _f9 = new XFont(PdfFontFamily, 9);
            _f14 = new XFont(PdfFontResolver.TitleFontFamily, 14, XFontStyleEx.Bold);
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

        public void DisposeGfx() => _g?.Dispose();

        void NewPage(bool continuation)
        {
            _g?.Dispose();
            _page = _doc.AddPage();
            _page.Size = PageSize.A4;
            _g = XGraphics.FromPdfPage(_page);
            _g.DrawRectangle(PageBackground, 0, 0, _page.Width.Point, _page.Height.Point);
            _contentWidth = _page.Width.Point - 2 * Margin;
            _maxY = _page.Height.Point - Margin - FooterReserve;
            _y = Margin;
            _tableSegmentTop = _y;
            _tableHeaderDrawnOnPage = -1;

            if (continuation)
                _y += 4;
        }

        void EnsureSpace(double needed)
        {
            needed = Math.Max(0, needed);
            int guard = 0;
            while (_y + needed > _maxY && guard++ < 200)
                NewPage(true);
        }

        double TableCellInnerWidth(int colIndex) => _colW[colIndex] - 2 * TableCellPadH;

        void FlushTableSegmentVerticals(double yBottom)
        {
            double x = Margin;
            for (int i = 0; i <= _colW.Length; i++)
            {
                _g.DrawLine(LightRulePen, x, _tableSegmentTop, x, yBottom);
                if (i < _colW.Length)
                    x += _colW[i];
            }
        }

        public void DrawDocument()
        {
            DrawHeader();
            DrawIstekliFirmaBilgileri();
            DrawKikIntro();
            DrawTableSectionTitle();
            DrawTable();
            DrawTotals();
            DrawConditions();
            DrawSignatureBlock();
        }

        void DrawDocumentNumbersRow()
        {
            EnsureSpace(14);
            var brush = new XSolidBrush(FormText);
            string grupNo = TeklifVermeExportCommon.Display(_req.TeklifGrupNo);

            if (_req.IsBlankTeklifIstemeForm)
            {
                DrawFakeBoldString(_g, $"{TeklifVermePdfConstants.TeklifGrupNoLabel} {grupNo}", _f8b, brush,
                    new XPoint(Margin, _y));
            }
            else
            {
                string teklifNo = TeklifVermeExportCommon.Display(_req.TeklifNo ?? _req.BelgeNo);
                double colW = (_contentWidth - ContactColumnGap) / 2;
                double rightX = Margin + colW + ContactColumnGap;

                DrawFakeBoldString(_g, $"{TeklifVermePdfConstants.TeklifNoLabel} {teklifNo}", _f8b, brush,
                    new XPoint(Margin, _y));
                DrawFakeBoldString(_g, $"{TeklifVermePdfConstants.GrupNoLabel} {grupNo}", _f8b, brush,
                    new XPoint(rightX, _y));
            }

            _y += _f8b.Height;
        }

        void DrawHeader()
        {
            double top = _y;
            TryDrawLogo(_g, _req.LogoBase64, new XRect(Margin, top, LogoWidth, LogoHeight));

            double titleWidth = MeasureTextWidth(TeklifVermePdfConstants.DocumentTitle, _f14);
            double titleX = (_page.Width.Point - titleWidth) / 2;
            DrawSectionTitleString(_g, TeklifVermePdfConstants.DocumentTitle, _f14, new XSolidBrush(FormText),
                new XPoint(titleX, top + 12));

            _y = Math.Max(top + LogoHeight, top + 28) + 10;
        }

        void DrawIstekliFirmaBilgileri()
        {
            DrawDocumentNumbersRow();
            _y += SectionBlockGap;

            EnsureSpace(28);
            var brush = new XSolidBrush(FormText);
            DrawFakeBoldString(_g, TeklifVermePdfConstants.IstekliFirmaBilgileriHeader, _f12b, brush,
                new XPoint(Margin, _y));
            _y += _f12b.Height + 2;

            double colW = (_contentWidth - ContactColumnGap) / 2;
            double leftX = Margin;
            double rightX = Margin + colW + ContactColumnGap;
            string sirketAdi = BuildSirketAdi(_req);
            string vergi = BuildTaxLine(_req);
            var rightFields = BuildRightContactFields(vergi);

            EnsureSpace(60);
            double rowStart = _y;
            double leftRowH = DrawColumnField(leftX, rowStart, colW, TeklifVermePdfConstants.SirketAdiLabel, sirketAdi);
            double rightRowH = rightFields.Count > 0
                ? DrawColumnField(rightX, rowStart, colW, rightFields[0].Label, rightFields[0].Value)
                : 0;
            _y = rowStart + Math.Max(leftRowH, rightRowH) + 4;

            string adres = TeklifVermeExportCommon.Display(_req.FirmaAdres);
            string telefon = TeklifVermeExportCommon.Display(_req.FirmaTelefon);
            string deadlineValue = FormatDeadlineDate(_req);
            var leftRest = new List<(string Label, string Value)>
            {
                (TeklifVermePdfConstants.AddressLabel, adres),
                (TeklifVermePdfConstants.PhoneLabel, telefon),
                (TeklifVermePdfConstants.DeadlineLabel, deadlineValue),
            };
            var rightRest = rightFields.Count > 1
                ? rightFields.Skip(1).ToList()
                : new List<(string Label, string Value)>();

            int rowCount = Math.Max(leftRest.Count, rightRest.Count);
            EnsureSpace(rowCount * 28 + 8);

            for (int i = 0; i < rowCount; i++)
            {
                double rowStartY = _y;
                double lh = 0;
                double rh = 0;
                if (i < leftRest.Count)
                    lh = DrawColumnField(leftX, rowStartY, colW, leftRest[i].Label, leftRest[i].Value);
                if (i < rightRest.Count)
                    rh = DrawColumnField(rightX, rowStartY, colW, rightRest[i].Label, rightRest[i].Value);
                _y = rowStartY + Math.Max(lh, rh) + (i < rowCount - 1 ? 4 : 0);
            }

            _y += 4;
        }

        List<(string Label, string Value)> BuildRightContactFields(string vergi)
        {
            var fields = new List<(string Label, string Value)>();
            if (_req.ShowSeparateTeklifiSunan)
            {
                fields.Add((TeklifVermePdfConstants.AuthorizedPersonLabel,
                    TeklifVermeExportCommon.Display(_req.FirmaYetkilisi)));
                fields.Add((TeklifVermePdfConstants.TeklifiSunanLabel,
                    FormatAdSoyadUnvan(_req.TeklifiSunanAdSoyad, _req.TeklifiSunanUnvan)));
            }
            else
            {
                fields.Add((TeklifVermePdfConstants.AuthorizedPersonWithUnvanLabel,
                    FormatAdSoyadUnvan(
                        _req.TeklifiSunanAdSoyad ?? _req.FirmaYetkilisi,
                        _req.TeklifiSunanUnvan)));
            }

            fields.Add((TeklifVermePdfConstants.TaxInfoLabel, vergi));
            return fields;
        }

        static string BuildTaxLine(TeklifVermeExportRequest req)
        {
            var vd = TeklifVermeExportCommon.Display(req.VergiDairesi);
            var no = TeklifVermeExportCommon.Display(req.VergiTcNo);
            if (string.IsNullOrEmpty(vd) && string.IsNullOrEmpty(no))
                return "";
            if (string.IsNullOrEmpty(vd))
                return no;
            if (string.IsNullOrEmpty(no))
                return vd;
            return $"{vd}-{no}";
        }

        double MeasureColumnFieldsHeight(double width, params (string Label, string Value)[] fields)
        {
            double h = 0;
            for (int i = 0; i < fields.Length; i++)
            {
                h += MeasureFieldHeight(width, fields[i].Label, fields[i].Value);
                if (i < fields.Length - 1)
                    h += 4;
            }

            return h;
        }

        double MeasureFieldHeight(double width, string label, string value)
        {
            double labelH = MeasureTextFormatterHeight(label, _f8b, width, 24);
            double valueH = Math.Max(10, MeasureTextFormatterHeight(value, _f8, width, 56));
            return labelH + 1 + valueH;
        }

        double DrawColumnField(double x, double y, double width, string label, string value)
        {
            var brush = new XSolidBrush(FormText);
            double labelH = MeasureTextFormatterHeight(label, _f8b, width, 24);
            DrawFakeBoldWrappedClipped(_g, label, _f8b, brush, new XRect(x, y, width, labelH),
                XParagraphAlignment.Left);

            double vy = y + labelH + 1;
            double valueH = Math.Max(10, MeasureTextFormatterHeight(value, _f8, width, 56));
            DrawTextWrappedClipped(_g, value, _f8, brush, new XRect(x, vy, width, valueH),
                XParagraphAlignment.Left);
            return labelH + 1 + valueH;
        }

        void DrawKikIntro()
        {
            const double maxH = 80;
            _y += 4;
            var text = TeklifVermePdfConstants.BuildKikIntroParagraph(_req.KikBend);
            double th = MeasureTextFormatterHeight(text, _f8, _contentWidth, maxH);
            double blockH = Math.Clamp(th + 4, 20, maxH + 8);
            EnsureSpace(blockH + 10);
            DrawTextWrappedClipped(_g, text, _f8, new XSolidBrush(FormText),
                new XRect(Margin, _y, _contentWidth, blockH));
            _y += blockH + 10;
        }

        void DrawTableSectionTitle()
        {
            EnsureSpace(22);
            double titleWidth = MeasureTextWidth(TeklifVermePdfConstants.TableTitle, _f9);
            double titleX = (_page.Width.Point - titleWidth) / 2;
            DrawSectionTitleString(_g, TeklifVermePdfConstants.TableTitle, _f9, new XSolidBrush(FormText),
                new XPoint(titleX, _y));
            _y += 16;
        }

        void DrawTable()
        {
            var lines = _req.Lines ?? new List<TeklifVermeLineItem>();
            if (lines.Count == 0)
            {
                _g.DrawString("Kalem satırı bulunmamaktadır.", _f8, new XSolidBrush(MutedColor), new XPoint(Margin, _y));
                _y += 20;
                return;
            }

            DrawTableHeaderRow();

            for (int i = 0; i < lines.Count; i++)
            {
                int sira = i + 1;
                double rowH = MeasureTableRowHeight(lines[i], sira);

                if (_y + rowH + 4 > _maxY && _y > _tableSegmentTop + _tableHeaderRowH)
                    FlushTableSegmentVerticals(_y);

                EnsureSpace(rowH + 4);
                if (_tableHeaderDrawnOnPage != _doc.PageCount)
                    DrawTableHeaderRow();

                DrawTableDataRow(sira, lines[i], rowH);
                _y += rowH;
                _g.DrawLine(LightRulePen, Margin, _y, _page.Width.Point - Margin, _y);
                _y += 2;
            }

            FlushTableSegmentVerticals(_y - 2);
        }

        double MeasureTableRowHeight(TeklifVermeLineItem line, int sira)
        {
            var cells = BuildRowCells(sira, line);
            double hm = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                var align = i == 0 || i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                double h = MeasureTextFormatterHeight(cells[i], _tableBody, TableCellInnerWidth(i),
                    TableCellWrapMaxHeight, align);
                hm = Math.Max(hm, h);
            }

            double numericRow = Math.Max(_tableBody.Size * 1.35, 11);
            return Math.Clamp(
                Math.Max(numericRow, hm + 2 * TableCellPadV),
                TableRowMinHeight,
                TableRowMaxHeight);
        }

        string[] BuildRowCells(int sira, TeklifVermeLineItem line) => new[]
        {
            sira.ToString(CultureInfo.InvariantCulture),
            WrapCodeAtDots(TeklifVermeExportCommon.Display(line.Kodu), _tableBody, TableCellInnerWidth(ColKodIndex)),
            TeklifVermeExportCommon.FormatMalHizmetCinsi(line),
            FormatMiktar(ResolveOfferedMiktar(line)),
            TeklifVermeExportCommon.Display(line.Birim),
            FormatBirimFiyat(line),
            FormatTutar(line),
        };

        double MeasureTableHeaderRowHeight()
        {
            const double minH = 10;
            const double maxH = 16;
            double h = minH;
            for (int i = 0; i < TableHeaders.Length; i++)
            {
                var align = i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                double textH = MeasureTextFormatterHeight(
                    TableHeaders[i], _tableBody, TableCellInnerWidth(i), 18, align);
                h = Math.Max(h, textH + 2 * TableHeaderCellPadV);
            }

            return Math.Min(maxH, Math.Ceiling(h));
        }

        void DrawTableHeaderRow()
        {
            _tableHeaderRowH = MeasureTableHeaderRowHeight();
            EnsureSpace(_tableHeaderRowH + 8);
            double x = Margin;
            double y = _y;
            _g.DrawRectangle(TableHeaderFill, Margin, y, _contentWidth, _tableHeaderRowH);
            _g.DrawLine(LightRulePen, Margin, y, _page.Width.Point - Margin, y);

            for (int i = 0; i < TableHeaders.Length; i++)
            {
                var clipRect = new XRect(x + TableCellPadH, y + TableHeaderCellPadV, _colW[i] - 2 * TableCellPadH,
                    _tableHeaderRowH - 2 * TableHeaderCellPadV);
                var align = i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                DrawFakeBoldWrappedClipped(_g, TableHeaders[i], _tableBody, new XSolidBrush(FormText), clipRect, align);
                x += _colW[i];
            }

            _g.DrawLine(LightRulePen, Margin, y + _tableHeaderRowH, _page.Width.Point - Margin, y + _tableHeaderRowH);
            _tableSegmentTop = y;
            _y += _tableHeaderRowH;
            _tableHeaderDrawnOnPage = _doc.PageCount;
        }

        void DrawTableDataRow(int sira, TeklifVermeLineItem line, double rowH)
        {
            var cells = BuildRowCells(sira, line);
            double x = Margin;
            double y = _y;
            var rowBrush = sira % 2 == 0 ? TableRowAltFill : TableRowFill;
            _g.DrawRectangle(rowBrush, Margin, y, _contentWidth, rowH);
            var textBrush = new XSolidBrush(FormText);

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = new XRect(x + TableCellPadH, y + TableCellPadV, _colW[i] - 2 * TableCellPadH,
                    rowH - 2 * TableCellPadV);
                var align = i == 0 || i >= 3 ? XParagraphAlignment.Center : XParagraphAlignment.Left;
                DrawTextWrappedClipped(_g, cells[i], _tableBody, textBrush, cell, align);
                x += _colW[i];
            }
        }

        void DrawTotals()
        {
            EnsureSpace(52);
            _y += 6;
            var brush = new XSolidBrush(FormText);
            const double labelGap = 8;

            string numericTotal = "";
            string wordsTotal = "";
            if (_req.DipToplamTutar.HasValue)
            {
                var pb = TeklifVermeExportCommon.ResolveTargetCurrency(_req);
                numericTotal =
                    $"{TeklifVermeExportCommon.FormatMoney(_req.DipToplamTutar)} {pb}";
                wordsTotal = TurkishMoneyWords.Format(_req.DipToplamTutar.Value, pb);
            }

            double numericLabelW = MeasureTextWidth(TeklifVermePdfConstants.TotalNumericLabel, _f8b) + labelGap;
            DrawFakeBoldString(_g, TeklifVermePdfConstants.TotalNumericLabel, _f8b, brush, new XPoint(Margin, _y));
            if (!string.IsNullOrEmpty(numericTotal))
            {
                _g.DrawString(numericTotal, _f8b, brush, new XPoint(Margin + numericLabelW, _y),
                    XStringFormats.TopLeft);
            }

            _y += 12;
            double wordsLabelW = MeasureTextWidth(TeklifVermePdfConstants.TotalWordsLabel, _f8b) + labelGap;
            DrawFakeBoldString(_g, TeklifVermePdfConstants.TotalWordsLabel, _f8b, brush, new XPoint(Margin, _y));
            if (!string.IsNullOrEmpty(wordsTotal))
            {
                double wordsW = _contentWidth - wordsLabelW;
                double wordsH = Math.Max(10, MeasureTextFormatterHeight(wordsTotal, _f8b, wordsW, 28));
                DrawTextWrappedClipped(_g, wordsTotal, _f8b, brush,
                    new XRect(Margin + wordsLabelW, _y, wordsW, wordsH), XParagraphAlignment.Left);
                _y += Math.Max(12, wordsH);
            }
            else
            {
                _y += 16;
            }
        }

        void DrawConditions()
        {
            _y += SectionBlockGap;
            EnsureSpace(28);
            double titleWidth = MeasureTextWidth(TeklifVermePdfConstants.ConditionsTitle, _f9);
            double titleX = (_page.Width.Point - titleWidth) / 2;
            DrawSectionTitleString(_g, TeklifVermePdfConstants.ConditionsTitle, _f9, new XSolidBrush(FormText),
                new XPoint(titleX, _y));
            _y += 14;

            var textBrush = new XSolidBrush(FormText);
            var clauses = TeklifVermePdfConstants.ConditionClauses;
            double numColW = ConditionNumWidth;
            for (int i = 0; i < clauses.Length; i++)
            {
                numColW = Math.Max(numColW,
                    MeasureTextWidth($"{i + 1}.", _f8b) + 2);
            }

            double textX = Margin + numColW + ConditionNumGap;
            double textWidth = _contentWidth - numColW - ConditionNumGap;

            for (int i = 0; i < clauses.Length; i++)
            {
                string num = $"{i + 1}.";
                string clause = clauses[i];
                double h = MeasureTextFormatterHeight(clause, _f8, textWidth, 120);

                if (_y + h > _maxY)
                    NewPage(true);

                DrawFakeBoldInRect(_g, num, _f8b, textBrush,
                    new XRect(Margin, _y, numColW, h), XStringFormats.TopLeft);
                DrawTextWrappedClipped(_g, clause, _f8, textBrush,
                    new XRect(textX, _y, textWidth, h), XParagraphAlignment.Left);
                _y += h + 3;
            }

            _y += 6;
        }

        void DrawSignatureBlock()
        {
            const double tightLineH = 10;
            double leftX = Margin + _contentWidth * (SignatureColA / SignatureSheetWidth);
            double leftColW = _contentWidth * (SignatureColB / SignatureSheetWidth);
            double rightX = Margin + _contentWidth *
                ((SignatureColA + SignatureColB + SignatureColsCde) / SignatureSheetWidth);
            double rightColW = _contentWidth * (SignatureColFg / SignatureSheetWidth);
            var brush = new XSolidBrush(FormText);

            string firmaAdi = TeklifVermeExportCommon.Display(_req.UsrFirmaAdi);
            string genelMudur = TeklifVermeExportCommon.Display(_req.GenelMudurAdi);
            // string alinmaValue = FormatTeklifAlinmaTarihi(_req);

            double acceptBlockH = Math.Max(
                MeasureTextFormatterHeight(
                    TeklifVermePdfConstants.AcceptanceText, _f8, rightColW, 48, XParagraphAlignment.Center),
                tightLineH * 2);
            double stampY = _y + tightLineH * 2;
            double leftH = (string.IsNullOrEmpty(firmaAdi) ? 0 : tightLineH)
                + (string.IsNullOrEmpty(genelMudur) ? 0 : tightLineH * 2);
            double rightH = Math.Max(acceptBlockH, stampY + tightLineH - _y);
            EnsureSpace(Math.Max(leftH, rightH) + 8);

            double startY = _y;

            DrawTextWrappedClipped(_g, TeklifVermePdfConstants.AcceptanceText, _f8, brush,
                new XRect(rightX, startY, rightColW, acceptBlockH), XParagraphAlignment.Center);

            _g.DrawString(TeklifVermePdfConstants.StampSignLabel, _f8, brush,
                new XRect(rightX, stampY, rightColW, tightLineH), XStringFormats.TopCenter);

            // DrawFakeBoldWrappedClipped(_g, TeklifVermePdfConstants.TeklifAlinmaTarihiLabel, _f8b, brush,
            //     new XRect(rightX, stampY + tightLineH, rightColW, alinmaLabelH), XParagraphAlignment.Center);
            // if (!string.IsNullOrEmpty(alinmaValue))
            // {
            //     DrawTextWrappedClipped(_g, alinmaValue, _f8, brush,
            //         new XRect(rightX, stampY + tightLineH + alinmaLabelH, rightColW, alinmaValueH),
            //         XParagraphAlignment.Center);
            // }

            double leftY = startY;
            if (!string.IsNullOrEmpty(firmaAdi))
            {
                DrawFakeBoldString(_g, firmaAdi, _f8b, brush, new XPoint(leftX, leftY));
                leftY += tightLineH;
            }

            if (!string.IsNullOrEmpty(genelMudur))
            {
                _g.DrawString(genelMudur, _f8, brush,
                    new XRect(leftX, leftY, leftColW, tightLineH), XStringFormats.TopLeft);
                leftY += tightLineH;
                _g.DrawString(TeklifVermePdfConstants.GenelMudurTitle, _f8, brush,
                    new XRect(leftX, leftY, leftColW, tightLineH), XStringFormats.TopLeft);
                leftY += tightLineH;
            }

            _y = Math.Max(leftY, stampY + tightLineH) + 8;
        }
    }
}
