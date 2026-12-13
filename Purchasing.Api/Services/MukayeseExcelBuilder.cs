using System;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

public static class MukayeseExcelBuilder
{
    static void WriteDocumentMetaRow(
        IXLWorksheet ws,
        int row,
        int mergeThroughCol,
        ExportRequest request,
        XLColor borderGray)
    {
        ws.Range(row, 1, row, mergeThroughCol).Merge();
        var cell = ws.Cell(row, 1);
        cell.Value = MukayeseExportCommon.FormatDocumentMetaLine(request);
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.WrapText = true;
        cell.Style.Font.FontSize = 10;
        cell.Style.Font.Italic = true;
        cell.Style.Font.FontColor = XLColor.FromArgb(71, 85, 105);
        cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        cell.Style.Fill.BackgroundColor = XLColor.FromArgb(248, 250, 252);
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = borderGray;
        ws.Row(row).Height = 28;
    }

    /// <summary>TRY dışı seçimde kur + tarih — birleştirilmiş satır; yoksa <paramref name="row"/> aynı kalır.</summary>
    static int AppendCurrencyExchangeRateRowIfAny(
        IXLWorksheet ws,
        int row,
        int mergeThroughCol,
        ExportRequest request,
        XLColor borderGray)
    {
        var note = (request.CurrencyExchangeRateNote ?? "").Trim();
        if (string.IsNullOrEmpty(note)) return row;

        ws.Range(row, 1, row, mergeThroughCol).Merge();
        var cell = ws.Cell(row, 1);
        cell.Value = note;
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.WrapText = true;
        cell.Style.Font.FontSize = 9;
        cell.Style.Font.Italic = true;
        cell.Style.Font.FontColor = XLColor.FromArgb(71, 85, 105);
        cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        cell.Style.Fill.BackgroundColor = XLColor.FromArgb(248, 250, 252);
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = borderGray;
        ws.Row(row).Height = Math.Min(52, Math.Max(22, 16 + note.Length / 85 * 13));
        return row + 1;
    }

    /// <summary>
    /// Miktar / alınacak / KDV için. TR Excel'de <c>0.##</c> gibi biçimlerde nokta binlik ayırıcı sayıldığı
    /// için değerler bozuk görünür; <c>General</c> hem sayı saklar hem yerel gösterimi doğru verir.
    /// </summary>
    static string ExcelFormatPlainNumber() => "General";

    /// <summary>İskonto yüzdesi: hücrede gerçek sayı (metin değil).</summary>
    static void SetExcelIskontoPercentCell(IXLCell cell, double? v)
    {
        if (v.HasValue)
        {
            cell.Value = v.Value;
            cell.Style.NumberFormat.Format = ExcelFormatPlainNumber();
        }
        else
        {
            cell.Clear(XLClearOptions.Contents);
        }
    }

