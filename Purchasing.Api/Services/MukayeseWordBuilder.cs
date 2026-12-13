using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>
/// Word (DOCX): PDF ile aynı içerik; üstbilgi (grup/tarih), altbilgi (sayfa no), malzeme başlığı + seçim rozeti satırı.
/// </summary>
public static class MukayeseWordBuilder
{
    /// <summary>Karar Özeti detay tablosu ve firma özet tablosu — dar sütunlara sığması için malzeme kartı tablolarından biraz küçük punto.</summary>
    const int OzetTableFontHalfPoints = 18;
    const string BorderHex = "B4B4B4";
    const string HeaderFill = "EDEDED";
    const string WineRed = "800020";
    const string MutedHex = "616161";

    /// <summary>Seçim eksik satırlar — Excel ana sayfa ile aynı pembe-kırmızı.</summary>
    const string NoSelectionRowFillHex = MukayeseExportCommon.NoSelectionFillHex;

    /// <summary>16 pt başlık (Word yarım punto).</summary>
    const int MaterialTitleHalfPoints = 32;

    public static void Write(Stream stream, ExportRequest request)
    {
        if (request.Items.Count < 1)
            throw new InvalidOperationException("Items listesi boş olamaz.");
        if (request.Items[0].Quotes.Count < 1)
            throw new InvalidOperationException("İlk kalemin teklif listesi boş olamaz.");

        string headerValuesLine = MukayeseExportCommon.FormatDocumentHeaderValuesLine(request);
        string metaLine = MukayeseExportCommon.FormatDocumentMetaLine(request);
        string curSuffix = WordCurrencySuffix(request);

        using var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        main.Document = new Document();
        var body = main.Document.AppendChild(new Body());

        body.AppendChild(
            ParagraphBlock(
                "Satın Alma Teklif Değerlendirme ve Karar Formu",
                bold: true,
                fontSizeHalfPoints: 44,
                spacingAfterTwips: 120));

        body.AppendChild(
            ParagraphBlock(
                metaLine,
                bold: false,
                fontSizeHalfPoints: 20,
                colorHex: MutedHex,
                spacingBeforeTwips: 0,
                spacingAfterTwips: 200));

        var rateNote = (request.CurrencyExchangeRateNote ?? "").Trim();
        if (rateNote.Length > 0)
        {
            body.AppendChild(
                ParagraphBlock(
                    rateNote,
                    bold: false,
                    italic: true,
                    fontSizeHalfPoints: 18,
                    colorHex: MutedHex,
                    spacingBeforeTwips: 0,
                    spacingAfterTwips: 200));
        }

        for (int i = 0; i < request.Items.Count; i++)
            AppendItemCard(body, request, request.Items[i], i == 0);

        AppendKararOzetiSection(body, request, curSuffix);
        AppendFirmaOzetTable(body, request, curSuffix);
        AppendKararSonucuSection(body, request);

        ApplyHeaderFooterAndSection(main, body, headerValuesLine);

        main.Document.Save();
    }

