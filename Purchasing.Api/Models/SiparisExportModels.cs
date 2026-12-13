namespace Purchasing.Api.Models;

/// <summary>CSP flow / form grid verisinin PDF’e taşınması için DTO. Sıra numarası PDF tarafında 1…n üretilir.</summary>
public sealed class SiparisExportRequest
{
    public string SiparisNo { get; set; } = string.Empty;

    /// <summary>PDF üst bilgi tarihi; null ise üretim anı (ör. DateTime.Today) kullanılır.</summary>
    public DateTime? DocumentDate { get; set; }

    public string? TeklifNo { get; set; }

    /// <summary>Form: <c>tboxTeklifGrupNo</c></summary>
    public string? TeklifGrupNo { get; set; }

    /// <summary>Form genel teslim tarihi: <c>dtTeslimTarihi</c> (ISO offset, örn. <c>2026-06-24T08:00:00+03:00</c>).</summary>
    public string? TeslimTarihi { get; set; }

    /// <summary>Sipariş genel para birimi — grid <c>ParaBirimiTEXT</c> (tüm kalemler aynı).</summary>
    public string? ParaBirimi { get; set; }

    /// <summary>Genel açıklama (formun alt metin alanı).</summary>
    public string? GenelAciklama { get; set; }

    /// <summary>Bildirim / yasal dayanak metni — PDF’te şartlar bölümüne eklenmez; orn-siparis sabit maddeleri kullanılır.</summary>
    public string? SabitMetin { get; set; }

    public string? KikMaddesi { get; set; }
    /// <summary>PDF imza bloğu — kullanıcı firması (<c>VarusrFirmaAdi</c>).</summary>
    public string? UsrFirmaAdi { get; set; }
    public string? GenelMudurAdi { get; set; }

    /// <summary>PNG/JPEG base64; isteğe bağlı <c>data:image/png;base64,</c> öneki ile.</summary>
    public string? LogoBase64 { get; set; }

    public SiparisFirma Firma { get; set; } = new();

    public List<SiparisLineItem> Lines { get; set; } = new();
}

public sealed class SiparisFirma
{
    public string? Kod { get; set; }
    public string? Ad { get; set; }

    /// <summary><c>tboxFirmaAdres</c> veya benzeri.</summary>
    public string? Adres { get; set; }

    public string? VergiDairesi { get; set; }
    public string? VergiNo { get; set; }

    /// <summary><c>tboxFirmaYetkiliAdSoyad</c></summary>
    public string? YetkiliAdSoyad { get; set; }

    /// <summary><c>tboxFirmaYetkilieMail</c></summary>
    public string? YetkiliEmail { get; set; }

    /// <summary>Eski birleşik alan; yeni alanlar boşsa geriye dönük okuma.</summary>
    public string? Yetkili { get; set; }
}

public sealed class SiparisLineItem
{
    /// <summary>Stok / malzeme kodu.</summary>
    public string? Kod { get; set; }

    /// <summary>Grid: <c>MalzemeTanim</c></summary>
    public string? Tanim { get; set; }

    /// <summary>Grid: <c>MalzemeTeknikTanim</c></summary>
    public string? TeknikTanim { get; set; }

    public string? Marka { get; set; }
    public string? Model { get; set; }

    public double? Miktar { get; set; }
    public string? Birim { get; set; }
    public double? BirimFiyat { get; set; }

    /// <summary>Örn. TRY — PDF’te ayrı sütun yok; tutarların yanına sembol/kod eklenir.</summary>
    public string? ParaBirimi { get; set; }

    /// <summary>KDV oranı (yüzde), örn. 20.</summary>
    public double? KdvYuzde { get; set; }

    /// <summary>İskonto oranı (yüzde).</summary>
    public double? IskontoYuzde { get; set; }

    public double? SatirToplam { get; set; }

    /// <summary>Grid satır teslim tarihi: <c>TeslimTarihi</c> (ISO veya parse edilebilir metin).</summary>
    public string? TeslimTarihi { get; set; }

    public string? SatirAciklamasi { get; set; }
}