    /// <summary>İhtiyaç / alınacak miktar: gerçek sayı + biçim.</summary>
    static void SetExcelQtyCell(IXLCell cell, double v)
    {
        cell.Value = v;
        cell.Style.NumberFormat.Format = ExcelFormatPlainNumber();
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    const int KararOzetMalzemeToplamTutariCol = 19;
    const int KararOzetColCount = 20;
    const int KararOzetToplamTutarCol = 18;
    const int KararOzetGerekceCol = 20;

    /// <summary>Kalem bazında birleşik kolonlar (çoklu firma satırında).</summary>
    static readonly int[] KararOzetItemMergedCols =
    {
        2, 3, 4, 5, 6, 7, 8, 9, 10, 11, KararOzetGerekceCol,
    };

    static void ApplyKararOzetItemStaticColumnsMerge(
        IXLWorksheet oz,
        int rowFirst,
        int rowLast,
        XLColor borderGray,
        XLColor? noSelectionFill)
    {
        if (rowLast <= rowFirst)
            return;

        foreach (var col in KararOzetItemMergedCols)
        {
            var rng = oz.Range(rowFirst, col, rowLast, col);
            rng.Merge();
            var cell = rng.FirstCell();
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.WrapText = true;
            if (col == 11)
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = borderGray;
            cell.Style.Font.FontSize = 9;
            if (noSelectionFill != null)
            {
                cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
                cell.Style.Fill.BackgroundColor = noSelectionFill;
            }
        }
    }

    static void StyleKararOzetDataRow(IXLWorksheet oz, int row, bool missing, XLColor borderGray, XLColor noSelectionRowBg)
    {
        for (int c = 1; c <= KararOzetColCount; c++)
        {
            oz.Cell(row, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            oz.Cell(row, c).Style.Border.OutsideBorderColor = borderGray;
            oz.Cell(row, c).Style.Font.FontSize = 9;
            oz.Cell(row, c).Style.Alignment.WrapText = true;
            if (missing)
            {
                oz.Cell(row, c).Style.Fill.PatternType = XLFillPatternValues.Solid;
                oz.Cell(row, c).Style.Fill.BackgroundColor = noSelectionRowBg;
            }
        }
    }

    static void WriteKararOzetItemStaticCells(IXLWorksheet oz, int row, ExportItem item)
    {
        oz.Cell(row, 2).Value = item.Material;
        oz.Cell(row, 3).Value = item.Code;
        oz.Cell(row, 4).Value = MukayeseExportCommon.DisplayMetaField(item.ItemType);
        oz.Cell(row, 5).Value = MukayeseExportCommon.DisplayMetaField(item.Brand);
        oz.Cell(row, 6).Value = MukayeseExportCommon.DisplayMetaField(item.Model);
        oz.Cell(row, 7).Value = MukayeseExportCommon.DisplayMetaField(item.MainGroup);
        oz.Cell(row, 8).Value = MukayeseExportCommon.DisplayMetaField(item.SubGroup);
        oz.Cell(row, 9).Value = MukayeseExportCommon.DisplayRequestNumbersExcel(item);
        oz.Cell(row, 10).Value = MukayeseExportCommon.FmtDateTime(item.RequestTerminDate);
        var kdvNum = MukayeseExportCommon.TryParseKdvPercent(item.VatRate);
        if (kdvNum.HasValue)
        {
            oz.Cell(row, 11).Value = kdvNum.Value;
            oz.Cell(row, 11).Style.NumberFormat.Format = ExcelFormatPlainNumber();
        }
        else
        {
            oz.Cell(row, 11).Value = "—";
        }

        oz.Cell(row, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        oz.Cell(row, 11).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        oz.Cell(row, KararOzetGerekceCol).Value = MukayeseExportCommon.DisplayJustificationExcel(item);
    }

    /// <summary>Karar Özeti: malzeme bazında seçilen satır tutarları toplamı (PDF/Word ile aynı), malzeme satır yüksekliği kadar birleştirilmiş hücre.</summary>
    static void ApplyKararOzetMalzemeToplamTutariMergedCell(
        IXLWorksheet oz,
        int rowFirst,
        int rowLast,
        bool missing,
        double? malzemeToplamTutari,
        XLColor borderGray,
        XLColor? noSelectionFill)
    {
        var rng = oz.Range(rowFirst, KararOzetMalzemeToplamTutariCol, rowLast, KararOzetMalzemeToplamTutariCol);
        rng.Merge();
        var cell = rng.FirstCell();
        if (missing)
        {
            cell.Value = "—";
            if (noSelectionFill != null)
            {
                cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
                cell.Style.Fill.BackgroundColor = noSelectionFill;
            }
        }
        else if (malzemeToplamTutari.HasValue)
        {
            cell.Value = malzemeToplamTutari.Value;
            cell.Style.NumberFormat.Format = "#,##0.00";
        }

        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = borderGray;
        cell.Style.Font.FontSize = 9;
    }

    static void StyleFirmaOzetSupplierRow(IXLWorksheet oz, int row, XLColor borderGray)
    {
        for (int c = 1; c <= 5; c++)
        {
            oz.Cell(row, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            oz.Cell(row, c).Style.Border.OutsideBorderColor = borderGray;
            oz.Cell(row, c).Style.Font.FontSize = 9;
            oz.Cell(row, c).Style.Alignment.WrapText = true;
        }
    }

    static void MergeFirmaOzetSupplierIdentityColumns(
        IXLWorksheet oz,
        int rowFirst,
        int rowLast,
        XLColor borderGray)
    {
        if (rowLast <= rowFirst)
            return;

        foreach (var col in new[] { 1, 2, 3 })
        {
            var rng = oz.Range(rowFirst, col, rowLast, col);
            rng.Merge();
            var cell = rng.FirstCell();
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.WrapText = true;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = borderGray;
            if (col is 1 or 3)
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
    }

    /// <summary>Firma özet alt tablosu: aynı cariden alınan her malzeme ayrı satır.</summary>
    static void AppendFirmaOzetSupplierBlock(
        IXLWorksheet oz,
        ref int r,
        int firmaSira,
        IReadOnlyList<(ExportItem Item, ExportQuote Quote)> entries,
        XLColor borderGray)
    {
        if (entries.Count == 0)
            return;

        var q0 = entries[0].Quote;
        var firmCell = MukayeseExportCommon.FormatCariAdiKodu(q0);
        var teklifNo = MukayeseExportCommon.DisplayTeklifTalepNo(q0);
        var blockStart = r;

        for (var i = 0; i < entries.Count; i++)
        {
            var (item, quote) = entries[i];

            if (i == 0)
            {
                oz.Cell(r, 1).Value = firmaSira;
                oz.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                oz.Cell(r, 2).Value = firmCell;
                oz.Cell(r, 3).Value = teklifNo;
                oz.Cell(r, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            oz.Cell(r, 4).Value = MukayeseExportCommon.FirmaOzetMalzemeSatir(item, quote);
            oz.Cell(r, 4).Style.Alignment.WrapText = true;
            oz.Cell(r, 5).Value = MukayeseExportCommon.SelectedAmount(quote);
            oz.Cell(r, 5).Style.NumberFormat.Format = "#,##0.00";
            oz.Cell(r, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            StyleFirmaOzetSupplierRow(oz, r, borderGray);
            oz.Row(r).AdjustToContents();
            if (oz.Row(r).Height < 28)
                oz.Row(r).Height = 28;

            r++;
        }

        MergeFirmaOzetSupplierIdentityColumns(oz, blockStart, r - 1, borderGray);
    }

    public static void Write(Stream stream, ExportRequest request)
    {
        using var wb = new XLWorkbook();
        WriteMainSheet(wb, request);
        WriteOzetSheet(wb, request);
        wb.SaveAs(stream);
    }

    static void WriteMainSheet(IXLWorkbook wb, ExportRequest request)
    {
        var borderGray = XLColor.FromArgb(180, 180, 180);
        var headerBg = XLColor.FromArgb(237, 237, 237);
        var altRowBg = XLColor.FromArgb(245, 245, 245);
        var noSelectionRowBg = XLColor.FromArgb(255, 235, 238);

        void StyleHeaderBlock(IXLRange cell)
        {
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
            cell.Style.Fill.BackgroundColor = headerBg;
            cell.Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 10;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = borderGray;
        }

        void StyleSubHeaderCell(IXLCell cell, bool leftAlign)
        {
            cell.Style.Alignment.Horizontal = leftAlign
                ? XLAlignmentHorizontalValues.Left
                : XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
            cell.Style.Fill.BackgroundColor = headerBg;
            cell.Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 9;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = borderGray;
        }

        var refQuotes = request.Items[0].Quotes.OrderBy(q => q.SupplierId).ToList();
        int nSup = refQuotes.Count;
        if (nSup < 1)
            throw new InvalidOperationException("İlk kalemin teklif listesi boş olamaz.");

        const int leftCols = 5;
        const int colsPerSupplier = 7;

        string SupplierTitle(int i) => i < refQuotes.Count && !string.IsNullOrWhiteSpace(refQuotes[i].SupplierName)
            ? refQuotes[i].SupplierName
            : $"Firma {i + 1}";

        var ws = wb.Worksheets.Add("Teklif Mukayese");
        int totalCols = leftCols + nSup * colsPerSupplier;
        int row = 1;
        WriteDocumentMetaRow(ws, row, totalCols, request, borderGray);
        row++;
        row = AppendCurrencyExchangeRateRowIfAny(ws, row, totalCols, request, borderGray);

        int tableHeaderFirstRow = row;

        ws.Range(row, 1, row + 1, 1).Merge();
        ws.Cell(row, 1).Value = "#";
        StyleHeaderBlock(ws.Range(row, 1, row + 1, 1));
        ws.Range(row, 2, row, 5).Merge();
        ws.Cell(row, 2).Value = "Malzeme detayı";
        StyleHeaderBlock(ws.Range(row, 2, row, 5));

        for (int s = 0; s < nSup; s++)
        {
            int c0 = leftCols + 1 + s * colsPerSupplier;
            ws.Range(row, c0, row, c0 + colsPerSupplier - 1).Merge();
            ws.Cell(row, c0).Value = SupplierTitle(s);
            StyleHeaderBlock(ws.Range(row, c0, row, c0 + colsPerSupplier - 1));
        }

        /* Firma blokları arası dikey çizgi: alt satırlarla aynı — birleştirilmiş firma adı satırında da uçtan uca */
        for (int s = 0; s < nSup; s++)
        {
            int endCol = leftCols + (s + 1) * colsPerSupplier;
            var h = ws.Cell(tableHeaderFirstRow, endCol);
            h.Style.Border.RightBorder = XLBorderStyleValues.Medium;
            h.Style.Border.RightBorderColor = borderGray;
        }

        row++;

        string[] leftHeaders = { "Malzeme Adı", "Kodu", "Miktar", "Birim" };
        for (int c = 0; c < 4; c++)
        {
            ws.Cell(row, c + 2).Value = leftHeaders[c];
            StyleSubHeaderCell(ws.Cell(row, c + 2), c == 0);
        }

        string[] supHdr =
        {
            "Teklif Miktarı", "Alınacak", "Birim Fiyat", "İskonto (%)", "Toplam Tutar", "Teslim", "Seçim",
        };
        for (int s = 0; s < nSup; s++)
        {
            int c0 = leftCols + 1 + s * colsPerSupplier;
            for (int h = 0; h < colsPerSupplier; h++)
            {
                ws.Cell(row, c0 + h).Value = supHdr[h];
                StyleSubHeaderCell(ws.Cell(row, c0 + h), false);
            }
        }

        for (int s = 0; s < nSup; s++)
        {
            int endCol = leftCols + (s + 1) * colsPerSupplier;
            ws.Cell(row, endCol).Style.Border.RightBorder = XLBorderStyleValues.Medium;
            ws.Cell(row, endCol).Style.Border.RightBorderColor = borderGray;
        }

        row++;

        var sıraNo = 0;
        foreach (var item in request.Items)
        {
            sıraNo++;
            bool zebra = row % 2 == 0;
            var quoteBySid = item.Quotes.ToDictionary(q => q.SupplierId);

            ws.Cell(row, 1).Value = sıraNo;
            ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Cell(row, 1).Style.Font.FontSize = 10;
            ws.Cell(row, 1).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Cell(row, 1).Style.Border.OutsideBorderColor = borderGray;

            ws.Cell(row, 2).Value = item.Material;
            ws.Cell(row, 2).Style.Alignment.WrapText = true;
            ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            ws.Cell(row, 2).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            ws.Cell(row, 2).Style.Font.FontSize = 10;
            ws.Cell(row, 2).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Cell(row, 2).Style.Border.OutsideBorderColor = borderGray;

            ws.Cell(row, 3).Value = item.Code;
            ws.Cell(row, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            ws.Cell(row, 3).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Cell(row, 3).Style.Font.FontSize = 10;
            ws.Cell(row, 3).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Cell(row, 3).Style.Border.OutsideBorderColor = borderGray;

            ws.Cell(row, 4).Value = item.Quantity;
            ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, 4).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Cell(row, 4).Style.Font.FontSize = 10;
            ws.Cell(row, 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Cell(row, 4).Style.Border.OutsideBorderColor = borderGray;

            ws.Cell(row, 5).Value = item.Unit;
            ws.Cell(row, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, 5).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Cell(row, 5).Style.Font.FontSize = 10;
            ws.Cell(row, 5).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Cell(row, 5).Style.Border.OutsideBorderColor = borderGray;

            for (int si = 0; si < nSup; si++)
            {
                var rq = refQuotes[si];
                int c0 = leftCols + 1 + si * colsPerSupplier;
                if (!quoteBySid.TryGetValue(rq.SupplierId, out var quote))
                {
                    for (int z = 0; z < colsPerSupplier; z++)
                    {
                        ws.Cell(row, c0 + z).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                        ws.Cell(row, c0 + z).Style.Border.OutsideBorderColor = borderGray;
                    }

                    continue;
                }

                bool isSel = MukayeseExportCommon.IsQuoteSelected(item, quote.SupplierId);
                int col = c0;

                ws.Cell(row, col).Value = quote.TeklifMiktari;
                ws.Cell(row, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, col).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                ws.Cell(row, col).Style.Font.FontSize = 10;
                ws.Cell(row, col).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                ws.Cell(row, col).Style.Border.OutsideBorderColor = borderGray;
                col++;

                var alCell = ws.Cell(row, col);
                if (isSel)
                {
                    var alVal = MukayeseExportCommon.EffectiveAlinacak(quote);
                    alCell.Value = alVal;
                    alCell.Style.NumberFormat.Format = ExcelFormatPlainNumber();
                }
                else
                {
                    alCell.Value = "—";
                }

                alCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                alCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                alCell.Style.Font.FontSize = 10;
                alCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                alCell.Style.Border.OutsideBorderColor = borderGray;
                col++;

                var unitPriceCell = ws.Cell(row, col);
                unitPriceCell.Value = quote.UnitPrice;
                unitPriceCell.Style.NumberFormat.Format = "#,##0.00";
                unitPriceCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                unitPriceCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                unitPriceCell.Style.Font.FontSize = 9;
                unitPriceCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                unitPriceCell.Style.Border.OutsideBorderColor = borderGray;
                if (quote.IsMin) unitPriceCell.Style.Font.Bold = true;
                if (quote.IsMax) unitPriceCell.Style.Font.Italic = true;
                col++;

                var iskCell = ws.Cell(row, col);
                SetExcelIskontoPercentCell(iskCell, quote.IskontoOrani);
                iskCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                iskCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                iskCell.Style.Font.FontSize = 9;
                iskCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                iskCell.Style.Border.OutsideBorderColor = borderGray;
                col++;

                var totalCell = ws.Cell(row, col);
                if (isSel)
                {
                    totalCell.Value = MukayeseExportCommon.SelectedAmount(quote);
                    totalCell.Style.NumberFormat.Format = "#,##0.00";
                    totalCell.Style.Font.Bold = true;
                }
                else
                {
                    var displayTotal = quote.Total > 0 ? quote.Total : quote.LineTotalAdjusted;
                    totalCell.Value = displayTotal;
                    totalCell.Style.NumberFormat.Format = "#,##0.00";
                    totalCell.Style.Font.Bold = false;
                }

                totalCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                totalCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                totalCell.Style.Font.FontSize = 9;
                totalCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                totalCell.Style.Border.OutsideBorderColor = borderGray;
                col++;

                var terminCell = ws.Cell(row, col);
                terminCell.Value = MukayeseExportCommon.FmtDateTime(quote.QuoteTerminDate);
                terminCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                terminCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                terminCell.Style.Alignment.WrapText = true;
                terminCell.Style.Font.FontSize = 9;
                terminCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                terminCell.Style.Border.OutsideBorderColor = borderGray;
                col++;

                var selectCell = ws.Cell(row, col);
                selectCell.Value = isSel ? "✓" : "";
                selectCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                selectCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                selectCell.Style.Font.FontSize = 11;
                selectCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                selectCell.Style.Border.OutsideBorderColor = borderGray;
                if (isSel) selectCell.Style.Font.Bold = true;
            }

            for (int s = 0; s < nSup; s++)
            {
                int endCol = leftCols + (s + 1) * colsPerSupplier;
                ws.Cell(row, endCol).Style.Border.RightBorder = XLBorderStyleValues.Medium;
                ws.Cell(row, endCol).Style.Border.RightBorderColor = borderGray;
            }

            if (zebra)
            {
                for (int c = 1; c <= totalCols; c++)
                {
                    ws.Cell(row, c).Style.Fill.PatternType = XLFillPatternValues.Solid;
                    ws.Cell(row, c).Style.Fill.BackgroundColor = altRowBg;
                }
            }

            if (MukayeseExportCommon.ItemSelectionMissing(item))
            {
                for (int c = 1; c <= totalCols; c++)
                {
                    ws.Cell(row, c).Style.Fill.PatternType = XLFillPatternValues.Solid;
                    ws.Cell(row, c).Style.Fill.BackgroundColor = noSelectionRowBg;
                }
            }

            row++;
        }

        ws.Cell(row, 1).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Cell(row, 1).Style.Border.OutsideBorderColor = borderGray;
        ws.Cell(row, 1).Style.Fill.PatternType = XLFillPatternValues.Solid;
        ws.Cell(row, 1).Style.Fill.BackgroundColor = headerBg;
        ws.Range(row, 2, row, leftCols).Merge();
        ws.Cell(row, 2).Value = "Genel toplam";
        var totalHeaderCell = ws.Cell(row, 2);
        totalHeaderCell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        totalHeaderCell.Style.Fill.BackgroundColor = headerBg;
        totalHeaderCell.Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);
        totalHeaderCell.Style.Font.Bold = true;
        totalHeaderCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        totalHeaderCell.Style.Border.OutsideBorderColor = borderGray;
        totalHeaderCell.Style.Font.FontSize = 11;
        totalHeaderCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        totalHeaderCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        for (int s = 0; s < nSup; s++)
        {
            int sid = refQuotes[s].SupplierId;
            int c0 = leftCols + 1 + s * colsPerSupplier;
            for (int i = 0; i < colsPerSupplier; i++)
            {
                ws.Cell(row, c0 + i).Style.Fill.PatternType = XLFillPatternValues.Solid;
                ws.Cell(row, c0 + i).Style.Fill.BackgroundColor = headerBg;
                ws.Cell(row, c0 + i).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                ws.Cell(row, c0 + i).Style.Border.OutsideBorderColor = borderGray;
            }

            ws.Cell(row, c0 + 0).Value = string.Empty;
            ws.Cell(row, c0 + 1).Value = string.Empty;

            var unitAggCell = ws.Cell(row, c0 + 2);
            unitAggCell.Value = MukayeseExportCommon.UnitPriceSumForSupplier(request, sid);
            unitAggCell.Style.NumberFormat.Format = "#,##0.00";
            unitAggCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            unitAggCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            unitAggCell.Style.Font.FontSize = 11;
            unitAggCell.Style.Font.Bold = true;
            unitAggCell.Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);

            ws.Cell(row, c0 + 3).Value = string.Empty;
            ws.Cell(row, c0 + 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, c0 + 3).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Cell(row, c0 + 3).Style.Font.FontSize = 11;
            ws.Cell(row, c0 + 3).Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);

            var totalValueCell = ws.Cell(row, c0 + 4);
            totalValueCell.Value = request.Totals != null && s < request.Totals.Count ? request.Totals[s] : 0;
            totalValueCell.Style.NumberFormat.Format = "#,##0.00";
            totalValueCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            totalValueCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            totalValueCell.Style.Font.FontSize = 11;
            totalValueCell.Style.Font.Bold = true;
            totalValueCell.Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);

            ws.Cell(row, c0 + 5).Value = string.Empty;

            var selSum = MukayeseExportCommon.SelectedTotalForSupplier(request, sid);
            var selCell = ws.Cell(row, c0 + 6);
            if (selSum > 0)
            {
                selCell.Value = selSum;
                selCell.Style.NumberFormat.Format = "#,##0.00";
            }
            else
            {
                selCell.Value = "—";
            }

            selCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            selCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            selCell.Style.Font.FontSize = 11;
            selCell.Style.Font.Bold = true;
            selCell.Style.Font.FontColor = XLColor.FromArgb(26, 26, 26);

            ws.Cell(row, c0 + colsPerSupplier - 1).Style.Border.RightBorder = XLBorderStyleValues.Medium;
            ws.Cell(row, c0 + colsPerSupplier - 1).Style.Border.RightBorderColor = borderGray;
        }

        var outerBorderColor = XLColor.FromArgb(90, 90, 90);
        var outer = ws.Range(tableHeaderFirstRow, 1, row, totalCols);
        outer.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        outer.Style.Border.OutsideBorderColor = outerBorderColor;

        // Malzeme blokunun son sütunu (Birim, col 5) ile ilk firma sütunu (Teklif Miktarı, col 6) arası — tek dikey kalın çizgi.
        // Range(1..5).RightBorder tüm malzeme hücrelerinin sağına kalın çizgi çizebilir; yalnızca col 5 sağ kenarı.
        var materialTeklifAyiracRengi = XLColor.FromArgb(100, 100, 100);
        for (int sepRow = tableHeaderFirstRow; sepRow <= row; sepRow++)
        {
            var ayirac = ws.Cell(sepRow, leftCols);
            ayirac.Style.Border.RightBorder = XLBorderStyleValues.Thick;
            ayirac.Style.Border.RightBorderColor = materialTeklifAyiracRengi;
        }

        ws.Column(1).Width = 6;
        ws.Column(2).Width = 38;
        ws.Column(3).Width = 16;
        ws.Column(4).Width = 11;
        ws.Column(5).Width = 9;
        for (int s = 0; s < nSup; s++)
        {
            int c0 = leftCols + 1 + s * colsPerSupplier;
            ws.Column(c0).Width = 12;
            ws.Column(c0 + 1).Width = 11;
            ws.Column(c0 + 2).Width = 13;
            ws.Column(c0 + 3).Width = 10;
            ws.Column(c0 + 4).Width = 14;
            ws.Column(c0 + 5).Width = 18;
        }

        ws.Row(1).Height = 22;
        var rateNote = (request.CurrencyExchangeRateNote ?? "").Trim();
        if (rateNote.Length > 0)
            ws.Row(2).Height = Math.Min(52, Math.Max(22, 16 + rateNote.Length / 85 * 13));
        else
            ws.Row(2).Height = 25;
        ws.Row(3).Height = 22;
        for (int rr = 4; rr <= row; rr++)
            ws.Row(rr).Height = 28;

    }

    static void WriteOzetSheet(IXLWorkbook wb, ExportRequest request)
    {
        var borderGray = XLColor.FromArgb(180, 180, 180);
        var headerBg = XLColor.FromArgb(237, 237, 237);
        var noSelectionRowBg = XLColor.FromArgb(255, 235, 238);

        var oz = wb.Worksheets.Add("Karar Özeti");
        int r = 1;
        oz.Cell(r, 1).Value = "Karar Özeti";
        oz.Cell(r, 1).Style.Font.FontSize = 14;
        oz.Cell(r, 1).Style.Font.Bold = true;
        r++;
        oz.Range(r, 1, r, KararOzetColCount).Merge();
        oz.Cell(r, 1).Value =
            $"Toplam teklif sayısı: {MukayeseExportCommon.CountDistinctSuppliersWithQuotes(request)}     ·     Geçerli teklif sayısı: {MukayeseExportCommon.CountDistinctSelectedSuppliers(request)}";
        oz.Cell(r, 1).Style.Font.FontSize = 9;
        oz.Cell(r, 1).Style.Font.FontColor = XLColor.FromArgb(97, 97, 97);
        oz.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        oz.Row(r).Height = 18;
        r++;
        WriteDocumentMetaRow(oz, r, KararOzetColCount, request, borderGray);
        r++;
        r = AppendCurrencyExchangeRateRowIfAny(oz, r, KararOzetColCount, request, borderGray);

        string[] h1 =
        {
            "#", "Malzeme", "Kod", "Tipi", "Marka", "Model", "Ana Grup", "Alt Grup", "Talep No(lar)",
            "İstenen Teslim", "KDV (%)", "Anlaşılan Cari", "Teslim", "İhtiyaç", "Alınacak", "Birim",
            "İskonto (%)", "Toplam Tutar", "Malzeme Toplamı", "Gerekçe",
        };
        for (int c = 0; c < h1.Length; c++)
        {
            var cell = oz.Cell(r, c + 1);
            cell.Value = h1[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
            cell.Style.Fill.BackgroundColor = headerBg;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = borderGray;
            cell.Style.Font.FontSize = 9;
        }

        r++;

        var ozetSıra = 0;
        foreach (var item in request.Items)
        {
            void WriteOzetRow(ExportQuote? sel, bool missing)
            {
                ozetSıra++;
                oz.Cell(r, 1).Value = ozetSıra;
                oz.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                oz.Cell(r, 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                WriteKararOzetItemStaticCells(oz, r, item);

                if (sel == null)
                {
                    oz.Cell(r, 12).Value = "—";
                    oz.Cell(r, 13).Value = "—";
                    SetExcelQtyCell(oz.Cell(r, 14), item.Quantity);
                    oz.Cell(r, 15).Clear(XLClearOptions.Contents);
                    oz.Cell(r, 16).Value = item.Unit;
                    oz.Cell(r, 17).Clear(XLClearOptions.Contents);
                    oz.Cell(r, KararOzetToplamTutarCol).Value = "—";
                }
                else
                {
                    oz.Cell(r, 12).Value = MukayeseExportCommon.FormatCariAdiKodu(sel);
                    oz.Cell(r, 13).Value = MukayeseExportCommon.FmtDateTime(sel.QuoteTerminDate);
                    SetExcelQtyCell(oz.Cell(r, 14), item.Quantity);
                    SetExcelQtyCell(oz.Cell(r, 15), MukayeseExportCommon.EffectiveAlinacak(sel));
                    oz.Cell(r, 16).Value = item.Unit;
                    SetExcelIskontoPercentCell(oz.Cell(r, 17), sel.IskontoOrani);
                    oz.Cell(r, 17).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    oz.Cell(r, 17).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    oz.Cell(r, KararOzetToplamTutarCol).Value = sel.LineTotalAdjusted;
                    oz.Cell(r, KararOzetToplamTutarCol).Style.NumberFormat.Format = "#,##0.00";
                }

                StyleKararOzetDataRow(oz, r, missing, borderGray, noSelectionRowBg);
                r++;
            }

            if (MukayeseExportCommon.ItemSelectionMissing(item))
            {
                var blockStart = r;
                WriteOzetRow(null, true);
                ApplyKararOzetItemStaticColumnsMerge(oz, blockStart, r - 1, borderGray, noSelectionRowBg);
                ApplyKararOzetMalzemeToplamTutariMergedCell(oz, blockStart, r - 1, true, null, borderGray, noSelectionRowBg);
                continue;
            }

            if (item.SupplierAllocations is { Count: > 0 } alloc)
            {
                var blockStart = r;
                foreach (var a in alloc)
                {
                    var sel = item.Quotes.FirstOrDefault(x => x.SupplierId == a.SupplierId);
                    if (sel != null) WriteOzetRow(sel, false);
                }

                if (r > blockStart)
                {
                    var malzemeToplamTutari = MukayeseExportCommon.SelectedLineTotalForItem(item);
                    ApplyKararOzetItemStaticColumnsMerge(oz, blockStart, r - 1, borderGray, null);
                    ApplyKararOzetMalzemeToplamTutariMergedCell(oz, blockStart, r - 1, false, malzemeToplamTutari, borderGray, null);
                }

                continue;
            }

            {
                var blockStart = r;
                WriteOzetRow(MukayeseExportCommon.SelectedQuote(item), false);
                var malzemeToplamTutari = MukayeseExportCommon.SelectedLineTotalForItem(item);
                ApplyKararOzetItemStaticColumnsMerge(oz, blockStart, r - 1, borderGray, null);
                ApplyKararOzetMalzemeToplamTutariMergedCell(oz, blockStart, r - 1, false, malzemeToplamTutari, borderGray, null);
            }
        }

        var grand = request.SelectedTotal ?? MukayeseExportCommon.SumSelected(request);
        oz.Cell(r, 1).Value = "";
        oz.Cell(r, 1).Style.Fill.PatternType = XLFillPatternValues.Solid;
        oz.Cell(r, 1).Style.Fill.BackgroundColor = headerBg;
        oz.Range(r, 2, r, KararOzetToplamTutarCol - 1).Merge();
        oz.Cell(r, 2).Value = "GENEL TOPLAM (seçilen teklifler)";
        oz.Cell(r, 2).Style.Font.Bold = true;
        oz.Cell(r, 2).Style.Fill.PatternType = XLFillPatternValues.Solid;
        oz.Cell(r, 2).Style.Fill.BackgroundColor = headerBg;
        oz.Cell(r, KararOzetToplamTutarCol).Value = grand;
        oz.Cell(r, KararOzetToplamTutarCol).Style.NumberFormat.Format = "#,##0.00";
        oz.Cell(r, KararOzetToplamTutarCol).Style.Font.Bold = true;
        oz.Cell(r, KararOzetToplamTutarCol).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        oz.Cell(r, KararOzetMalzemeToplamTutariCol).Clear(XLClearOptions.Contents);
        oz.Cell(r, KararOzetMalzemeToplamTutariCol).Style.Fill.PatternType = XLFillPatternValues.Solid;
        oz.Cell(r, KararOzetMalzemeToplamTutariCol).Style.Fill.BackgroundColor = headerBg;
        oz.Cell(r, KararOzetGerekceCol).Clear(XLClearOptions.Contents);
        oz.Cell(r, KararOzetGerekceCol).Style.Fill.PatternType = XLFillPatternValues.Solid;
        oz.Cell(r, KararOzetGerekceCol).Style.Fill.BackgroundColor = headerBg;
        for (int c = 1; c <= KararOzetColCount; c++)
        {
            oz.Cell(r, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            oz.Cell(r, c).Style.Border.OutsideBorderColor = borderGray;
        }

        r += 2;

        oz.Cell(r, 1).Value = "#";
        oz.Cell(r, 2).Value = "Cari Adı - Kodu";
        oz.Cell(r, 3).Value = "Teklif No";
        oz.Cell(r, 4).Value = "Malzeme (Kod), Alınacak Birim, Teslim";
        oz.Cell(r, 5).Value = $"Tutar ({request.CurrencySymbol})";
        for (int c = 1; c <= 5; c++)
        {
            oz.Cell(r, c).Style.Font.Bold = true;
            oz.Cell(r, c).Style.Fill.PatternType = XLFillPatternValues.Solid;
            oz.Cell(r, c).Style.Fill.BackgroundColor = headerBg;
            oz.Cell(r, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            oz.Cell(r, c).Style.Border.OutsideBorderColor = borderGray;
        }

        r++;

        var supplierGroups = MukayeseExportCommon.EnumerateSelectedItemQuotes(request)
            .GroupBy(x => x.Quote.SupplierId)
            .OrderBy(g => g.First().Quote.SupplierName)
            .ToList();

        if (supplierGroups.Count == 0)
        {
            oz.Range(r, 1, r, 5).Merge();
            oz.Cell(r, 1).Value = "Bu dokümanda firmadan seçilmiş kalem yok.";
            oz.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            r++;
        }
        else
        {
                var firmaSıra = 0;
                foreach (var g in supplierGroups)
                {
                    firmaSıra++;
                    AppendFirmaOzetSupplierBlock(oz, ref r, firmaSıra, g.ToList(), borderGray);
                }

            var sumByFirm = supplierGroups.Sum(g => g.Sum(x => MukayeseExportCommon.SelectedAmount(x.Quote)));
            oz.Cell(r, 1).Value = "";
            oz.Cell(r, 1).Style.Fill.PatternType = XLFillPatternValues.Solid;
            oz.Cell(r, 1).Style.Fill.BackgroundColor = headerBg;
            oz.Range(r, 2, r, 4).Merge();
            oz.Cell(r, 2).Value = "TOPLAM";
            oz.Cell(r, 2).Style.Font.Bold = true;
            oz.Cell(r, 2).Style.Fill.PatternType = XLFillPatternValues.Solid;
            oz.Cell(r, 2).Style.Fill.BackgroundColor = headerBg;
            oz.Cell(r, 5).Value = sumByFirm;
            oz.Cell(r, 5).Style.NumberFormat.Format = "#,##0.00";
            oz.Cell(r, 5).Style.Font.Bold = true;
            oz.Cell(r, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            for (int c = 1; c <= 5; c++)
            {
                oz.Cell(r, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                oz.Cell(r, c).Style.Border.OutsideBorderColor = borderGray;
            }
        }

        r += 2;

        oz.Range(r, 1, r, KararOzetColCount).Merge();
        oz.Cell(r, 1).Value = "Karar Sonucu";
        oz.Cell(r, 1).Style.Font.Bold = true;
        oz.Cell(r, 1).Style.Font.FontSize = 10;
        r++;
        oz.Range(r, 1, r, KararOzetColCount).Merge();
        oz.Cell(r, 1).Value = MukayeseExportCommon.DisplayKararSonucu(request);
        oz.Cell(r, 1).Style.Alignment.WrapText = true;
        oz.Cell(r, 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        oz.Row(r).Height = 72;

        oz.Column(1).Width = 6;
        oz.Column(2).Width = 28;
        oz.Column(3).Width = 26;
        oz.Column(4).Width = 12;
        oz.Column(5).Width = 12;
        oz.Column(6).Width = 12;
        oz.Column(7).Width = 12;
        oz.Column(8).Width = 12;
        oz.Column(9).Width = 18;
        oz.Column(10).Width = 14;
        oz.Column(11).Width = 10;
        oz.Column(12).Width = 42;
        oz.Column(13).Width = 14;
        oz.Column(14).Width = 11;
        oz.Column(15).Width = 12;
        oz.Column(16).Width = 8;
        oz.Column(17).Width = 10;
        oz.Column(18).Width = 16;
        oz.Column(19).Width = 14;
        oz.Column(20).Width = 36;
        oz.Column(4).Width = Math.Max(oz.Column(4).Width, 48);

    }
}