    static void ApplyHeaderFooterAndSection(
        MainDocumentPart main,
        Body body,
        string metaLine)
    {
        var headerPart = main.AddNewPart<HeaderPart>();
        string headerId = main.GetIdOfPart(headerPart);
        headerPart.Header = new Header(
            new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Right }),
                new Run(
                    new RunProperties(
                        new FontSize { Val = "18" },
                        new FontSizeComplexScript { Val = "18" },
                        new Color { Val = MutedHex }),
                    new Text(metaLine)
                    {
                        Space = SpaceProcessingModeValues.Preserve,
                    })));

        var footerPart = main.AddNewPart<FooterPart>();
        string footerId = main.GetIdOfPart(footerPart);
        footerPart.Footer = new Footer(BuildFooterPageParagraph());

        var settingsPart = main.AddNewPart<DocumentSettingsPart>();
        settingsPart.Settings = new Settings(new UpdateFieldsOnOpen { Val = true });

        body.AppendChild(
            new SectionProperties(
                new HeaderReference { Type = HeaderFooterValues.Default, Id = headerId },
                new FooterReference { Type = HeaderFooterValues.Default, Id = footerId },
                new PageSize { Width = 11906, Height = 16838 },
                new PageMargin
                {
                    Top = 1440,
                    Right = 1440,
                    Bottom = 1440,
                    Left = 1440,
                    Header = 720,
                    Footer = 720,
                }));
    }

    static Paragraph BuildFooterPageParagraph()
    {
        var p = new Paragraph(new ParagraphProperties(new Justification { Val = JustificationValues.Center }));
        p.AppendChild(new Run(new Text("Sayfa ") { Space = SpaceProcessingModeValues.Preserve }));
        p.AppendChild(
            new SimpleField(new Run(new Text("1"))) { Instruction = " PAGE " });
        p.AppendChild(new Run(new Text(" / ") { Space = SpaceProcessingModeValues.Preserve }));
        p.AppendChild(
            new SimpleField(new Run(new Text("1"))) { Instruction = " NUMPAGES " });
        return p;
    }

    /// <summary>PDF <see cref="MukayesePdfBuilder"/> ile aynı para birimi gösterimi.</summary>
    static string WordCurrencySuffix(ExportRequest req)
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

    static void AppendItemCard(Body body, ExportRequest request, ExportItem item, bool isFirstItem)
    {
        var quotes = item.Quotes.OrderBy(q => q.SupplierId).ToList();
        bool noSelection = !item.SelectedSupplierId.HasValue && item.Quotes.Count > 0;
        string curForToplam = string.IsNullOrWhiteSpace(request.Currency)
            ? WordCurrencySuffix(request)
            : request.Currency.Trim();

        if (!isFirstItem)
            body.AppendChild(ParagraphBlock("", spacingBeforeTwips: 240, spacingAfterTwips: 0));

        body.AppendChild(BuildMaterialTitleRow(item, noSelection));
        body.AppendChild(ParagraphBlock("", spacingAfterTwips: 80));

        AppendItemMetaTwoColumn(body, item);

        body.AppendChild(BuildItemQuotesTable(item, quotes, curForToplam));

        body.AppendChild(
            ParagraphBlock(
                MukayeseExportCommon.ItemSelectionMissing(item)
                    ? "Malzeme Toplamı: —"
                    : $"Malzeme Toplamı: {MukayeseExportCommon.FormatMoney(MukayeseExportCommon.SelectedLineTotalForItem(item))} {curForToplam}",
                fontSizeHalfPoints: 22,
                spacingBeforeTwips: 0,
                spacingAfterTwips: 120));

        body.AppendChild(
            ParagraphBlock(
                "Gerekçe:",
                bold: true,
                fontSizeHalfPoints: 22,
                spacingBeforeTwips: 200,
                spacingAfterTwips: 40));
        body.AppendChild(
            ParagraphBlock(
                MukayeseExportCommon.DisplayJustification(item),
                fontSizeHalfPoints: 22,
                spacingAfterTwips: 0));
    }

    /// <summary>Malzeme adı (sol) + SEÇİM YAPILMADI (sağ, aynı satır).</summary>
    static Table BuildMaterialTitleRow(ExportItem item, bool noSelection)
    {
        var table = new Table();
        table.AppendChild(BorderlessTableProperties());

        var grid = new TableGrid(new GridColumn { Width = "3600" }, new GridColumn { Width = "1400" });
        table.AppendChild(grid);

        var row = new TableRow();

        var leftCell = new TableCell(
            new TableCellProperties(
                new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center },
                new TableCellWidth { Width = "3600", Type = TableWidthUnitValues.Dxa }),
            ParagraphBlock(
                item.Material,
                bold: true,
                fontSizeHalfPoints: MaterialTitleHalfPoints,
                spacingBeforeTwips: 0,
                spacingAfterTwips: 0));

        var rightPara = noSelection
            ? ParagraphBlock(
                "SEÇİM YAPILMADI",
                bold: true,
                fontSizeHalfPoints: 20,
                colorHex: WineRed,
                rightAlign: true,
                spacingBeforeTwips: 0,
                spacingAfterTwips: 0)
            : new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Right }),
                new Run(new Text(" ") { Space = SpaceProcessingModeValues.Preserve }));

        var rightCell = new TableCell(
            new TableCellProperties(
                new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center },
                new TableCellWidth { Width = "1400", Type = TableWidthUnitValues.Dxa }),
            rightPara);

        row.AppendChild(leftCell);
        row.AppendChild(rightCell);
        table.AppendChild(row);

        return table;
    }

    static void AppendItemMetaTwoColumn(Body body, ExportItem item)
    {
        string metaL1 =
            $"Kod: {item.Code}     ·     İhtiyaç: {MukayeseExportCommon.FormatQty(item.Quantity)} {item.Unit}";
        string metaL2 =
            $"İstenen teslim: {MukayeseExportCommon.FmtDate(item.RequestTerminDate)}     ·     KDV: {MukayeseExportCommon.FmtKdv(item.VatRate)}";
        string metaR1 =
            $"Tipi: {MukayeseExportCommon.DisplayMetaField(item.ItemType)}     ·     Ana Grubu: {MukayeseExportCommon.DisplayMetaField(item.MainGroup)}     ·     Alt Grubu: {MukayeseExportCommon.DisplayMetaField(item.SubGroup)}";
        string metaR2 =
            $"Marka: {MukayeseExportCommon.DisplayMetaField(item.Brand)}     ·     Model: {MukayeseExportCommon.DisplayMetaField(item.Model)}";
        string talepLine = $"Talep No(lar): {MukayeseExportCommon.DisplayRequestNumbers(item)}";

        var table = new Table();
        table.AppendChild(BorderlessTableProperties());

        var grid = new TableGrid(new GridColumn { Width = "2520" }, new GridColumn { Width = "2520" });
        table.AppendChild(grid);

        var r1 = new TableRow();
        r1.AppendChild(MetaDataCell(metaL1));
        r1.AppendChild(MetaDataCell(metaR1));
        table.AppendChild(r1);

        var r2 = new TableRow();
        r2.AppendChild(MetaDataCell(metaL2));
        r2.AppendChild(MetaDataCell(metaR2));
        table.AppendChild(r2);

        var r3 = new TableRow();
        r3.AppendChild(
            new TableCell(
                new TableCellProperties(new GridSpan { Val = 2 }),
                ParagraphBlock(talepLine, fontSizeHalfPoints: 20, spacingBeforeTwips: 0, spacingAfterTwips: 0)));
        table.AppendChild(r3);

        body.AppendChild(table);
        body.AppendChild(ParagraphBlock("", spacingAfterTwips: 100));
    }

    static TableCell MetaDataCell(string text)
    {
        return new TableCell(
            new TableCellProperties(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Top }),
            ParagraphBlock(text, fontSizeHalfPoints: 20, spacingBeforeTwips: 0, spacingAfterTwips: 40));
    }

    static TableProperties BorderlessTableProperties()
    {
        return new TableProperties(
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.None, Size = 0 },
                new BottomBorder { Val = BorderValues.None, Size = 0 },
                new LeftBorder { Val = BorderValues.None, Size = 0 },
                new RightBorder { Val = BorderValues.None, Size = 0 },
                new InsideHorizontalBorder { Val = BorderValues.None, Size = 0 },
                new InsideVerticalBorder { Val = BorderValues.None, Size = 0 }));
    }

    static Table BuildItemQuotesTable(ExportItem item, List<ExportQuote> quotes, string currencyCodeForToplam)
    {
        string toplamHdr = $"Toplam Tutar ({currencyCodeForToplam})";
        var table = CreateBorderedTable(10);

        var headerRow = new TableRow();
        foreach (var h in new[]
                 {
                     "#", "Cari Adı - Kodu", "Teklif No", "Teklif Miktarı", "Alınacak", "Birim Fiyat", "İskonto (%)",
                     toplamHdr, "Teslim",
                     "Seçim",
                 })
            headerRow.AppendChild(DataCell(h, header: true));

        table.AppendChild(headerRow);

        string? quoteRowFill = MukayeseExportCommon.ItemSelectionMissing(item) ? NoSelectionRowFillHex : null;

        for (var qi = 0; qi < quotes.Count; qi++)
        {
            var q = quotes[qi];
            bool sel = MukayeseExportCommon.IsQuoteSelected(item, q.SupplierId);
            var row = new TableRow();
            row.AppendChild(DataCell((qi + 1).ToString(), center: true, fillHex: quoteRowFill));
            row.AppendChild(DataCell(MukayeseExportCommon.FormatCariAdiKodu(q), wrap: true, fillHex: quoteRowFill));
            row.AppendChild(DataCell(MukayeseExportCommon.DisplayTeklifTalepNo(q), center: true, fillHex: quoteRowFill));
            row.AppendChild(DataCell(MukayeseExportCommon.FormatQty(q.TeklifMiktari), center: true, fillHex: quoteRowFill));
            row.AppendChild(
                DataCell(
                    sel ? MukayeseExportCommon.FormatQty(MukayeseExportCommon.EffectiveAlinacak(q)) : "—",
                    center: true,
                    fillHex: quoteRowFill));
            row.AppendChild(DataCell(MukayeseExportCommon.FormatMoney(q.UnitPrice), center: true, italic: q.IsMax, fillHex: quoteRowFill));
            row.AppendChild(
                DataCell(MukayeseExportCommon.FormatIskontoOrani(q.IskontoOrani), center: true, fillHex: quoteRowFill));
            row.AppendChild(
                DataCell(
                    MukayeseExportCommon.FormatQuoteRowTotalCell(item, q, sel),
                    center: true,
                    fillHex: quoteRowFill));
            row.AppendChild(DataCell(MukayeseExportCommon.FmtDate(q.QuoteTerminDate), center: true, fillHex: quoteRowFill));
            row.AppendChild(DataCell(sel ? "Evet" : "", center: true, fillHex: quoteRowFill));
            table.AppendChild(row);
        }

        return table;
    }

    /// <summary>Karar Özeti (ve sonrası) her zaman yeni sayfadan başlar.</summary>
    static void AppendPageBreak(Body body) =>
        body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));

    static void AppendKararOzetiSection(Body body, ExportRequest request, string curSuffix)
    {
        AppendPageBreak(body);

        body.AppendChild(
            ParagraphBlock(
                "Karar Özeti",
                bold: true,
                fontSizeHalfPoints: 28,
                spacingBeforeTwips: 0,
                spacingAfterTwips: 80));

        int totalTeklif = MukayeseExportCommon.CountDistinctSuppliersWithQuotes(request);
        int gecerliTeklif = MukayeseExportCommon.CountDistinctSelectedSuppliers(request);
        body.AppendChild(
            ParagraphBlock(
                $"Toplam teklif sayısı: {totalTeklif}     ·     Geçerli teklif sayısı: {gecerliTeklif}",
                fontSizeHalfPoints: 18,
                colorHex: MutedHex,
                spacingAfterTwips: 120));

        body.AppendChild(BuildOzetDetailTable(request));

        var grand = request.SelectedTotal ?? MukayeseExportCommon.SumSelected(request);
        body.AppendChild(
            ParagraphBlock(
                $"GENEL TOPLAM (seçilen teklifler):  {MukayeseExportCommon.FormatMoney(grand)} {curSuffix}".TrimEnd(),
                bold: true,
                fontSizeHalfPoints: 20,
                spacingBeforeTwips: 100,
                spacingAfterTwips: 120));
    }

    static Table BuildOzetDetailTable(ExportRequest request)
    {
        var table = CreateBorderedTable(12);
        var headerRow = new TableRow();
        foreach (var h in new[]
                 {
                     "#", "Malzeme", "Kod", "İstenen Teslim", "KDV (%)", "Anlaşılan Cari", "Teslim", "İhtiyaç",
                     "Alınacak", "Birim", "İskonto (%)", "Toplam Tutar",
                 })
            headerRow.AppendChild(OzetDataCell(h, header: true));

        table.AppendChild(headerRow);

        var ozetSıra = 0;
        foreach (var item in request.Items)
        {
            void AppendOzetRow(ExportQuote? sel, bool missing)
            {
                ozetSıra++;
                string? ozetFill = missing ? NoSelectionRowFillHex : null;
                var row = new TableRow();
                row.AppendChild(OzetDataCell(ozetSıra.ToString(), center: true, fillHex: ozetFill));
                row.AppendChild(OzetDataCell(item.Material, wrap: true, fillHex: ozetFill));
                row.AppendChild(OzetDataCell(item.Code, fillHex: ozetFill));
                row.AppendChild(OzetDataCell(MukayeseExportCommon.FmtDate(item.RequestTerminDate), center: true, fillHex: ozetFill));
                row.AppendChild(OzetDataCell(MukayeseExportCommon.FmtKdv(item.VatRate), center: true, fillHex: ozetFill));

                if (sel == null)
                {
                    row.AppendChild(OzetDataCell("—", center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell("—", center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(MukayeseExportCommon.FormatQty(item.Quantity), center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell("—", center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(item.Unit, center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell("—", center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell("—", center: true, fillHex: ozetFill));
                }
                else
                {
                    row.AppendChild(OzetDataCell(MukayeseExportCommon.FormatCariAdiKodu(sel), wrap: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(MukayeseExportCommon.FmtDate(sel.QuoteTerminDate), center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(MukayeseExportCommon.FormatQty(item.Quantity), center: true, fillHex: ozetFill));
                    row.AppendChild(
                        OzetDataCell(MukayeseExportCommon.FormatQty(MukayeseExportCommon.EffectiveAlinacak(sel)), center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(item.Unit, center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(MukayeseExportCommon.FormatIskontoOrani(sel.IskontoOrani), center: true, fillHex: ozetFill));
                    row.AppendChild(OzetDataCell(MukayeseExportCommon.FormatMoney(MukayeseExportCommon.SelectedAmount(sel)), center: true, fillHex: ozetFill));
                }

                table.AppendChild(row);
            }

            if (MukayeseExportCommon.ItemSelectionMissing(item))
            {
                AppendOzetRow(null, true);
                continue;
            }

            if (item.SupplierAllocations is { Count: > 0 } alloc)
            {
                foreach (var a in alloc)
                {
                    var sel = item.Quotes.FirstOrDefault(x => x.SupplierId == a.SupplierId);
                    if (sel != null) AppendOzetRow(sel, false);
                }

                continue;
            }

            AppendOzetRow(MukayeseExportCommon.SelectedQuote(item), false);
        }

        return table;
    }

    static void AppendFirmaOzetTable(Body body, ExportRequest request, string curSuffix)
    {
        var supplierGroups = MukayeseExportCommon.EnumerateSelectedItemQuotes(request)
            .GroupBy(x => x.Quote.SupplierId)
            .OrderBy(gr => gr.First().Quote.SupplierName)
            .ToList();

        var table = CreateBorderedTable(5);

        var headerRow = new TableRow();
        headerRow.AppendChild(OzetDataCell("#", header: true));
        headerRow.AppendChild(OzetDataCell("Cari Adı - Kodu", header: true));
        headerRow.AppendChild(OzetDataCell("Teklif No", header: true));
        headerRow.AppendChild(OzetDataCell("Malzeme (Kod), Alınacak Birim, Teslim", header: true));
        headerRow.AppendChild(OzetDataCell($"Tutar ({curSuffix})", header: true));
        table.AppendChild(headerRow);

        if (supplierGroups.Count == 0)
        {
            var emptyRow = new TableRow();
            emptyRow.AppendChild(OzetDataCell("Bu dokümanda firmadan seçilmiş kalem yok.", colSpan: 5));
            table.AppendChild(emptyRow);
            body.AppendChild(table);
            return;
        }

        var firmaSıra = 0;
        foreach (var grp in supplierGroups)
        {
            firmaSıra++;
            var q0 = grp.First().Quote;
            string firmCell = MukayeseExportCommon.FormatCariAdiKodu(q0);
            var materialsList = string.Join(
                Environment.NewLine,
                grp.Select(x => MukayeseExportCommon.FirmaOzetMalzemeSatir(x.Item, x.Quote)));
            var rowSum = grp.Sum(x => MukayeseExportCommon.SelectedAmount(x.Quote));

            var row = new TableRow();
            row.AppendChild(OzetDataCell(firmaSıra.ToString(), center: true));
            row.AppendChild(OzetDataCell(firmCell, wrap: true));
            row.AppendChild(OzetDataCell(MukayeseExportCommon.DisplayTeklifTalepNo(q0), center: true));
            row.AppendChild(OzetDataCell(materialsList, wrap: true));
            row.AppendChild(OzetDataCell(MukayeseExportCommon.FormatMoney(rowSum), center: true));
            table.AppendChild(row);
        }

        var sumByFirm = supplierGroups.Sum(gr => gr.Sum(x => MukayeseExportCommon.SelectedAmount(x.Quote)));
        var totalRow = new TableRow();
        totalRow.AppendChild(OzetDataCell("", header: true));
        totalRow.AppendChild(OzetDataCell("TOPLAM", header: true, colSpan: 3));
        totalRow.AppendChild(OzetDataCell($"{MukayeseExportCommon.FormatMoney(sumByFirm)} {curSuffix}".TrimEnd(), center: true, header: true));
        table.AppendChild(totalRow);

        body.AppendChild(table);
    }

    static void AppendKararSonucuSection(Body body, ExportRequest request)
    {
        body.AppendChild(
            ParagraphBlock(
                "Karar Sonucu",
                bold: true,
                fontSizeHalfPoints: 24,
                spacingBeforeTwips: 280,
                spacingAfterTwips: 80));
        body.AppendChild(
            ParagraphBlock(
                MukayeseExportCommon.DisplayKararSonucu(request),
                fontSizeHalfPoints: 22,
                spacingAfterTwips: 0));
    }

    static Table CreateBorderedTable(int columnCount)
    {
        var table = new Table();
        table.AppendChild(new TableProperties(
            new TableStyle { Val = "TableGrid" },
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex },
                new BottomBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex },
                new LeftBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex },
                new RightBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex })));

        var grid = new TableGrid();
        int[] widths = columnCount switch
        {
            10 => new[] { 420, 1900, 1150, 650, 650, 750, 650, 800, 650, 480 },
            // Malzeme (ix 1) ve Anlaşılan Cari (ix 5) genişletildi; toplam dxa önceki 12 sütun düzeniyle aynı (7580)
            12 => new[] { 320, 1480, 470, 520, 380, 1180, 630, 500, 500, 360, 380, 860 },
            // Cari, Teklif No, malzeme listesi; toplam dxa önceki 4 sütunla aynı (6280)
            4 => new[] { 320, 2150, 3150, 660 },
            5 => new[] { 320, 1700, 750, 2680, 830 },
            9 => new[] { 1900, 1150, 650, 650, 750, 650, 800, 650, 480 },
            11 => new[] { 1300, 550, 600, 420, 1000, 650, 520, 520, 400, 420, 820 },
            3 => new[] { 2000, 3200, 1800 },
            _ => Enumerable.Repeat(1200, columnCount).ToArray(),
        };
        for (int i = 0; i < columnCount; i++)
            grid.AppendChild(new GridColumn { Width = widths[i].ToString() });

        table.AppendChild(grid);
        return table;
    }

    /// <summary>Karar Özeti ve firma özet tabloları — küçültülmüş punto.</summary>
    static TableCell OzetDataCell(
        string text,
        bool header = false,
        bool wrap = false,
        bool rightAlign = false,
        bool center = false,
        bool bold = false,
        bool italic = false,
        int colSpan = 1,
        string? fillHex = null) =>
        DataCell(text, header, wrap, rightAlign, center, bold, italic, colSpan, fillHex, OzetTableFontHalfPoints);

    static TableCell DataCell(
        string text,
        bool header = false,
        bool wrap = false,
        bool rightAlign = false,
        bool center = false,
        bool bold = false,
        bool italic = false,
        int colSpan = 1,
        string? fillHex = null,
        int fontSizeHalfPoints = 20)
    {
        var pPr = new ParagraphProperties();
        if (rightAlign) pPr.AppendChild(new Justification { Val = JustificationValues.Right });
        else if (center) pPr.AppendChild(new Justification { Val = JustificationValues.Center });
        else pPr.AppendChild(new Justification { Val = JustificationValues.Left });

        if (wrap)
            pPr.AppendChild(new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto });

        var runProps = new RunProperties(
            new FontSize { Val = fontSizeHalfPoints.ToString(CultureInfo.InvariantCulture) },
            new FontSizeComplexScript { Val = fontSizeHalfPoints.ToString(CultureInfo.InvariantCulture) });
        if (header || bold) runProps.AppendChild(new Bold());
        if (italic) runProps.AppendChild(new Italic());

        var tcPr = new TableCellProperties();
        if (colSpan > 1)
            tcPr.AppendChild(new GridSpan { Val = colSpan });
        tcPr.AppendChild(new TableCellVerticalAlignment
        {
            Val = center ? TableVerticalAlignmentValues.Center : TableVerticalAlignmentValues.Top,
        });
        if (header)
            tcPr.AppendChild(new Shading { Val = ShadingPatternValues.Clear, Fill = HeaderFill });
        else if (!string.IsNullOrEmpty(fillHex))
            tcPr.AppendChild(new Shading { Val = ShadingPatternValues.Clear, Fill = fillHex });

        return new TableCell(
            tcPr,
            new Paragraph(
                pPr,
                new Run(runProps, new Text(text) { Space = SpaceProcessingModeValues.Preserve })));
    }

    static Paragraph ParagraphBlock(
        string text,
        bool bold = false,
        bool italic = false,
        bool center = false,
        bool rightAlign = false,
        int fontSizeHalfPoints = 22,
        string? colorHex = null,
        int spacingBeforeTwips = 0,
        int spacingAfterTwips = 200)
    {
        var pPr = new ParagraphProperties();
        if (rightAlign) pPr.AppendChild(new Justification { Val = JustificationValues.Right });
        else if (center) pPr.AppendChild(new Justification { Val = JustificationValues.Center });
        pPr.AppendChild(new SpacingBetweenLines
        {
            Before = spacingBeforeTwips.ToString(CultureInfo.InvariantCulture),
            After = spacingAfterTwips.ToString(CultureInfo.InvariantCulture),
        });

        var rPr = new RunProperties(
            new FontSize { Val = fontSizeHalfPoints.ToString(CultureInfo.InvariantCulture) },
            new FontSizeComplexScript { Val = fontSizeHalfPoints.ToString(CultureInfo.InvariantCulture) });
        if (bold) rPr.AppendChild(new Bold());
        if (italic) rPr.AppendChild(new Italic());
        if (!string.IsNullOrEmpty(colorHex))
            rPr.AppendChild(new Color { Val = colorHex });

        return new Paragraph(
            pPr,
            new Run(rPr, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }
}
