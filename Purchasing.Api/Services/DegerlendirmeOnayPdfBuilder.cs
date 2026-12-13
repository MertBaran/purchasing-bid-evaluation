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

/// <summary>ONAY BELGESİ — orn-degerlendirme-onay.pdf; seçili firma başına form kopyası.</summary>
public static class DegerlendirmeOnayPdfBuilder
{
    static readonly object PdfFontResolverLock = new();

    static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;
    const double Margin = 36;
    const double FooterReserve = 24;
    const double LogoWidth = 120;
    const double LogoHeight = 48;
    const double FakeBoldOffset = 0.32;
    const double CellPadH = 4;
    const double CellPadV = 3;
    const double OuterPenWidth = 1.1;
    const double InnerPenWidth = 0.55;
    const double LabelColRatio = 0.38;
    const double ColonColW = 14;
    const double EconomicAmountColW = 90;
    const double DigerAciklamaMinH = 72;
    // Alım Görevlisi satırı eklendiği için ONAY gövdesine eskisi kadar yer kalsın diye artırıldı.
    const double SignatureBlockMinH = 174;
    const double AlimGorevlisiRowH = 24;
    const double AlimGorevlisiLabelW = 110;

    static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
    static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
    static readonly XPen OuterPen = new(XColors.Black, OuterPenWidth);
    static readonly XPen InnerPen = new(XColors.Black, InnerPenWidth);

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

    public static void Write(ExportRequest request, Stream stream)
    {
        EnsurePdfFontResolver();
        MukayeseExportCommon.PrepareExportLogo(request);

        var doc = new PdfDocument();
        doc.Info.Title = DegerlendirmeOnayPdfConstants.DocumentTitle;

        var selected = MukayeseExportCommon.EnumerateSelectedSupplierTotals(request);
        if (selected.Count == 0)
        {
            var page = doc.AddPage();
            page.Size = PageSize.A4;
            using var gfx = XGraphics.FromPdfPage(page);
            DrawEmptyForm(gfx, page, request);
        }
        else
        {
            for (int i = 0; i < selected.Count; i++)
            {
                var firm = selected[i];
                var page = doc.AddPage();
                page.Size = PageSize.A4;
                using var gfx = XGraphics.FromPdfPage(page);
                DrawFormCopy(gfx, page, request, firm, i + 1, selected.Count);
            }
        }

        AppendFooters(doc);
        doc.Save(stream, false);
    }

    public static byte[] ToByteArray(ExportRequest request)
    {
        using var ms = new MemoryStream();
        Write(request, ms);
        return ms.ToArray();
    }

    static void AppendFooters(PdfDocument doc)
    {
        int total = doc.PageCount;
        var font = new XFont(PdfFontFamily, 7);
        var brush = new XSolidBrush(MutedColor);
        for (int i = 0; i < total; i++)
        {
            var page = doc.Pages[i];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            double w = page.Width.Point;
            double h = page.Height.Point;
            gfx.DrawString($"Sayfa {i + 1} / {total}", font, brush,
                new XRect(Margin, h - Margin - 4, w - 2 * Margin, 10), XStringFormats.BottomCenter);
        }
    }

    static void DrawEmptyForm(XGraphics gfx, PdfPage page, ExportRequest request)
    {
        var empty = new MukayeseExportCommon.FiyatArastirmaSupplierRow
        {
            SupplierId = 0,
            SupplierDisplay = "—",
            TotalAmount = 0,
        };
        DrawFormCopy(gfx, page, request, empty, 1, 1);
    }

