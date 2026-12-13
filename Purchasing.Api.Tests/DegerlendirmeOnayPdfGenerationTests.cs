using Purchasing.Api.Models;
using Purchasing.Api.Services;
using PdfSharp.Pdf.IO;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class DegerlendirmeOnayPdfGenerationTests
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
            AlimGorevlisiUnvan = "İşletmeler Müdürü",
            Items = new List<ExportItem>
            {
                new ExportItem
                {
                    Material = "Dizüstü Bilgisayar",
                    TechnicalDesc = "i7 / 16GB",
                    Code = "IT-HW-LAP-001",
                    Quantity = 2,
                    Unit = "Adet",
                    SelectedSupplierId = 1,
                    EstimatedPrice = 60000,
                    Justification = "Fiyat uygun.",
                    Quotes = new List<ExportQuote>
                    {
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
                    },
                },
                new ExportItem
                {
                    Material = "Yazıcı",
                    TechnicalDesc = "Lazer A4",
                    Code = "IT-HW-PRN-010",
                    Quantity = 1,
                    Unit = "Adet",
                    SelectedSupplierId = multiFirm ? 2 : 1,
                    EstimatedPrice = 8500,
                    Justification = "Servis avantajı.",
                    Quotes = new List<ExportQuote>
                    {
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
                    },
                },
            },
        };

        if (multiFirm)
        {
            request.Items[0].SupplierAllocations = new List<SupplierAllocation>
            {
                new SupplierAllocation { SupplierId = 1, AlinacakMiktar = 2 },
            };
            request.Items[1].SelectedSupplierId = 2;
        }

        request.SelectedTotal = MukayeseExportCommon.SumSelected(request);
        return request;
    }

    [Fact]
    public void DegerlendirmeOnayPdf_ProducesValidPdf()
    {
        var bytes = GeneratePdf(BuildSampleRequest(false));
        AssertPdf(bytes);
        var output = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "Purchasing.Api", "output", "degerlendirme-onay-sample.pdf"));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllBytes(output, bytes);
    }

    [Fact]
    public void DegerlendirmeOnayPdf_TwoSelectedFirms_HasAtLeastTwoPages()
    {
        var request = BuildSampleRequest(true);
        Assert.True(MukayeseExportCommon.EnumerateSelectedSupplierTotals(request).Count >= 2);

        var bytes = GeneratePdf(request);
        AssertPdf(bytes);
        int pages = CountPdfPages(bytes);
        Assert.True(pages >= 2, $"Expected >= 2 pages for 2 firms, got {pages}.");

        var output = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "Purchasing.Api", "output", "degerlendirme-onay-sample-multi.pdf"));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllBytes(output, bytes);
    }

    [Fact]
    public void FormatOnayBelgesiSayisi_SingleFirm_UsesDocNoOnly()
    {
        Assert.Equal("DEG.04082026.0007",
            MukayeseExportCommon.FormatOnayBelgesiSayisi("DEG.04082026.0007", 1, 1));
    }

    [Fact]
    public void FormatOnayBelgesiSayisi_MultiFirm_AppendsSequence()
    {
        Assert.Equal("DEG.04082026.0007-1",
            MukayeseExportCommon.FormatOnayBelgesiSayisi("DEG.04082026.0007", 1, 2));
        Assert.Equal("DEG.04082026.0007-2",
            MukayeseExportCommon.FormatOnayBelgesiSayisi("DEG.04082026.0007", 2, 2));
    }

    [Fact]
    public void BuildIsinAdiForSupplier_JoinsMaterialAndTechnicalDesc()
    {
        var request = BuildSampleRequest(true);
        var isinAdi = MukayeseExportCommon.BuildIsinAdiForSupplier(request, 1);
        Assert.Contains("Dizüstü Bilgisayar - i7 / 16GB", isinAdi);
        Assert.DoesNotContain("Yazıcı", isinAdi);
    }

    static byte[] GeneratePdf(ExportRequest request)
    {
        using var ms = new MemoryStream();
        DegerlendirmeOnayPdfBuilder.Write(request, ms);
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
        Assert.True(bytes.Length > 100);
        Assert.Equal(0x25, bytes[0]); // %
        Assert.Equal(0x50, bytes[1]); // P
        Assert.Equal(0x44, bytes[2]); // D
        Assert.Equal(0x46, bytes[3]); // F
    }
}
