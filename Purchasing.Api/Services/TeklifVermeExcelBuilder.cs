using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

public static class TeklifVermeExcelBuilder
{
    public static byte[] ToByteArray(TeklifVermeExportRequest request)
    {
        using var ms = new MemoryStream();
        Write(ms, request);
        return ms.ToArray();
    }

    public static TeklifVermeExportMetadata Write(Stream stream, TeklifVermeExportRequest request)
    {
        var metadata = TeklifVermeExportCommon.CreateMetadata(request);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(TeklifVermeExportCommon.SheetName);

        int row = 1;
        WriteTitle(ws, ref row);
        int headerFirstRow = row;
        var teklifiSunanRange = WriteHeaderBlock(ws, ref row, request);
        var genelAciklamaRange = WriteGenelAciklamaBlock(ws, ref row, request.GenelAciklama);
        row++;
        WriteTableHeader(ws, ref row);

        int firstDataRow = row;
        foreach (var line in request.Lines)
            WriteTableRow(ws, ref row, line, request.AllowEditOfferedQty);
        int lastDataRow = Math.Max(firstDataRow, row - 1);

        int footerFirstRow = row;
        WriteFooter(ws, ref row, firstDataRow, lastDataRow, request);
        int footerLastRow = row - 1;
        int lastContentRow = footerLastRow;

        TeklifVermeExportCommon.ApplyEditableValidations(ws, firstDataRow, lastDataRow, request.AllowEditOfferedQty);
        TeklifVermeExportCommon.LockContentRange(ws, lastContentRow);
        TeklifVermeExportCommon.FinalizeEditableCells(
            ws, teklifiSunanRange, genelAciklamaRange, firstDataRow, lastDataRow, request.AllowEditOfferedQty);
        ApplyColumnWidths(ws);
        TeklifVermeExportCommon.HideInactiveColumns(ws);
        FinalizeHeaderLayout(ws, headerFirstRow, genelAciklamaRange.LastRow().RowNumber());
        TeklifVermeExportCommon.FinalizeFooterRowHeights(ws, footerFirstRow, footerLastRow);
        TeklifVermeExportCommon.ApplyStrictSheetProtection(ws, wb);
        metadata.FirstDataRow = firstDataRow;
        metadata.LastDataRow = lastDataRow;
        EmbedMetadata(wb, metadata);

        wb.SaveAs(stream);
        return metadata;
    }

    static void WriteTitle(IXLWorksheet ws, ref int row)
    {
        ws.Range(row, 1, row, TeklifVermeExportCommon.ColumnCount).Merge();
        var cell = ws.Cell(row, 1);
        cell.Value = "Teklif Formu";
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontSize = 14;
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(row).Height = 28;
        row++;
    }

    static IXLRange WriteHeaderBlock(IXLWorksheet ws, ref int row, TeklifVermeExportRequest req)
    {
        WriteHeaderPair(ws, ref row, "Teklif No", req.TeklifNo,
            "Oluşturma Tarihi", TeklifVermeExportCommon.FormatOlusturmaTarihi(req.BelgeTarihi));
        WriteHeaderPair(ws, ref row, "Teklif Geçerlilik Tarihi",
            TeklifVermeExportCommon.FormatTeklifGecerlilikTarihi(req.TeklifGecerlilikTarihi),
            "Satın Alma Yöntemi", req.SatinAlmaYontemi);
        WriteHeaderPair(ws, ref row, "Firma Kodu", req.FirmaKodu, "Firma Adı", req.FirmaAdi);
        WriteHeaderPair(ws, ref row, "Firma Yetkilisi", req.FirmaYetkilisi,
            "Yetkili E-posta", req.YetkiliEmail);
        return WriteHeaderRow(ws, ref row, "Teklifi Sunan Ad Soyad", req.TeklifiSunanAdSoyad);
    }

