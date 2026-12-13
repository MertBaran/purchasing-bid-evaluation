using Purchasing.Api.Models;
using Purchasing.Api.Services;

namespace Purchasing.Api.Examples;

/// <summary>Ekran görüntüsündeki fatura formuna benzeyen örnek talep (5 kalem, 3 vade).</summary>
public static class FaturaPdfSample
{
    public const string TinyPlaceholderLogoBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    public static FaturaExportRequest CreateSimulatedCspRequest()
    {
        return new FaturaExportRequest
        {
            FaturaBelgeNo = "FTR.24062026.0014",
            DocumentDate = new DateTime(2026, 6, 24),
            FaturaNo = "FTR12301",
            FisNo = "FIS-2026-0042",
            IrsaliyeNo = "IRS-77821",
            FaturaTarihi = "2026-06-15",
            FisTarihi = "2026-06-16",
            IrsaliyeTarihi = "2026-06-17",
            SiparisNo = "SIP-24062026-0013",
            TeklifGrupNo = "TGR-23062026-0116",
            TeklifNo = "TKF-23062026-0088",
            ParaBirimi = "TRY",
            LogoBase64 = "data:image/png;base64," + TinyPlaceholderLogoBase64,
            Firma = new FaturaFirma
            {
                Kod = "FRM-001",
                Ad = "Örnek Tedarik Ltd. Şti.",
                YetkiliAdSoyad = "Deniz Yılmaz",
                YetkiliEmail = "deniz@example.com",
            },
            Lines = new List<FaturaLineItem>
            {
                new()
                {
                    Kod = "01.01-DM-0001",
                    Tanim = "Çalışma Masası",
                    TeknikTanim = "Ahşap, 160×80 cm",
                    Marka = "İstikbal",
                    Model = "Latitude 5440",
                    Miktar = 3,
                    Birim = "Adet",
                    BirimFiyat = 1100,
                    ParaBirimi = "TRY",
                    KdvYuzde = 20,
                    IskontoYuzde = 10,
                    SatirToplam = 3300,
                    TeslimTarihi = "2026-06-26T10:00:00+03:00",
                    SatirAciklamasi = SampleText.OfLength(200),
                },
                new()
                {
                    Kod = "03.01-DM-0001",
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
                    SatirAciklamasi = SampleText.OfLength(350),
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
                    SatirAciklamasi = SampleText.OfLength(350),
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
                    SatirAciklamasi = SampleText.OfLength(200),
                },
            },
            OdemeTakvimi = new List<FaturaOdemeTakvimiItem>
            {
                new() { SiraNo = 1, OdemeTarihi = "2026-06-26T05:46:00+03:00", Tutar = 3000, Aciklama = "Peşinat" },
                new() { SiraNo = 2, OdemeTarihi = "2026-07-26T12:00:00+03:00", Tutar = 10550, Aciklama = "Ara ödeme" },
                new() { SiraNo = 3, OdemeTarihi = "2026-08-26T12:00:00+03:00", Tutar = 12300, Aciklama = "Bakiye" },
            },
            GenelAciklama = "merhaba açıklama",
        };
    }

    public static byte[] GenerateSamplePdfBytes() => FaturaPdfBuilder.ToByteArray(CreateSimulatedCspRequest());
}
