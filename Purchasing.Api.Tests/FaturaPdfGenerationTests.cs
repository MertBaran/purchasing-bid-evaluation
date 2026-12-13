using Purchasing.Api.Examples;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class FaturaPdfGenerationTests
{
    [Fact]
    public void FaturaPdfBuilder_Sample_ProducesValidPdf()
    {
        var req = FaturaPdfSample.CreateSimulatedCspRequest();
        var bytes = FaturaPdfBuilder.ToByteArray(req);
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 500);
        Assert.Equal("%PDF"u8.ToArray(), bytes.AsSpan(0, 4).ToArray());
    }

    [Theory]
    [InlineData("10.000", 10000d)]
    [InlineData("10.000,00", 10000d)]
    [InlineData("10000", 10000d)]
    [InlineData("10000.00", 10000d)]
    [InlineData("28500,5", 28500.5d)]
    public void FaturaExportCommon_ParseGridDouble_TurkishFormats(string input, double expected)
    {
        var n = FaturaExportCommon.ParseGridDouble(input);
        Assert.NotNull(n);
        Assert.Equal(expected, n.Value, 3);
    }

    [Fact]
    public void FaturaExportCommon_MapFaturaLine_ReadsGridColumns()
    {
        var cells = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "SiparisMiktari", ["Value"] = 4m },
            new Dictionary<string, object?> { ["Name"] = "TeklifFiyati", ["Value"] = 2500m },
            new Dictionary<string, object?> { ["Name"] = "ToplamTutar", ["Text"] = "10.000,00" },
        };

        var line = FaturaExportCommon.MapFaturaLine(cells);
        Assert.Equal(4, line.Miktar);
        Assert.Equal(2500, line.BirimFiyat);
        Assert.Equal(10000, line.SatirToplam);
    }

    [Fact]
    public void FaturaExportCommon_MapOdemeTakvimiLine_ReadsTutar()
    {
        var cells = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "SiraNo", ["Value"] = 1 },
            new Dictionary<string, object?> { ["Name"] = "Tutar", ["Text"] = "10000.00" },
            new Dictionary<string, object?> { ["Name"] = "OdemeTarihi", ["Text"] = "2026-07-01" },
        };

        var row = FaturaExportCommon.MapOdemeTakvimiLine(cells);
        Assert.Equal(1, row.SiraNo);
        Assert.Equal(10000, row.Tutar);
    }
}
