namespace Purchasing.Api.Models;

/// <summary>CSP flow / form grid verisinin PDF’e taşınması için DTO. Sıra numarası PDF tarafında 1…n üretilir.</summary>
public sealed class SiparisExportRequest
{
    public string SiparisNo { get; set; } = string.Empty;

    /// <summary>PDF üst bilgi tarihi; null ise üretim anı (ör. DateTime.Today) kullanılır.</summary>
    public DateTime? DocumentDate { get; set; }

    public string? TeklifNo { get; set; }

    /// <summary>Genel açıklama (formun alt metin alanı).</summary>
    public string? GenelAciklama { get; set; }

    /// <summary>
    /// Bildirim, yasal dayanak, imza şerhi vb. sabit metin; flow/şablon parametresi ile doldurulur.
    /// </summary>
    public string? SabitMetin { get; set; }

    /// <summary>PNG/JPEG base64; isteğe bağlı <c>data:image/png;base64,</c> öneki ile.</summary>
    public string? LogoBase64 { get; set; }

    public SiparisFirma Firma { get; set; } = new();

    public List<SiparisLineItem> Lines { get; set; } = new();
}

public sealed class SiparisFirma
{
    public string? Kod { get; set; }
    public string? Ad { get; set; }

    /// <summary>Yetkili adı; e-posta / telefon tek metinde birleştirilebilir.</summary>
    public string? Yetkili { get; set; }
}

public sealed class SiparisLineItem
{
    /// <summary>Stok / malzeme kodu.</summary>
    public string? Kod { get; set; }

    public string? Tanim { get; set; }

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

    /// <summary>ISO veya parse edilebilir tarih metni.</summary>
    public string? TeslimTarihi { get; set; }

    public string? SatirAciklamasi { get; set; }
}
