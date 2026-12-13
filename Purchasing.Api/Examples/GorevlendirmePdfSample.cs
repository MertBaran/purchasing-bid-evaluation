using Purchasing.Api.Models;
using Purchasing.Api.Services;

namespace Purchasing.Api.Examples;

/// <summary>GÖREVLENDİRİLEN PERSONEL BİLGİLERİ PDF örneği.</summary>
public static class GorevlendirmePdfSample
{
    public static byte[] GenerateSamplePdfBytes()
    {
        var request = new ExportRequest
        {
            TeklifGrupNo = "TG-2026-047",
            AsilGorevli = "Mehmet YILMAZ",
            YedekGorevli = "Ayşe DEMİR, Ali KAYA, Fatma ÖZTÜRK",
            Items = new List<ExportItem>
            {
                new ExportItem
                {
                    Material = "Yazıcı Kartuşu HP 305XL",
                    Code = "MLZ-00123",
                    Quantity = 10,
                    Unit = "Adet",
                    RequestNumbersList = new List<string> { "TAL-2026-0312" },
                },
                new ExportItem
                {
                    Material = "A4 Fotokopi Kağıdı 80gr",
                    Code = "MLZ-00456",
                    Quantity = 50,
                    Unit = "Paket",
                    RequestNumbersList = new List<string> { "TAL-2026-0312", "TAL-2026-0318" },
                },
                new ExportItem
                {
                    Material = "USB Flash Bellek 64GB",
                    Code = "MLZ-00789",
                    Quantity = 5,
                    Unit = "Adet",
                    RequestNumbersList = new List<string> { "TAL-2026-0318" },
                },
            },
        };

        return GorevlendirmePdfBuilder.ToByteArray(request);
    }
}
