using Purchasing.Api.Models;
using Purchasing.Api.Services;

namespace Purchasing.Api.Examples;

/// <summary>
/// CSP flow’da form/grid’den gelen veriyi taklit eden örnek. Projeye bağlı değilsiniz:
/// bu sınıfı, modelleri ve <see cref="SiparisPdfBuilder"/>’ı kendi çözümünüze kopyalayabilirsiniz.
/// </summary>
public static class SiparisPdfSample
{
    /// <summary>1×1 şeffaf PNG — gerçek logonun base64’ünü flow’dan doldurun.</summary>
    public const string TinyPlaceholderLogoBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    /// <summary>
    /// Ekran görüntüsündeki sipariş formuna benzeyen örnek talep (tarih sabit: 19.04.2026).
    /// Flow’da: aynı property’leri grid / alan okumalarıyla doldurursunuz.
    /// </summary>
    public static SiparisExportRequest CreateSimulatedCspRequest()
    {
        return new SiparisExportRequest
        {
            SiparisNo = "SIP.19042026.0034",
            DocumentDate = new DateTime(2026, 4, 19),
            TeklifNo = "TKF.13042026.0032",
            LogoBase64 = "data:image/png;base64," + TinyPlaceholderLogoBase64,
            Firma = new SiparisFirma
            {
                Kod = "TF1002",
                Ad = "Firma ABC Yazılım Danışmanlık Tic. A.Ş.",
                Yetkili = "Firma 2 User 1 · mbaran@bimser.com",
            },
            Lines = new List<SiparisLineItem>
            {
                new()
                {
                    Kod = "01.01-DM-0001",
                    Tanim = "Çalışma Masası",
                    Miktar = 4,
                    Birim = "Adet",
                    BirimFiyat = 17851.30,
                    ParaBirimi = "TRY",
                    SatirToplam = 71405.20,
                    TeslimTarihi = "2026-04-13",
                    SatirAciklamasi = "Ahşap, 160×80 cm; ofis demirbaşı.",
                },
                new()
                {
                    Kod = "MLZ000001",
                    Tanim = "Mutfak Masası",
                    Miktar = 2,
                    Birim = "Adet",
                    BirimFiyat = 12500,
                    ParaBirimi = "TRY",
                    SatirToplam = 25000,
                    TeslimTarihi = "2026-04-13",
                    SatirAciklamasi = "Metal, 240×110 cm.",
                },
            },
            GenelAciklama =
                "Bu metin formdaki genel açıklama alanından gelir. CSP flow fonksiyonunuzda " +
                "ilgili grid hücresini / kontrol değerini buraya map edin.",
            SabitMetin =
                "Bu belge örnek amaçlıdır. Gerçek kullanımda yasal dayanak ve bildirim metni parametre veya şablon ile doldurulur.",
        };
    }

    /// <summary>
    /// Flow içinde örnek kullanım:
    /// <code>
    /// GlobalFontSettings.FontResolver = new PdfFontResolver(); // bir kez (Program.cs benzeri)
    /// var pdfBytes = SiparisPdfBuilder.ToByteArray(SiparisPdfSample.CreateSimulatedCspRequest());
    /// // pdfBytes → ek, dosya, API yanıtı vb.
    /// </code>
    /// </summary>
    public static byte[] GenerateSamplePdfBytes() => SiparisPdfBuilder.ToByteArray(CreateSimulatedCspRequest());
}
