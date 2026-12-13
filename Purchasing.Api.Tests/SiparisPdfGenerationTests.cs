using Purchasing.Api.Examples;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class SiparisPdfGenerationTests
{
    [Fact]
    public void SiparisPdfBuilder_Sample_ProducesValidPdfWithFiveLines()
    {
        var req = SiparisPdfSample.CreateSimulatedCspRequest();
        Assert.Equal(5, req.Lines.Count);

        var bytes = SiparisPdfBuilder.ToByteArray(req);
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 500);
        Assert.Equal("%PDF"u8.ToArray(), bytes.AsSpan(0, 4).ToArray());

        var sum = req.Lines.Sum(l => l.SatirToplam ?? 0);
        Assert.Equal(39_050, sum);
    }

    [Fact]
    public void SiparisExportCommon_FmtGridTeslimLines_SplitsDateAndTime()
    {
        SiparisExportCommon.FmtGridTeslimLines("2026-07-03T10:00:00+03:00", out var date, out var time);
        Assert.Equal("03.07.2026", date);
        Assert.Equal("10:00", time);

        SiparisExportCommon.FmtGridTeslimLines("2026-06-28", out date, out time);
        Assert.Equal("28.06.2026", date);
        Assert.Equal("00:00", time);
    }

    [Theory]
    [InlineData("10.000", 10000d)]
    [InlineData("10.000,00", 10000d)]
    [InlineData("10000", 10000d)]
    [InlineData("10000.00", 10000d)]
    [InlineData("28500,5", 28500.5d)]
    public void SiparisExportCommon_ParseGridDouble_TurkishFormats(string input, double expected)
    {
        var n = SiparisExportCommon.ParseGridDouble(input);
        Assert.NotNull(n);
        Assert.Equal(expected, n.Value, 3);
    }

    [Fact]
    public void SiparisExportCommon_NormalizeFirmaContact_SplitsCombinedEmailField()
    {
        var firma = new Purchasing.Api.Models.SiparisFirma
        {
            YetkiliEmail = "Deniz Yılmaz · deniz@example.com",
        };
        SiparisExportCommon.NormalizeFirmaContact(firma);
        Assert.Equal("Deniz Yılmaz", firma.YetkiliAdSoyad);
        Assert.Equal("deniz@example.com", firma.YetkiliEmail);
        Assert.Equal("Deniz Yılmaz", SiparisExportCommon.FirmaYetkiliAdSoyad(firma));
        Assert.Equal("deniz@example.com", SiparisExportCommon.FirmaYetkiliEmail(firma));
    }

    [Fact]
    public void SiparisExportCommon_MapGridLine_ReadsSiparisGridColumns()
    {
        var cells = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "MalzemeTeknikTanim", ["Text"] = "Ahşap masa" },
            new Dictionary<string, object?> { ["Name"] = "SiparisMiktari", ["Value"] = 4m },
            new Dictionary<string, object?> { ["Name"] = "TeklifFiyati", ["Value"] = 2500m },
            new Dictionary<string, object?> { ["Name"] = "ToplamTutar", ["Text"] = "10.000,00" },
        };

        var line = SiparisExportCommon.MapGridLine(cells);
        Assert.Equal("Ahşap masa", line.TeknikTanim);
        Assert.Equal(4, line.Miktar);
        Assert.Equal(2500, line.BirimFiyat);
        Assert.Equal(10000, line.SatirToplam);
    }
}
