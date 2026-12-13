using ClosedXML.Excel;
using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public class MukayeseExcelFirmaOzetTests
{
    [Fact]
    public void KararOzeti_FirmaOzet_AyniCaridenBirdenFazlaMalzeme_AyriSatirlardaYazar()
    {
        var request = new ExportRequest
        {
            CurrencySymbol = "₺",
            Items =
            [
                new ExportItem
                {
                    Material = "Malzeme A",
                    Code = "KOD-A",
                    Quantity = 10,
                    Unit = "Adet",
                    SelectedSupplierId = 1,
                    Quotes =
                    [
                        new ExportQuote
                        {
                            SupplierId = 1,
                            SupplierName = "Firma X",
                            TeklifMiktari = 10,
                            LineTotalAdjusted = 100,
                        },
                    ],
                },
                new ExportItem
                {
                    Material = "Malzeme B",
                    Code = "KOD-B",
                    Quantity = 5,
                    Unit = "Adet",
                    SelectedSupplierId = 1,
                    Quotes =
                    [
                        new ExportQuote
                        {
                            SupplierId = 1,
                            SupplierName = "Firma X",
                            TeklifMiktari = 5,
                            LineTotalAdjusted = 50,
                        },
                    ],
                },
            ],
        };

        using var ms = new MemoryStream();
        MukayeseExcelBuilder.Write(ms, request);
        ms.Position = 0;

        using var wb = new XLWorkbook(ms);
        var oz = wb.Worksheet("Karar Özeti");

        var headerRow = oz.RowsUsed()
            .First(r => oz.Cell(r.RowNumber(), 4).GetString() == "Malzeme (Kod), Alınacak Birim, Teslim")
            .RowNumber();

        var materialCells = new List<string>();
        for (var row = headerRow + 1; row <= oz.LastRowUsed().RowNumber(); row++)
        {
            if (oz.Cell(row, 2).GetString() == "TOPLAM")
                break;

            var material = oz.Cell(row, 4).GetString();
            if (!string.IsNullOrWhiteSpace(material))
                materialCells.Add(material);
        }

        Assert.Equal(2, materialCells.Count);
        Assert.Contains(materialCells, s => s.Contains("Malzeme A", StringComparison.Ordinal));
        Assert.Contains(materialCells, s => s.Contains("Malzeme B", StringComparison.Ordinal));
    }
}
