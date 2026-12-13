using Purchasing.Api.Models;
using Purchasing.Api.Services;

namespace Purchasing.Api.Examples;

/// <summary>Sipariş formu / grid simülasyonu (5 kalem).</summary>
public static class SiparisPdfSample
{
    public const string TinyPlaceholderLogoBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    public static SiparisExportRequest CreateSimulatedCspRequest()
    {
        return new SiparisExportRequest
        {
            SiparisNo = "SIP.26.00013",
            DocumentDate = new DateTime(2026, 6, 24),
            TeklifNo = "TKF.26.00088",
            TeklifGrupNo = "TGR.26.00116",
            TeslimTarihi = "2026-07-15T08:00:00+03:00",
            ParaBirimi = "TRY",
            KikMaddesi = "22(d) bendi",
            UsrFirmaAdi = "Örnek Kurum A.Ş.",
            GenelMudurAdi = "Ayşe Demir",
            LogoBase64 = "data:image/png;base64," + TinyPlaceholderLogoBase64,
            Firma = new SiparisFirma
            {
                Kod = "FRM-001",
                Ad = "Örnek Tedarik Ltd. Şti.",
                Adres = "Örnek Mah. Demo Sk. No:1 İstanbul",
                VergiDairesi = "Örnek",
                VergiNo = "1234567890",
                YetkiliAdSoyad = "Deniz Yılmaz",
                YetkiliEmail = "deniz@example.com",
            },
            Lines = new List<SiparisLineItem>
            {
                new()
                {
                    Kod = "150.01.01.07.0004",
                    Tanim = "Çalışma Masası",
                    TeknikTanim = "Ahşap, 160×80 cm; ofis demirbaşı.",
                    Marka = "İstikbal",
                    Model = "OfficePro",
                    Miktar = 4,
                    Birim = "Adet",
                    BirimFiyat = 4125,
                    ParaBirimi = "TRY",
                    KdvYuzde = 20,
                    IskontoYuzde = 1,
                    SatirToplam = 16500,
                    TeslimTarihi = "2026-07-03T10:00:00+03:00",
                    SatirAciklamasi = SampleText.OfLength(350),
                },
                new()
                {
                    Kod = "150.01.01.07.0004.01.EXTRA",
                    Tanim = "Fotokopi Makinesi",
                    TeknikTanim = "A3, renkli",
                    Marka = "Canon",
                    Model = "iR 2425",
                    Miktar = 2,
                    Birim = "Adet",
                    BirimFiyat = 8500,
                    ParaBirimi = "TRY",
                    KdvYuzde = 20,
                    IskontoYuzde = 4,
                    SatirToplam = 17000,
                    TeslimTarihi = "2026-07-03T14:30:00+03:00",
                    SatirAciklamasi = SampleText.OfLength(200),
                },
                new()
                {
                    Kod = "05.02-KG-0012",
                    Tanim = "Toner Kartuş",
                    TeknikTanim = "Siyah, orijinal",
                    Marka = "HP",
                    Model = "CF410A",
                    Miktar = 5,
                    Birim = "Adet",
                    BirimFiyat = 120,
                    ParaBirimi = "TRY",
                    KdvYuzde = 20,
                    IskontoYuzde = 0,
                    SatirToplam = 600,
                    TeslimTarihi = "2026-06-28",
                    SatirAciklamasi = "Stoktan — kısa not",
                },
                new()
                {
                    Kod = "07.01-DM-0003",
                    Tanim = "Sunucu Kabini",
                    TeknikTanim = "42U, soğutmalı",
                    Marka = "APC",
                    Model = "NetShelter SX",
                    Miktar = 1,
                    Birim = "Adet",
                    BirimFiyat = 4500,
                    ParaBirimi = "TRY",
                    KdvYuzde = 20,
                    IskontoYuzde = 2,
                    SatirToplam = 4500,
                    TeslimTarihi = "2026-07-15T09:00:00+03:00",
                    SatirAciklamasi = SampleText.OfLength(200),
                },
                new()
                {
                    Kod = "09.04-SR-0020",
                    Tanim = "Ethernet Kablosu",
                    TeknikTanim = "Cat6, 3 m",
                    Marka = "Linksys",
                    Model = "L6-3M",
                    Miktar = 10,
                    Birim = "Adet",
                    BirimFiyat = 45,
                    ParaBirimi = "TRY",
                    KdvYuzde = 20,
                    IskontoYuzde = 5,
                    SatirToplam = 450,
                    TeslimTarihi = "2026-06-24",
                    SatirAciklamasi = SampleText.OfLength(350),
                },
            },
        };
    }

    public static byte[] GenerateSamplePdfBytes() => SiparisPdfBuilder.ToByteArray(CreateSimulatedCspRequest());
}
