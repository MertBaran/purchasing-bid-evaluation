using System.Text.Json;
using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class TalepPdfGenerationTests
{
    static readonly string SampleJsonPath = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..",
        "Purchasing.Api", "output", "talep-sample-request.json"));

    [Fact]
    public void TalepPdfBuilder_SampleRequest_ProducesNonEmptyPdf()
    {
        Assert.True(File.Exists(SampleJsonPath), $"Missing sample: {SampleJsonPath}");

        var json = File.ReadAllText(SampleJsonPath);
        var req = JsonSerializer.Deserialize<TalepExportRequest>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(req);
        Assert.NotEmpty(req!.Lines);

        var bytes = TalepPdfBuilder.ToByteArray(req);
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 500);
        Assert.Equal(0x25, bytes[0]); // %
        Assert.Equal(0x50, bytes[1]); // P
        Assert.Equal(0x44, bytes[2]); // D
        Assert.Equal(0x46, bytes[3]); // F

        var outputPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..",
            "Purchasing.Api", "output", "talep-sample.pdf"));
        File.WriteAllBytes(outputPath, bytes);
    }

    [Fact]
    public void TalepPdfTableLayout_HasFiveFixedColumns()
    {
        var lines = new List<TalepLineItem>
        {
            new()
            {
                Tipi = "Malzeme",
                Kodu = "MAL-001",
                Tanimi = "Test",
                TalepMiktari = 1,
                Birim = "Adet",
            },
        };

        var layout = TalepPdfTableLayout.Build(lines, contentWidth: 500);
        var cols = layout.Columns;

        Assert.Equal(5, cols.Length);
        Assert.Equal(TalepPdfColumn.Sira, cols[0]);
        Assert.Equal(TalepPdfColumn.Kodu, cols[1]);
        Assert.Equal(TalepPdfColumn.MalHizmetCinsi, cols[2]);
        Assert.Equal(TalepPdfColumn.Miktar, cols[3]);
        Assert.Equal(TalepPdfColumn.Birim, cols[4]);
        // Assert.Equal(TalepPdfColumn.StokMiktari, cols[5]);
        // Assert.Equal(TalepPdfColumn.TeslimAmbari, cols[6]);
    }

    [Fact]
    public void FormatMalHizmetCinsi_CombinesTanimAndTeknikTanim()
    {
        var line = new TalepLineItem
        {
            Tanimi = "Danışmanlık",
            TeknikTanim = "3 ay",
        };

        Assert.Equal("Danışmanlık - 3 ay", TalepExportCommon.FormatMalHizmetCinsi(line));
    }

    [Fact]
    public void FormatMalHizmetCinsi_OmitsEmptyTeknikTanimAndTipi()
    {
        var line = new TalepLineItem { Tanimi = "Kalem", Tipi = "Hizmet" };
        Assert.Equal("Kalem", TalepExportCommon.FormatMalHizmetCinsi(line));
    }

    [Fact]
    public void TableCellText_KoduColumn_ReturnsMalzemeKodu()
    {
        var line = new TalepLineItem { Kodu = "IT-HW-LAP-001" };
        Assert.Equal("IT-HW-LAP-001", TalepExportCommon.TableCellText(TalepPdfColumn.Kodu, line, 1));
    }

    [Fact]
    public void TableCellText_SiraColumn_ReturnsRowNumber()
    {
        var line = new TalepLineItem { Tanimi = "Test" };
        Assert.Equal("3", TalepExportCommon.TableCellText(TalepPdfColumn.Sira, line, 3));
    }

    [Fact]
    public void FmtLineDateTime_UsesTurkeyWallClock()
    {
        Assert.Equal("15.06.2026 14:30", TalepExportCommon.FmtLineDateTime("2026-06-15T14:30:00+03:00"));
        Assert.Equal("15.06.2026 14:30", TalepExportCommon.FmtLineDateTime("2026-06-15T11:30:00Z"));
        Assert.Equal("15.06.2026 00:00", TalepExportCommon.FmtLineDateTime("2026-06-15"));
    }

    [Fact]
    public void FormatMiktar_AlwaysUsesCommaDecimal()
    {
        Assert.Equal("5,00", TalepExportCommon.FormatMiktar(5));
        Assert.Equal("2,50", TalepExportCommon.FormatMiktar(2.5));
        Assert.Equal("—", TalepExportCommon.FormatMiktar(null));
    }
}
