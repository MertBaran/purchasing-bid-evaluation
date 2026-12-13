using Purchasing.Api.Models;
using Purchasing.Api.Services;
using PdfSharp.Pdf.IO;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class FiyatArastirmaPdfGenerationTests
{
    static ExportRequest BuildSampleRequest(bool multiFirm = false)
    {
        var request = new ExportRequest
        {
            Currency = "TRY",
            CurrencySymbol = "₺",
            TeklifGrupNo = "TG-2026-0142",
            DegerlendirmeBelgeNo = "DEG.04082026.0007",
            DocumentDate = "2026-08-04",
        KikMaddesi = "22(d) bendi",
        UsrFirmaAdi = "Örnek Kurum A.Ş.",
        GenelMudurAdi = "Ayşe Demir",
        AlimGorevlisiAdSoyad = "Mehmet Kaya",
        Items =
            [
                new ExportItem
                {
                    Material = "Dizüstü Bilgisayar",
                    Code = "IT-HW-LAP-001",
                    Quantity = 2,
                    Unit = "Adet",
                    SelectedSupplierId = 1,
                    Quotes =
                    [
                        new ExportQuote
                        {
                            SupplierId = 1,
                            SupplierName = "Örnek Kurum A.Ş.",
                            CariKodu = "C-001",
                            TeklifMiktari = 2,
                            UnitPrice = 28500,
                            Total = 57000,
                            LineTotalAdjusted = 57000,
                        },
                        new ExportQuote
                        {
                            SupplierId = 2,
                            SupplierName = "ABC Teknoloji Ltd.",
                            CariKodu = "C-002",
                            TeklifMiktari = 2,
                            UnitPrice = 29900,
                            Total = 59800,
                            LineTotalAdjusted = 59800,
                        },
                        new ExportQuote
                        {
                            SupplierId = 3,
                            SupplierName = "XYZ Bilişim San.",
                            CariKodu = "C-003",
                            TeklifMiktari = 2,
                            UnitPrice = 31000,
                            Total = 62000,
                            LineTotalAdjusted = 62000,
                        },
                    ],
                },
                new ExportItem
                {
                    Material = "Yazıcı",
                    Code = "IT-HW-PRN-010",
                    Quantity = 1,
                    Unit = "Adet",
                    SelectedSupplierId = multiFirm ? 2 : 1,
                    Quotes =
                    [
                        new ExportQuote
                        {
                            SupplierId = 1,
                            SupplierName = "Örnek Kurum A.Ş.",
                            CariKodu = "C-001",
                            TeklifMiktari = 1,
                            UnitPrice = 8500,
                            Total = 8500,
                            LineTotalAdjusted = 8500,
                        },
                        new ExportQuote
                        {
                            SupplierId = 2,
                            SupplierName = "ABC Teknoloji Ltd.",
                            CariKodu = "C-002",
                            TeklifMiktari = 1,
                            UnitPrice = 7900,
                            Total = 7900,
                            LineTotalAdjusted = 7900,
                        },
                    ],
                },
            ],
        };

        if (multiFirm)
        {
            request.Items[0].SupplierAllocations =
            [
                new SupplierAllocation { SupplierId = 1, AlinacakMiktar = 2 },
            ];
            request.Items[1].SelectedSupplierId = 2;
        }

        request.SelectedTotal = MukayeseExportCommon.SumSelected(request);
        return request;
    }

    [Fact]
    public void FiyatArastirmaPdf_SingleFirm_ProducesValidPdf()
    {
        var bytes = GeneratePdf(BuildSampleRequest(false));
        AssertPdf(bytes);
        var output = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "Purchasing.Api", "output", "fiyat-arastirma-sample.pdf"));
        File.WriteAllBytes(output, bytes);
    }

    [Fact]
    public void FiyatArastirmaPdf_MultiFirm_ProducesValidPdf()
    {
        var bytes = GeneratePdf(BuildSampleRequest(true));
        AssertPdf(bytes);
        var output = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "Purchasing.Api", "output", "fiyat-arastirma-sample-multi-firm.pdf"));
        File.WriteAllBytes(output, bytes);
    }

    [Fact]
    public void FiyatArastirmaPdf_PerSupplierCopy_HasMorePagesThanCombined()
    {
        var combinedReq = BuildSampleRequest(true);
        combinedReq.EconomicOfferPerSupplierCopy = false;
        var perCopyReq = BuildSampleRequest(true);
        perCopyReq.EconomicOfferPerSupplierCopy = true;

        Assert.True(MukayeseExportCommon.EnumerateSelectedSupplierTotals(perCopyReq).Count > 1);

        var combinedBytes = GeneratePdf(combinedReq);
        var perCopyBytes = GeneratePdf(perCopyReq);
        AssertPdf(combinedBytes);
        AssertPdf(perCopyBytes);

        int combinedPages = CountPdfPages(combinedBytes);
        int perCopyPages = CountPdfPages(perCopyBytes);
        Assert.True(perCopyPages > combinedPages,
            $"Per-supplier pages ({perCopyPages}) should exceed combined ({combinedPages}).");

        var output = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "Purchasing.Api", "output", "fiyat-arastirma-sample-per-supplier.pdf"));
        File.WriteAllBytes(output, perCopyBytes);
    }

    [Fact]
    public void EnumerateAllSupplierTotals_OrdersByTotalAmount()
    {
        var rows = MukayeseExportCommon.EnumerateAllSupplierTotals(BuildSampleRequest(false));
        Assert.Equal(3, rows.Count);
        Assert.Equal("XYZ Bilişim San. - C-003", rows[0].SupplierDisplay);
    }

    static byte[] GeneratePdf(ExportRequest request)
    {
        using var ms = new MemoryStream();
        MukayesePdfBuilder.Write(request, ms);
        return ms.ToArray();
    }

    static int CountPdfPages(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        var doc = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        return doc.PageCount;
    }

    static void AssertPdf(byte[] bytes)
    {
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 500);
        Assert.Equal(0x25, bytes[0]);
        Assert.Equal(0x50, bytes[1]);
        Assert.Equal(0x44, bytes[2]);
        Assert.Equal(0x46, bytes[3]);
    }
}