    static IXLRange WriteGenelAciklamaBlock(IXLWorksheet ws, ref int row, string? genelAciklama)
    {
        int startRow = row;
        int endRow = startRow + TeklifVermeExportCommon.GenelAciklamaRowCount - 1;

        var labelRange = ws.Range(startRow, 1, endRow, 1);
        labelRange.Merge();
        var labelCell = labelRange.FirstCell();
        labelCell.Value = "Genel Açıklama";
        labelCell.Style.Font.Bold = true;
        labelCell.Style.Font.FontSize = 9;
        labelCell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        labelCell.Style.Fill.BackgroundColor = TeklifVermeExportCommon.HeaderFill;
        labelCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        labelCell.Style.Border.OutsideBorderColor = TeklifVermeExportCommon.BorderGray;
        labelCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        labelCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        labelCell.Style.Alignment.WrapText = true;

        var valueRange = ws.Range(startRow, 2, endRow, TeklifVermeExportCommon.ColumnCount);
        valueRange.Merge();
        var valueCell = valueRange.FirstCell();
        valueCell.Value = TeklifVermeExportCommon.Display(genelAciklama);
        valueCell.Style.Font.FontSize = 9;
        valueCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        valueCell.Style.Border.OutsideBorderColor = TeklifVermeExportCommon.BorderGray;
        valueCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        valueCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        valueCell.Style.Alignment.WrapText = true;

        for (int r = startRow; r <= endRow; r++)
            ws.Row(r).Height = 20;

        row = endRow + 1;
        return valueRange;
    }

    static IXLCell WriteHeaderPair(IXLWorksheet ws, ref int row,
        string label1, string? value1, string label2, string? value2)
    {
        WriteHeaderLabel(ws, row, 1, label1);
        WriteHeaderValue(ws, row, 2, 5, value1);
        WriteHeaderLabel(ws, row, 6, label2);
        WriteHeaderValue(ws, row, 7, 10, value2);
        row++;
        return ws.Cell(row - 1, 2);
    }

    static IXLRange WriteHeaderRow(IXLWorksheet ws, ref int row, string label, string? value)
    {
        WriteHeaderLabel(ws, row, 1, label);
        var range = WriteHeaderValue(ws, row, 2, 10, value);
        row++;
        return range;
    }

    static void WriteHeaderLabel(IXLWorksheet ws, int row, int col, string text)
    {
        var cell = ws.Cell(row, col);
        cell.Value = text;
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontSize = 9;
        cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        cell.Style.Fill.BackgroundColor = TeklifVermeExportCommon.HeaderFill;
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = TeklifVermeExportCommon.BorderGray;
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.WrapText = true;
    }

    static void FinalizeHeaderLayout(IXLWorksheet ws, int firstRow, int lastRow)
    {
        for (int r = firstRow; r <= lastRow; r++)
        {
            ws.Row(r).AdjustToContents();
            if (ws.Row(r).Height < 20)
                ws.Row(r).Height = 20;
        }
    }

    static IXLRange WriteHeaderValue(IXLWorksheet ws, int row, int colFrom, int colTo, string? value)
    {
        var range = ws.Range(row, colFrom, row, colTo);
        range.Merge();
        var cell = range.FirstCell();
        cell.Value = TeklifVermeExportCommon.Display(value);
        cell.Style.Font.FontSize = 9;
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = TeklifVermeExportCommon.BorderGray;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.WrapText = true;
        return range;
    }

    static void WriteTableHeader(IXLWorksheet ws, ref int row)
    {
        for (int i = 0; i < TeklifVermeExportCommon.TableHeaders.Length; i++)
        {
            var (col, header) = TeklifVermeExportCommon.TableHeaders[i];
            var cell = ws.Cell(row, (int)col);
            cell.Value = header;
            TeklifVermeExportCommon.StyleHeaderCell(cell);
        }

        ws.Row(row).Height = 32;
        row++;
    }

