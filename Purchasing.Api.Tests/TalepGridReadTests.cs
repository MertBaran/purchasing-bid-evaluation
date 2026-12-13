using System.Collections.Generic;
using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class TalepGridReadTests
{
    static List<Dictionary<string, object?>> SampleRowCells() =>
    [
        new() { ["Name"] = "TipText", ["Text"] = "Malzeme", ["Value"] = "M" },
        new() { ["Name"] = "Kodu", ["Text"] = "MAL-001", ["Value"] = "MAL-001" },
        new() { ["Name"] = "TeslimAmbari", ["Text"] = "Seka Marina Ambarı", ["Value"] = "ALT-AMB-SEKA" },
        new() { ["Name"] = "SatSorumlusu", ["Text"] = "Mehmet Kaya", ["Value"] = 1 },
        new() { ["Name"] = "TalepMiktari", ["Text"] = "5", ["Value"] = 5 },
        new() { ["Name"] = "StokMiktari", ["Text"] = "10", ["Value"] = 10 },
        new() { ["Name"] = "SonSatMiktari", ["Text"] = "1", ["Value"] = 1 },
        new() { ["Name"] = "TahminiFiyat", ["Text"] = "5.001,00", ["Value"] = 5001.0 },
        new() { ["Name"] = "KDVOrani", ["Text"] = "20", ["Value"] = 20 },
    ];

    [Fact]
    public void GridCellText_CellsCollection_ReturnsTextNotValue()
    {
        var cells = SampleRowCells();

        Assert.Equal("Seka Marina Ambarı", TalepExportCommon.GridCellText(cells, "TeslimAmbari"));
        Assert.Equal("Mehmet Kaya", TalepExportCommon.GridCellText(cells, "SatSorumlusu"));
        Assert.Equal("MAL-001", TalepExportCommon.GridCellText(cells, "Kodu"));
    }

    [Fact]
    public void GridCellText_MissingOrEmptyText_ReturnsNull()
    {
        var cells = new List<Dictionary<string, object?>>
        {
            new() { ["Name"] = "TeslimAmbari", ["Value"] = "ALT-AMB-SEKA" },
        };

        Assert.Null(TalepExportCommon.GridCellText(cells, "TeslimAmbari"));
        Assert.Null(TalepExportCommon.GridCellText(cells, "YokOlanKolon"));
    }

    [Fact]
    public void GridCellDouble_CellsCollection_ParsesNumbers()
    {
        var cells = SampleRowCells();

        Assert.Equal(5, TalepExportCommon.GridCellDouble(cells, "TalepMiktari"));
        Assert.Equal(10, TalepExportCommon.GridCellDouble(cells, "StokMiktari"));
        Assert.Equal(1, TalepExportCommon.GridCellDouble(cells, "SonSatMiktari"));
        Assert.Equal(5001, TalepExportCommon.GridCellDouble(cells, "TahminiFiyat"));
        Assert.Equal(20, TalepExportCommon.GridCellDouble(cells, "KDVOrani"));
    }

    [Theory]
    [InlineData("10.000", 10000d)]
    [InlineData("10.000,00", 10000d)]
    [InlineData("1.115,20", 1115.2d)]
    [InlineData("1.115.20", 1115.2d)]
    [InlineData("10000.00", 10000d)]
    [InlineData("28500,5", 28500.5d)]
    public void ParseGridDouble_TurkishFormats(string input, double expected)
    {
        var n = TalepExportCommon.ParseGridDouble(input);
        Assert.NotNull(n);
        Assert.Equal(expected, n.Value, 3);
    }

    [Fact]
    public void GridCellDouble_PrefersTextOverWrongValue()
    {
        var cells = new List<Dictionary<string, object?>>
        {
            new() { ["Name"] = "TalepMiktari", ["Text"] = "1.115,20", ["Value"] = 111520m },
            new() { ["Name"] = "StokMiktari", ["Text"] = "1.115,20", ["Value"] = "1.115.20" },
        };

        Assert.Equal(1115.2, TalepExportCommon.GridCellDouble(cells, "TalepMiktari"));
        Assert.Equal(1115.2, TalepExportCommon.GridCellDouble(cells, "StokMiktari"));
    }

    [Fact]
    public void FormatMiktar_RendersTurkishDecimal()
    {
        Assert.Equal("1.115,20", TalepExportCommon.FormatMiktar(1115.2));
    }
}