    static void DrawFormCopy(
        XGraphics gfx,
        PdfPage page,
        ExportRequest request,
        MukayeseExportCommon.FiyatArastirmaSupplierRow firm,
        int firmIndex,
        int totalFirms)
    {
        double pageW = page.Width.Point;
        double pageH = page.Height.Point;
        double contentLeft = Margin;
        double contentTop = Margin;
        double contentW = pageW - 2 * Margin;
        double contentBottom = pageH - Margin - FooterReserve;
        double contentH = contentBottom - contentTop;

        gfx.DrawRectangle(OuterPen, contentLeft, contentTop, contentW, contentH);

        var f8 = new XFont(PdfFontFamily, 8);
        var f8Bold = new XFont(PdfFontFamily, 8, XFontStyleEx.Bold);
        var f9Bold = new XFont(PdfFontFamily, 9, XFontStyleEx.Bold);
        var fTitle = new XFont(PdfFontResolver.TitleFontFamily, 10, XFontStyleEx.Bold);
        var brush = new XSolidBrush(FormText);

        double y = contentTop;
        double labelW = contentW * LabelColRatio;
        double valueW = contentW - labelW - ColonColW;

        // Title row: logo + ONAY BELGESİ
        double titleH = Math.Max(LogoHeight + 8, 36);
        TryDrawLogo(gfx, request.LogoBase64,
            new XRect(contentLeft + 6, y + 4, LogoWidth, LogoHeight));
        DrawFakeBoldCentered(gfx, DegerlendirmeOnayPdfConstants.DocumentTitle, fTitle, brush,
            new XRect(contentLeft, y, contentW, titleH));
        y += titleH;
        DrawHLine(gfx, contentLeft, contentW, y);

        string idare = string.IsNullOrWhiteSpace(request.UsrFirmaAdi)
            ? ""
            : request.UsrFirmaAdi.Trim();
        string belgeTarih = MukayeseExportCommon.FormatDocumentHeaderDate(request.DocumentDate);
        string belgeSayisi = MukayeseExportCommon.FormatOnayBelgesiSayisi(
            request.DegerlendirmeBelgeNo, firmIndex, totalFirms);
        string isinAdi = request.IsinAdi?.Trim() ?? "";
        string yaklasikText = MukayeseExportCommon.FormatOptionalAmountWithCurrency(
            request, request.YaklasikMaliyet);
        string odenekText = MukayeseExportCommon.FormatOptionalAmountWithCurrency(
            request, request.KullanilabilirOdenekTutari);
        string butceTertibi = request.ButceTertibi?.Trim() ?? "";
        string avans = MukayeseExportCommon.FormatYesNoDisplay(request.AvansVerilecekMi);
        string ihale = request.IhaleVeyaAlimTuru?.Trim() ?? "";
        string fiyatFarki = MukayeseExportCommon.FormatFiyatFarkiDayanagi(
            request.FiyatFarkiOdenecekMi, request.FiyatFarkiDayanak);
        string diger = BuildDigerAciklamalar(request);
        string ekonomikAd = firm.SupplierDisplay ?? "";
        string ekonomikTutar = firm.SupplierId == 0
            ? ""
            : MukayeseExportCommon.FormatAmountWithCurrency(request, firm.TotalAmount);

        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelIdareninAdi, idare, f8Bold, f8, brush);
        y = DrawBelgeTarihSayisiRow(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            belgeTarih, belgeSayisi, f8Bold, f8, brush);