    static void WriteTableRow(IXLWorksheet ws, ref int row, TeklifVermeLineItem line, bool allowEditQty)
    {
        SetText(ws, row, TeklifVermeExportCommon.Column.Tipi, line.Tipi);
        SetText(ws, row, TeklifVermeExportCommon.Column.Kodu, line.Kodu);
        SetText(ws, row, TeklifVermeExportCommon.Column.Tanim, line.Tanim);
        SetText(ws, row, TeklifVermeExportCommon.Column.TeknikTanim, line.TeknikTanim);
        SetText(ws, row, TeklifVermeExportCommon.Column.AnaGrubu, line.AnaGrubu);
        SetText(ws, row, TeklifVermeExportCommon.Column.AltGrubu, line.AltGrubu);
        SetText(ws, row, TeklifVermeExportCommon.Column.Marka, line.Marka);
        SetText(ws, row, TeklifVermeExportCommon.Column.Model, line.Model);

        SetQty(ws, row, TeklifVermeExportCommon.Column.TalepMiktari, line.TalepMiktari);

        var qtyCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.TeklifVerilenMiktar);
        TeklifVermeExportCommon.SetQtyCell(qtyCell, line.TeklifVerilenMiktar);
        TeklifVermeExportCommon.StyleBodyCell(qtyCell, center: true);

        SetText(ws, row, TeklifVermeExportCommon.Column.Birim, line.Birim, center: true);

