using System.IO.Compression;
using System.Text.Json;
using ClosedXML.Excel;
using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Purchasing.Api.Validation;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class TeklifVermeExcelGenerationTests
{
    static readonly string SampleJsonPath = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..",
        "Purchasing.Api", "output", "teklif-verme-sample-request.json"));

    static TeklifVermeExportRequest LoadSample()
    {
        var json = File.ReadAllText(SampleJsonPath);
        return JsonSerializer.Deserialize<TeklifVermeExportRequest>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Fact]
    public void TeklifVermeExcelBuilder_SampleRequest_ProducesProtectedWorkbookWithMetadata()
    {
        Assert.True(File.Exists(SampleJsonPath), $"Missing sample: {SampleJsonPath}");
        var req = LoadSample();

        TeklifVermeExportRegistry.Clear();
        using var ms = new MemoryStream();
        var metadata = TeklifVermeExcelBuilder.Write(ms, req);
        TeklifVermeExportRegistry.Register(metadata);

        Assert.NotEmpty(metadata.ExportGuid);
        Assert.Equal(req.BelgeNo, metadata.BelgeNo);
        Assert.Equal(req.Lines.Count, metadata.LineCount);

        ms.Position = 0;
        Assert.True(TeklifVermeExcelMetadataReader.TryRead(ms, out var readMeta, out _));
        Assert.Equal(metadata.ExportGuid, readMeta!.ExportGuid);

        ms.Position = 0;
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        Assert.True(ws.IsProtected);
        Assert.True(wb.IsProtected);
        Assert.Single(wb.Worksheets);

        var verify = TeklifVermeMetadataVerifier.Compare(readMeta, TeklifVermeExportRegistry.GetLast());
        Assert.True(verify.Match);
        Assert.Equal("UYUŞUYOR", verify.Summary);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_EditableCells_AreUnlockedIncludingPriceAndHeader()
    {
        var req = LoadSample();
        req.AllowEditOfferedQty = true;

        using var ms = new MemoryStream();
        var metadata = TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var firstRow = metadata.FirstDataRow;

        Assert.False(ws.Cell(6, 2).Style.Protection.Locked);
        Assert.False(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.TeklifVerilenMiktar).Style.Protection.Locked);
        Assert.False(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.TeklifVerilenBirimFiyat).Style.Protection.Locked);
        Assert.False(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.KdvOrani).Style.Protection.Locked);
        Assert.True(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.IskontoYuzde).Style.Protection.Locked);
        Assert.True(ws.Column((int)TeklifVermeExportCommon.Column.IskontoYuzde).IsHidden);
        Assert.True(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.KdvliToplam).Style.Protection.Locked);
        Assert.False(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.TeslimTarihi).Style.Protection.Locked);
        Assert.False(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.TeklifAciklama).Style.Protection.Locked);
        Assert.True(ws.Cell(firstRow, (int)TeklifVermeExportCommon.Column.Tipi).Style.Protection.Locked);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_GenelAciklama_IsEditableMultiRowBlock()
    {
        var req = LoadSample();
        req.GenelAciklama = "Satır 1\nSatır 2\nSatır 3";

        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var labelCell = ws.CellsUsed(c => c.GetString().Trim() == "Genel Açıklama").First();
        var startRow = labelCell.Address.RowNumber;
        var valueCell = ws.Cell(startRow, 2);

        Assert.True(valueCell.IsMerged());
        Assert.Equal(startRow + TeklifVermeExportCommon.GenelAciklamaRowCount - 1, valueCell.MergedRange().LastRow().RowNumber());
        Assert.False(valueCell.Style.Protection.Locked);
        Assert.Contains("Satır 1", valueCell.GetString(), StringComparison.Ordinal);
        Assert.Contains("Satır 2", valueCell.GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_WorkbookXml_HasStructureLock()
    {
        var req = LoadSample();
        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
        var entry = zip.GetEntry("xl/workbook.xml");
        Assert.NotNull(entry);
        using var reader = new StreamReader(entry!.Open());
        var xml = reader.ReadToEnd();
        Assert.Contains("lockStructure=\"1\"", xml);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_SingleCurrency_UsesSimpleSumForDipToplam()
    {
        var req = LoadSample();
        foreach (var line in req.Lines)
            line.ParaBirimi = "TRY";
        req.ExchangeRates = new List<TeklifVermeExchangeRate>();

        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var dipCell = FindDipToplamCell(ws);
        Assert.Contains("SUM(P", dipCell.FormulaA1, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SUM(V", dipCell.FormulaA1, StringComparison.OrdinalIgnoreCase);

        var kdvliDipCell = ws.Cell(dipCell.Address.RowNumber, (int)TeklifVermeExportCommon.Column.KdvliToplam);
        Assert.Contains("SUM(Q", kdvliDipCell.FormulaA1, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_MultiCurrency_UsesConvertedSumAndKurNote()
    {
        var req = LoadSample();
        Assert.True(TeklifVermeExportCommon.NeedsCurrencyConversion(req));

        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);

        var dipCell = FindDipToplamCell(ws);
        Assert.Contains("SUM(V", dipCell.FormulaA1, StringComparison.OrdinalIgnoreCase);

        var kdvliDipCell = ws.Cell(dipCell.Address.RowNumber, (int)TeklifVermeExportCommon.Column.KdvliToplam);
        Assert.Contains("SUM(W", kdvliDipCell.FormulaA1, StringComparison.OrdinalIgnoreCase);

        var kurNote = ws.CellsUsed(c => c.GetString().Contains("Döviz kuru satış", StringComparison.Ordinal))
            .FirstOrDefault();
        Assert.NotNull(kurNote);
        Assert.Contains("USD", kurNote!.GetString(), StringComparison.Ordinal);

        Assert.Contains("Alt Toplam (TRY)", ws.CellsUsed(c => c.GetString().Contains("Alt Toplam", StringComparison.Ordinal))
            .Select(c => c.GetString()));
    }

    [Fact]
    public void TeklifVermeExportValidator_RequiresRatesWhenCurrenciesDiffer()
    {
        var req = LoadSample();
        req.ExchangeRates = new List<TeklifVermeExchangeRate>();

        Assert.False(TeklifVermeExportRequestValidator.TryValidate(req, out var msg));
        Assert.Contains("exchangeRates", msg, StringComparison.OrdinalIgnoreCase);
    }

    static IXLCell FindDipToplamCell(IXLWorksheet ws)
    {
        var cell = ws.CellsUsed(c => c.GetString().Trim().StartsWith("Dip Toplam Tutar", StringComparison.Ordinal))
            .FirstOrDefault();
        Assert.NotNull(cell);
        var row = cell!.Address.RowNumber;
        return ws.Cell(row, (int)TeklifVermeExportCommon.Column.ToplamTutar);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_LineTotal_IsQtyTimesUnitPriceOnly()
    {
        var req = LoadSample();
        req.Lines[0].TeklifVerilenMiktar = 10;
        req.Lines[0].TeklifVerilenBirimFiyat = 100;
        req.Lines[0].IskontoYuzde = 25;
        req.Lines[0].KdvOrani = 20;

        using var ms = new MemoryStream();
        var metadata = TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var formula = ws.Cell(metadata.FirstDataRow, (int)TeklifVermeExportCommon.Column.ToplamTutar).FormulaA1;

        var qtyCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.TeklifVerilenMiktar);
        var priceCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.TeklifVerilenBirimFiyat);
        var row = metadata.FirstDataRow;
        Assert.StartsWith("IF(AND(", formula.TrimStart('='), StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"{qtyCol}{row}*{priceCol}{row}", formula, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Iskonto", formula, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/100", formula, StringComparison.Ordinal);

        var kdvliFormula = ws.Cell(metadata.FirstDataRow, (int)TeklifVermeExportCommon.Column.KdvliToplam).FormulaA1;
        var totalCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.ToplamTutar);
        var kdvCol = XLHelper.GetColumnLetterFromNumber((int)TeklifVermeExportCommon.Column.KdvOrani);
        Assert.Contains(totalCol, kdvliFormula, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(kdvCol, kdvliFormula, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_EditableQtyCell_RespectsAllowEditOfferedQty()
    {
        var req = LoadSample();
        req.AllowEditOfferedQty = false;

        using var ms = new MemoryStream();
        var metadata = TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var qtyCell = ws.Cell(metadata.FirstDataRow, (int)TeklifVermeExportCommon.Column.TeklifVerilenMiktar);
        Assert.True(qtyCell.Style.Protection.Locked);

        req.AllowEditOfferedQty = true;
        using var ms2 = new MemoryStream();
        var metadata2 = TeklifVermeExcelBuilder.Write(ms2, req);
        ms2.Position = 0;
        using var wb2 = new XLWorkbook(ms2);
        var ws2 = wb2.Worksheet(TeklifVermeExportCommon.SheetName);
        var qtyCell2 = ws2.Cell(metadata2.FirstDataRow, (int)TeklifVermeExportCommon.Column.TeklifVerilenMiktar);
        Assert.False(qtyCell2.Style.Protection.Locked);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_SheetXml_DoesNotContainInvalidDateFormula()
    {
        var req = LoadSample();
        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var zip = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: true);
        var entry = zip.GetEntry("xl/worksheets/sheet1.xml");
        Assert.NotNull(entry);
        using var reader = new StreamReader(entry!.Open());
        var xml = reader.ReadToEnd();
        Assert.DoesNotContain("DATE(2100,12,31,23,59,59)", xml);
        Assert.Contains("Geçersiz tarih", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("sqref=\"\"", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_FooterRows_HaveAdequateHeightAfterColumnWidths()
    {
        var req = LoadSample();
        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var dipLabel = ws.CellsUsed(c => c.GetString().Trim().StartsWith("Dip Toplam Tutar", StringComparison.Ordinal)).First();
        var row = dipLabel.Address.RowNumber;
        Assert.True(ws.Row(row).Height >= 22, $"Footer row height was {ws.Row(row).Height}");
    }

    [Fact]
    public void TeklifVermeMetadataVerifier_DifferentGuid_DoesNotMatch()
    {
        var last = new TeklifVermeExportMetadata
        {
            ExportGuid = Guid.NewGuid().ToString("N"),
            BelgeNo = "TKFV.12062026.0083",
            LineCount = 3,
        };
        var file = new TeklifVermeExportMetadata
        {
            ExportGuid = Guid.NewGuid().ToString("N"),
            BelgeNo = "TKFV.12062026.0083",
            LineCount = 3,
        };

        var result = TeklifVermeMetadataVerifier.Compare(file, last);
        Assert.False(result.Match);
        Assert.Equal("UYUŞMUYOR", result.Summary);
    }

    [Fact]
    public void TryParseFormDateTimeToTurkeyWallClock_UtcIso_ConvertsToTurkeyWallClock()
    {
        Assert.True(TeklifVermeExportCommon.TryParseFormDateTimeToTurkeyWallClock(
            "2026-06-21T14:30:00Z", out var dt));
        Assert.Equal(2026, dt.Year);
        Assert.Equal(6, dt.Month);
        Assert.Equal(21, dt.Day);
        Assert.Equal(17, dt.Hour);
        Assert.Equal(30, dt.Minute);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_IstenenTeslimUtc_WrittenAsTurkeyWallClockInSheet()
    {
        var req = LoadSample();
        req.Lines[0].IstenenTeslimTarihi = "2026-06-21T14:30:00Z";

        using var ms = new MemoryStream();
        var metadata = TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var cell = ws.Cell(metadata.FirstDataRow, (int)TeklifVermeExportCommon.Column.IstenenTeslimTarihi);

        Assert.Equal(new DateTime(2026, 6, 21, 17, 30, 0), cell.GetDateTime());
    }
}