        y = DrawSectionHeader(gfx, contentLeft, y, contentW,
            DegerlendirmeOnayPdfConstants.SectionAlimBilgileri, f9Bold, brush);

        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelIsinAdi, isinAdi, f8Bold, f8, brush);
        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelYaklasikMaliyet, yaklasikText, f8Bold, f8, brush);
        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelKullanilabilirOdenek, odenekText, f8Bold, f8, brush);
        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelButceTertibi, butceTertibi, f8Bold, f8, brush);
        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelAvans, avans, f8Bold, f8, brush);
        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelIhaleVeyaAlimTuru, ihale, f8Bold, f8, brush);
        y = DrawLabelColonValue(gfx, contentLeft, y, contentW, labelW, ColonColW, valueW,
            DegerlendirmeOnayPdfConstants.LabelFiyatFarki, fiyatFarki, f8Bold, f8, brush);
        y = DrawEconomicRow(gfx, contentLeft, y, contentW, labelW,
            ekonomikAd, ekonomikTutar, f8Bold, f8, brush);

        y = DrawSectionHeader(gfx, contentLeft, y, contentW,
            DegerlendirmeOnayPdfConstants.SectionDigerAciklamalar, f9Bold, brush);

        double digerH = Math.Max(DigerAciklamaMinH,
            MeasureWrappedHeight(diger, f8, contentW - 2 * CellPadH, 200) + 2 * CellPadV);
        double remainingForSig = contentBottom - y - digerH;
        if (remainingForSig < SignatureBlockMinH)
        {
            digerH = Math.Max(40, contentBottom - y - SignatureBlockMinH);
            remainingForSig = SignatureBlockMinH;
        }

        DrawWrappedClipped(gfx, diger, f8, brush,
            new XRect(contentLeft + CellPadH, y + CellPadV, contentW - 2 * CellPadH, digerH - 2 * CellPadV));
        y += digerH;
        DrawHLine(gfx, contentLeft, contentW, y);

        DrawSignatureBlock(gfx, contentLeft, y, contentW, contentBottom - y, request, belgeTarih,
            f8, f8Bold, f9Bold, brush);
    }

    static double DrawSectionHeader(
        XGraphics gfx, double left, double y, double contentW, string title, XFont font, XBrush brush)
    {
        double h = 22;
        DrawFakeBoldCentered(gfx, title, font, brush, new XRect(left, y, contentW, h));
        y += h;
        DrawHLine(gfx, left, contentW, y);
        return y;
    }

    static double DrawLabelColonValue(
        XGraphics gfx,
        double left,
        double y,
        double contentW,
        double labelW,
        double colonW,
        double valueW,
        string label,
        string value,
        XFont labelFont,
        XFont valueFont,
        XBrush brush)
    {
        double textW = valueW - 2 * CellPadH;
        double valueH = MeasureWrappedHeight(value ?? "", valueFont, textW, 160);
        double labelH = MeasureWrappedHeight(label, labelFont, labelW - 2 * CellPadH, 80);
        double h = Math.Max(18, Math.Max(labelH, valueH) + 2 * CellPadV);

        DrawFakeBold(gfx, label, labelFont, brush,
            new XRect(left + CellPadH, y + CellPadV, labelW - 2 * CellPadH, h - 2 * CellPadV));
        gfx.DrawString(":", valueFont, brush,
            new XRect(left + labelW, y, colonW, h), XStringFormats.Center);
        DrawWrappedClipped(gfx, value ?? "", valueFont, brush,
            new XRect(left + labelW + colonW + CellPadH, y + CellPadV, textW, h - 2 * CellPadV));

        DrawVLine(gfx, left + labelW, y, h);
        DrawVLine(gfx, left + labelW + colonW, y, h);
        y += h;
        DrawHLine(gfx, left, contentW, y);
        return y;
    }

    static double DrawBelgeTarihSayisiRow(
        XGraphics gfx,
        double left,
        double y,
        double contentW,
        double labelW,
        double colonW,
        double valueW,
        string dateText,
        string belgeSayisi,
        XFont labelFont,
        XFont valueFont,
        XBrush brush)
    {
        double h = 20;
        DrawFakeBold(gfx, DegerlendirmeOnayPdfConstants.LabelBelgeTarihVeSayisi, labelFont, brush,
            new XRect(left + CellPadH, y + CellPadV, labelW - 2 * CellPadH, h - 2 * CellPadV));
        gfx.DrawString(":", valueFont, brush,
            new XRect(left + labelW, y, colonW, h), XStringFormats.Center);

        double vx = left + labelW + colonW + CellPadH;
        double vw = valueW - 2 * CellPadH;
        string tarih = dateText ?? "";
        double tarihW = string.IsNullOrEmpty(tarih)
            ? 56
            : Math.Ceiling(gfx.MeasureString(tarih, valueFont).Width) + 4;
        tarihW = Math.Min(tarihW, Math.Max(40, vw - 24));

        gfx.DrawString(tarih, valueFont, brush,
            new XRect(vx, y, tarihW, h), XStringFormats.CenterLeft);

        // Tarihin hemen bitiminde dikey çizgi; sayısı çizginin hemen sağında sola yaslı.
        double splitX = vx + tarihW;
        DrawVLine(gfx, splitX, y, h);
        gfx.DrawString(belgeSayisi ?? "", valueFont, brush,
            new XRect(splitX + CellPadH, y, Math.Max(12, vw - tarihW - CellPadH), h),
            XStringFormats.CenterLeft);

        DrawVLine(gfx, left + labelW, y, h);
        DrawVLine(gfx, left + labelW + colonW, y, h);
        y += h;
        DrawHLine(gfx, left, contentW, y);
        return y;
    }

    static double DrawEconomicRow(
        XGraphics gfx,
        double left,
        double y,
        double contentW,
        double labelW,
        string firmName,
        string amount,
        XFont labelFont,
        XFont valueFont,
        XBrush brush)
    {
        double midW = contentW - labelW - EconomicAmountColW;
        double firmH = MeasureWrappedHeight(firmName ?? "", valueFont, midW - 2 * CellPadH, 120);
        double labelH = MeasureWrappedHeight(
            DegerlendirmeOnayPdfConstants.LabelEkonomikEnUygun, labelFont, labelW - 2 * CellPadH, 80);
        double h = Math.Max(22, Math.Max(firmH, labelH) + 2 * CellPadV);

        DrawFakeBold(gfx, DegerlendirmeOnayPdfConstants.LabelEkonomikEnUygun, labelFont, brush,
            new XRect(left + CellPadH, y + CellPadV, labelW - 2 * CellPadH, h - 2 * CellPadV));
        DrawWrappedClipped(gfx, firmName ?? "", valueFont, brush,
            new XRect(left + labelW + CellPadH, y + CellPadV, midW - 2 * CellPadH, h - 2 * CellPadV));
        gfx.DrawString(amount ?? "", valueFont, brush,
            new XRect(left + labelW + midW + CellPadH, y, EconomicAmountColW - 2 * CellPadH, h),
            XStringFormats.CenterRight);

        DrawVLine(gfx, left + labelW, y, h);
        DrawVLine(gfx, left + labelW + midW, y, h);
        y += h;
        DrawHLine(gfx, left, contentW, y);
        return y;
    }

    static string FirstNonEmpty(params string?[] values)
    {
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v))
                return v.Trim();
        }
        return "";
    }

    static string BuildDigerAciklamalar(ExportRequest request) =>
        string.IsNullOrWhiteSpace(request.MukayeseAciklama)
            ? ""
            : request.MukayeseAciklama.Trim();

    static void DrawSignatureBlock(
        XGraphics gfx,
        double left,
        double y,
        double contentW,
        double height,
        ExportRequest request,
        string dateText,
        XFont f8,
        XFont f8Bold,
        XFont f9Bold,
        XBrush brush)
    {
        double blockTop = y;
        double half = contentW / 2;

        // Alım Görevlisi: tam genişlikte etiket + isim satırı; ONAY kutularından bağımsız.
            string ad = FirstNonEmpty(request.AlimGorevlisiAdSoyad, request.AsilGorevli);

        DrawFakeBold(gfx, DegerlendirmeOnayPdfConstants.LabelAlimGorevlisi, f9Bold, brush,
            new XRect(left + CellPadH, y + CellPadV,
                AlimGorevlisiLabelW - 2 * CellPadH, AlimGorevlisiRowH - 2 * CellPadV));
        gfx.DrawString(ad, f8, brush,
            new XRect(left + AlimGorevlisiLabelW + CellPadH, y,
                contentW - AlimGorevlisiLabelW - 2 * CellPadH, AlimGorevlisiRowH),
            XStringFormats.CenterLeft);
        DrawVLine(gfx, left + AlimGorevlisiLabelW, y, AlimGorevlisiRowH);
        y += AlimGorevlisiRowH;
        DrawHLine(gfx, left, contentW, y);

        // ONAY başlığı tam genişlikte; alttaki iki kutunun ortak başlığı.
        double headerH = 18;
        DrawFakeBoldCentered(gfx, DegerlendirmeOnayPdfConstants.LabelOnay, f9Bold, brush,
            new XRect(left, y, contentW, headerH));
        y += headerH;
        DrawHLine(gfx, left, contentW, y);

        double bodyTop = y;
        double bodyH = blockTop + height - bodyTop;
        DrawVLine(gfx, left + half, bodyTop, bodyH);

        // Left: petition
        double lx = left + CellPadH;
        double lw = half - 2 * CellPadH;
        double ly = bodyTop + CellPadV;
        DrawWrappedClipped(gfx, DegerlendirmeOnayPdfConstants.AlimGorevlisiPetition, f8, brush,
            new XRect(lx, ly, lw, 48));

        // ly += 52;
        // string unvan = string.IsNullOrWhiteSpace(request.AlimGorevlisiUnvan)
        //     ? ""
        //     : request.AlimGorevlisiUnvan.Trim();
        // DrawNameTitleLines(gfx, lx, ly, lw, ad, unvan, f8, f8Bold, brush);

        // Right: Uygundur / date / Harcama Yetkilisi / GM
        double rx = left + half + CellPadH;
        double rw = half - 2 * CellPadH;
        double ry = bodyTop + 10;
        DrawFakeBoldCentered(gfx, DegerlendirmeOnayPdfConstants.OnayUygundur, f9Bold, brush,
            new XRect(rx, ry, rw, 14));
        ry += 16;
        gfx.DrawString(dateText ?? "", f8, brush, new XRect(rx, ry, rw, 12), XStringFormats.TopCenter);
        ry += 16;
        DrawFakeBoldCentered(gfx, DegerlendirmeOnayPdfConstants.OnayHarcamaYetkilisi, f8Bold, brush,
            new XRect(rx, ry, rw, 12));
        ry += 16;

        string gm = string.IsNullOrWhiteSpace(request.GenelMudurAdi)
            ? ""
            : request.GenelMudurAdi.Trim();
        gfx.DrawString(gm, f8Bold, brush, new XRect(rx, ry, rw, 12), XStringFormats.TopCenter);
        ry += 14;
        gfx.DrawString(DegerlendirmeOnayPdfConstants.OnayGenelMudurTitle, f8, brush,
            new XRect(rx, ry, rw, 12), XStringFormats.TopCenter);
    }

    static void DrawNameTitleLines(
        XGraphics gfx,
        double x,
        double y,
        double w,
        string ad,
        string unvan,
        XFont f8,
        XFont f8Bold,
        XBrush brush)
    {
        double labelW = 70;
        gfx.DrawString(DegerlendirmeOnayPdfConstants.LabelAdiSoyadi + ":", f8Bold, brush,
            new XRect(x, y, labelW, 12), XStringFormats.TopLeft);
        gfx.DrawString(ad ?? "", f8, brush,
            new XRect(x + labelW, y, w - labelW, 12), XStringFormats.TopLeft);
        y += 16;
        gfx.DrawString(DegerlendirmeOnayPdfConstants.LabelUnvani + ":", f8Bold, brush,
            new XRect(x, y, labelW, 12), XStringFormats.TopLeft);
        gfx.DrawString(unvan ?? "", f8, brush,
            new XRect(x + labelW, y, w - labelW, 12), XStringFormats.TopLeft);
    }

    static void DrawHLine(XGraphics gfx, double left, double contentW, double y) =>
        gfx.DrawLine(InnerPen, left, y, left + contentW, y);

    static void DrawVLine(XGraphics gfx, double x, double y, double h) =>
        gfx.DrawLine(InnerPen, x, y, x, y + h);

    static void DrawFakeBold(XGraphics gfx, string text, XFont font, XBrush brush, XRect rect)
    {
        DrawWrappedClipped(gfx, text, font, brush, rect);
        DrawWrappedClipped(gfx, text, font, brush,
            new XRect(rect.X + FakeBoldOffset, rect.Y, rect.Width, rect.Height));
    }

    static void DrawFakeBoldCentered(XGraphics gfx, string text, XFont font, XBrush brush, XRect rect)
    {
        gfx.DrawString(text, font, brush, rect, XStringFormats.Center);
        gfx.DrawString(text, font, brush,
            new XRect(rect.X + FakeBoldOffset, rect.Y, rect.Width, rect.Height), XStringFormats.Center);
    }

    static void DrawWrappedClipped(XGraphics gfx, string text, XFont font, XBrush brush, XRect rect)
    {
        if (string.IsNullOrEmpty(text) || rect.Width <= 1 || rect.Height <= 1)
            return;
        var gs = gfx.Save();
        try
        {
            gfx.IntersectClip(rect);
            var tf = new XTextFormatter(gfx) { Alignment = XParagraphAlignment.Left };
            tf.DrawString(text, font, brush, rect, XStringFormats.TopLeft);
        }
        finally
        {
            gfx.Restore(gs);
        }
    }

    static double MeasureWrappedHeight(string text, XFont font, double width, double maxHeight)
    {
        if (string.IsNullOrEmpty(text))
            return Math.Max(font.Size * 1.2, 10);
        using var d = new PdfDocument();
        d.AddPage();
        using var gfx = XGraphics.FromPdfPage(d.Pages[0]);
        var tf = new XTextFormatter(gfx) { Alignment = XParagraphAlignment.Left };
        var rect = new XRect(0, 0, Math.Max(8, width), maxHeight);
        tf.DrawString(text, font, XBrushes.Black, rect, XStringFormats.TopLeft);
        double h = tf.LayoutRectangle.Height;
        if (h <= 0 || double.IsNaN(h) || h >= maxHeight * 0.9)
            h = font.Size * 1.35 * Math.Max(1, Math.Ceiling(text.Length / Math.Max(8, width / (font.Size * 0.5))));
        return Math.Clamp(h + 2, font.Size * 1.1, maxHeight);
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
}