        var priceCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.TeklifVerilenBirimFiyat);
        TeklifVermeExportCommon.SetMoneyCell(priceCell, line.TeklifVerilenBirimFiyat);
        TeklifVermeExportCommon.StyleBodyCell(priceCell, center: true);

        SetText(ws, row, TeklifVermeExportCommon.Column.ParaBirimi, line.ParaBirimi, center: true);
        SetQty(ws, row, TeklifVermeExportCommon.Column.KdvOrani, line.KdvOrani);
        // SetQty(ws, row, TeklifVermeExportCommon.Column.IskontoYuzde, line.IskontoYuzde);

        var qtyCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.TeklifVerilenMiktar);
        var priceCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.TeklifVerilenBirimFiyat);
        var kdvCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.KdvOrani);
        var totalColLetter = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ToplamTutar);

        var totalCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.ToplamTutar);
        totalCell.FormulaA1 =
            $"=IF(AND({qtyCol}{row}<>\"\",{priceCol}{row}<>\"\"),{qtyCol}{row}*{priceCol}{row},\"\")";
        TeklifVermeExportCommon.StyleBodyCell(totalCell, center: true);
        totalCell.Style.NumberFormat.Format = "#,##0.00";

        var kdvliCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.KdvliToplam);
        kdvliCell.FormulaA1 =
            $"=IF({totalColLetter}{row}=\"\",\"\",{totalColLetter}{row}*(1+IF({kdvCol}{row}=\"\",0,{kdvCol}{row})/100))";
        TeklifVermeExportCommon.StyleBodyCell(kdvliCell, center: true);
        kdvliCell.Style.NumberFormat.Format = "#,##0.00";

        SetDateTimeDisplay(ws, row, TeklifVermeExportCommon.Column.IstenenTeslimTarihi, line.IstenenTeslimTarihi);
        SetDateTimeDisplay(ws, row, TeklifVermeExportCommon.Column.TeslimTarihi, line.TeslimTarihi);

        SetText(ws, row, TeklifVermeExportCommon.Column.Aciklama, line.Aciklama);

        var aciklamaCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.TeklifAciklama);
        aciklamaCell.Value = TeklifVermeExportCommon.Display(line.TeklifAciklama);
        TeklifVermeExportCommon.StyleBodyCell(aciklamaCell);

        ws.Row(row).Height = 22;
        row++;
    }

    static void SetDateTimeDisplay(IXLWorksheet ws, int row, TeklifVermeExportCommon.Column col, string? raw)
    {
        var cell = ws.Cell(row, (int)col);
        if (TeklifVermeExportCommon.TryParseFormDateTimeToTurkeyWallClock(raw, out var dt))
        {
            cell.Value = DateTime.SpecifyKind(dt, DateTimeKind.Unspecified);
            cell.Style.NumberFormat.Format = TeklifVermeExportCommon.DateTimeCellFormat;
        }
        else if (!string.IsNullOrWhiteSpace(raw))
        {
            cell.Value = TeklifVermeExportCommon.Display(raw);
        }
        else
        {
            cell.Clear();
        }

        TeklifVermeExportCommon.StyleBodyCell(cell, center: true);
    }

    static void SetText(IXLWorksheet ws, int row, TeklifVermeExportCommon.Column col, string? text, bool center = false)
    {
        var cell = ws.Cell(row, (int)col);
        cell.Value = TeklifVermeExportCommon.Display(text);
        TeklifVermeExportCommon.StyleBodyCell(cell, center);
    }

    static void SetQty(IXLWorksheet ws, int row, TeklifVermeExportCommon.Column col, double? v)
    {
        var cell = ws.Cell(row, (int)col);
        TeklifVermeExportCommon.SetQtyCell(cell, v);
        TeklifVermeExportCommon.StyleBodyCell(cell, center: true);
    }

    static void WriteFooter(
        IXLWorksheet ws,
        ref int row,
        int firstDataRow,
        int lastDataRow,
        TeklifVermeExportRequest request)
    {
        if (lastDataRow < firstDataRow)
            return;

        var targetPb = TeklifVermeExportCommon.ResolveTargetCurrency(request);
        var needsConversion = TeklifVermeExportCommon.NeedsCurrencyConversion(request);
        int rateLastRow = 0;

        if (needsConversion)
        {
            rateLastRow = WriteRateTable(ws, request, targetPb);
            WriteConvertedLineTotals(ws, firstDataRow, lastDataRow, rateLastRow);
            HideHelperColumns(ws);
        }

        var kurNote = TeklifVermeExportCommon.FormatKurNote(request);
        if (!string.IsNullOrWhiteSpace(kurNote))
            WriteKurNoteRow(ws, ref row, kurNote);

        if (needsConversion)
        {
            foreach (var pb in TeklifVermeExportCommon.GetLineCurrencies(request))
                WriteCurrencySubtotalRow(ws, ref row, firstDataRow, lastDataRow, pb, targetPb);
        }

        WriteDipToplamRow(ws, ref row, firstDataRow, lastDataRow, targetPb, needsConversion);
    }

    static int WriteRateTable(IXLWorksheet ws, TeklifVermeExportRequest request, string targetPb)
    {
        // Gizli kur tablosu: V sütunu = PB kodu, W sütunu = TRY satış kuru (satır 2+). X1 = hedef dip PB.
        var map = TeklifVermeExportCommon.BuildTryKuruMap(request);
        var codes = new HashSet<string>(TeklifVermeExportCommon.CurrencyComparer);
        foreach (var pb in TeklifVermeExportCommon.GetLineCurrencies(request))
            codes.Add(pb);
        codes.Add(targetPb);

        ws.Cell(1, TeklifVermeExportCommon.HiddenColumnTargetPb).Value = targetPb;

        int r = TeklifVermeExportCommon.RateTableFirstRow;
        foreach (var pb in codes.OrderBy(x => x, StringComparer.Ordinal))
        {
            if (!map.TryGetValue(pb, out var tryKuru) || tryKuru <= 0)
                continue;

            ws.Cell(r, TeklifVermeExportCommon.HiddenColumnRatePb).Value = pb;
            ws.Cell(r, TeklifVermeExportCommon.HiddenColumnRateTry).Value = tryKuru;
            ws.Cell(r, TeklifVermeExportCommon.HiddenColumnRateTry).Style.NumberFormat.Format = "#,##0.0000";
            r++;
        }

        return r - 1;
    }

    static void WriteConvertedLineTotals(IXLWorksheet ws, int firstDataRow, int lastDataRow, int rateLastRow)
    {
        if (rateLastRow < TeklifVermeExportCommon.RateTableFirstRow)
            return;

        var totalCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ToplamTutar);
        var kdvliCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.KdvliToplam);
        var pbCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ParaBirimi);
        var convertedCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnConverted);
        var convertedKdvliCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnConvertedKdvli);
        var ratePbCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnRatePb);
        var rateTryCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnRateTry);
        var targetCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnTargetPb);
        var rateFrom = TeklifVermeExportCommon.RateTableFirstRow;
        var ratePbRange = $"${ratePbCol}${rateFrom}:${ratePbCol}${rateLastRow}";
        var rateTryRange = $"${rateTryCol}${rateFrom}:${rateTryCol}${rateLastRow}";

        for (int r = firstDataRow; r <= lastDataRow; r++)
        {
            var cell = ws.Cell(r, TeklifVermeExportCommon.HiddenColumnConverted);
            cell.FormulaA1 =
                $"=IF({totalCol}{r}=\"\",\"\",IFERROR({totalCol}{r}*INDEX({rateTryRange},MATCH({pbCol}{r},{ratePbRange},0))/INDEX({rateTryRange},MATCH(${targetCol}$1,{ratePbRange},0)),\"\"))";
            cell.Style.NumberFormat.Format = "#,##0.00";

            var kdvliCell = ws.Cell(r, TeklifVermeExportCommon.HiddenColumnConvertedKdvli);
            kdvliCell.FormulaA1 =
                $"=IF({kdvliCol}{r}=\"\",\"\",IFERROR({kdvliCol}{r}*INDEX({rateTryRange},MATCH({pbCol}{r},{ratePbRange},0))/INDEX({rateTryRange},MATCH(${targetCol}$1,{ratePbRange},0)),\"\"))";
            kdvliCell.Style.NumberFormat.Format = "#,##0.00";
        }
    }

    static void HideHelperColumns(IXLWorksheet ws)
    {
        for (int c = TeklifVermeExportCommon.HiddenColumnConverted; c <= TeklifVermeExportCommon.HiddenColumnLast; c++)
            ws.Column(c).Hide();
    }

    static void WriteKurNoteRow(IXLWorksheet ws, ref int row, string note)
    {
        ws.Range(row, 1, row, TeklifVermeExportCommon.ColumnCount).Merge();
        var cell = ws.Cell(row, 1);
        cell.Value = note;
        cell.Style.Font.FontSize = 8;
        cell.Style.Font.Italic = true;
        cell.Style.Alignment.WrapText = true;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(row).Height = TeklifVermeExportCommon.KurNoteRowHeight;
        row++;
    }

    static void WriteCurrencySubtotalRow(
        IXLWorksheet ws,
        ref int row,
        int firstDataRow,
        int lastDataRow,
        string paraBirimi,
        string targetPb)
    {
        var totalCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ToplamTutar);
        var kdvliCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.KdvliToplam);
        var pbCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ParaBirimi);
        var convertedCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnConverted);
        var isBaseCurrency = TeklifVermeExportCommon.CurrencyComparer.Equals(paraBirimi, targetPb);

        ws.Cell(row, 1).Value = $"Alt Toplam ({paraBirimi})";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Alignment.WrapText = true;
        ws.Range(row, 2, row, (int)TeklifVermeExportCommon.Column.TeklifVerilenBirimFiyat).Merge();
        ws.Range(row, (int)TeklifVermeExportCommon.Column.KdvOrani, row, (int)TeklifVermeExportCommon.Column.IskontoYuzde)
            .Merge();

        var sumCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.ToplamTutar);
        sumCell.FormulaA1 =
            $"=SUMIF({pbCol}{firstDataRow}:{pbCol}{lastDataRow},\"{paraBirimi}\",{totalCol}{firstDataRow}:{totalCol}{lastDataRow})";
        TeklifVermeExportCommon.StyleFooterCell(sumCell, center: true, bold: true, money: true);

        var kdvliSumCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.KdvliToplam);
        kdvliSumCell.FormulaA1 =
            $"=SUMIF({pbCol}{firstDataRow}:{pbCol}{lastDataRow},\"{paraBirimi}\",{kdvliCol}{firstDataRow}:{kdvliCol}{lastDataRow})";
        TeklifVermeExportCommon.StyleFooterCell(kdvliSumCell, center: true, bold: true, money: true);

        var pbCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.ParaBirimi);
        pbCell.Value = paraBirimi;
        TeklifVermeExportCommon.StyleFooterCell(pbCell, center: true);

        var equivalentAmountCell = ws.Cell(row, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol);
        var equivalentPbCell = ws.Cell(row, (int)TeklifVermeExportCommon.FooterEquivalentPbCol);
        if (isBaseCurrency)
        {
            equivalentAmountCell.Clear(XLClearOptions.Contents);
            equivalentPbCell.Clear(XLClearOptions.Contents);
            TeklifVermeExportCommon.StyleFooterCell(equivalentAmountCell, center: true);
            TeklifVermeExportCommon.StyleFooterCell(equivalentPbCell, center: true);
        }
        else
        {
            equivalentAmountCell.FormulaA1 =
                $"=SUMIF({pbCol}{firstDataRow}:{pbCol}{lastDataRow},\"{paraBirimi}\",{convertedCol}{firstDataRow}:{convertedCol}{lastDataRow})";
            TeklifVermeExportCommon.StyleFooterCell(equivalentAmountCell, center: true, bold: true, money: true);

            equivalentPbCell.Value = TeklifVermeExportCommon.Display(targetPb);
            TeklifVermeExportCommon.StyleFooterCell(equivalentPbCell, center: true, bold: true);
        }

        row++;
    }

    static void WriteDipToplamRow(
        IXLWorksheet ws,
        ref int row,
        int firstDataRow,
        int lastDataRow,
        string targetPb,
        bool needsConversion)
    {
        var totalCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ToplamTutar);
        var kdvliCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.KdvliToplam);
        var convertedCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnConverted);
        var convertedKdvliCol = XLHelper.GetColumnLetterFromNumber(TeklifVermeExportCommon.HiddenColumnConvertedKdvli);

        ws.Cell(row, 1).Value = $"Dip Toplam Tutar ({targetPb})";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Alignment.WrapText = true;
        ws.Range(row, 2, row, (int)TeklifVermeExportCommon.Column.TeklifVerilenBirimFiyat).Merge();
        ws.Range(row, (int)TeklifVermeExportCommon.Column.KdvOrani, row, (int)TeklifVermeExportCommon.Column.IskontoYuzde)
            .Merge();

        var sumCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.ToplamTutar);
        sumCell.FormulaA1 = needsConversion
            ? $"=SUM({convertedCol}{firstDataRow}:{convertedCol}{lastDataRow})"
            : $"=SUM({totalCol}{firstDataRow}:{totalCol}{lastDataRow})";
        TeklifVermeExportCommon.StyleFooterCell(sumCell, center: true, bold: true, money: true);

        var kdvliSumCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.KdvliToplam);
        kdvliSumCell.FormulaA1 = needsConversion
            ? $"=SUM({convertedKdvliCol}{firstDataRow}:{convertedKdvliCol}{lastDataRow})"
            : $"=SUM({kdvliCol}{firstDataRow}:{kdvliCol}{lastDataRow})";
        TeklifVermeExportCommon.StyleFooterCell(kdvliSumCell, center: true, bold: true, money: true);

        var pbCell = ws.Cell(row, (int)TeklifVermeExportCommon.Column.ParaBirimi);
        pbCell.Value = TeklifVermeExportCommon.Display(targetPb);
        TeklifVermeExportCommon.StyleFooterCell(pbCell, center: true);

        ws.Cell(row, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol).Clear(XLClearOptions.Contents);
        ws.Cell(row, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).Clear(XLClearOptions.Contents);
        TeklifVermeExportCommon.StyleFooterCell(
            ws.Cell(row, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol), center: true);
        TeklifVermeExportCommon.StyleFooterCell(
            ws.Cell(row, (int)TeklifVermeExportCommon.FooterEquivalentPbCol), center: true);
        row++;
    }

    static void ApplyColumnWidths(IXLWorksheet ws)
    {
        double[] widths =
        {
            10, 14, 18, 16, 12, 12, 10, 10, 11, 12, 8, 14, 9, 8, 9, 12, 12, 14, 12, 14, 16,
        };
        for (int i = 0; i < widths.Length; i++)
            ws.Column(i + 1).Width = widths[i];
    }

    static void EmbedMetadata(XLWorkbook wb, TeklifVermeExportMetadata metadata)
    {
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropExportGuid, metadata.ExportGuid);
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropBelgeNo, metadata.BelgeNo);
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropExportUtc, metadata.ExportUtc);
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropLineCount, metadata.LineCount.ToString(CultureInfo.InvariantCulture));
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropAllowEditOfferedQty,
            metadata.AllowEditOfferedQty.ToString(CultureInfo.InvariantCulture));
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropFirstDataRow,
            metadata.FirstDataRow.ToString(CultureInfo.InvariantCulture));
        wb.CustomProperties.Add(TeklifVermeExportCommon.PropLastDataRow,
            metadata.LastDataRow.ToString(CultureInfo.InvariantCulture));
    }
}
