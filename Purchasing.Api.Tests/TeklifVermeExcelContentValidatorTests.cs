using System.IO.Compression;
using System.Text.Json;
using ClosedXML.Excel;
using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class TeklifVermeExcelContentValidatorTests
{
    static TeklifVermeExportRequest LoadSample()
    {
        var json = File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "Purchasing.Api", "output", "teklif-verme-sample-request.json")));
        return JsonSerializer.Deserialize<TeklifVermeExportRequest>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Fact]
    public void Validate_DetectsLateDeliveryAndQtyMismatch()
    {
        var req = LoadSample();
        req.AllowEditOfferedQty = true;
        req.Lines[0].TeklifVerilenMiktar = 10;
        req.Lines[0].TeslimTarihi = "25.06.2026 14:30";

        using var ms = new MemoryStream();
        var metadata = TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var result = TeklifVermeExcelContentValidator.Validate(wb, metadata);

        Assert.False(result.Ok, $"issues={result.Issues.Count}, msg={result.UserMessage}");
        Assert.Equal(2, result.Issues.Count);
        Assert.Contains(result.Issues, i => i.Code == "MiktarFarki");
        Assert.Contains(result.Issues, i => i.Code == "GecTeslim");
        Assert.Contains("Kaydetmeye devam etmek istiyor musunuz?", result.UserMessage!, StringComparison.Ordinal);
        Assert.Contains("Satır", result.UserMessage!, StringComparison.Ordinal);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_KurNoteRow_HasCompactHeight()
    {
        var req = LoadSample();
        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var kurCell = ws.CellsUsed(c => c.GetString().Contains("Döviz kuru satış", StringComparison.Ordinal))
            .First();
        Assert.True(ws.Row(kurCell.Address.RowNumber).Height <= 18);
    }

    [Fact]
    public void TeklifVermeExcelBuilder_SheetXml_UsesTypeValidationsOnly()
    {
        var req = LoadSample();
        using var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;

        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        var xml = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()).ReadToEnd();
        Assert.Contains("Geçersiz tarih", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("Devam etmek istiyor musunuz?", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("Miktar farkı", xml, StringComparison.Ordinal);
    }
}
