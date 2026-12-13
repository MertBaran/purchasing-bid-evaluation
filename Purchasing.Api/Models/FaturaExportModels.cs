using System.Collections.Generic;

namespace Purchasing.Api.Models;

/// <summary>CSP fatura formu / grid verisinin PDF’e taşınması için DTO.</summary>
public sealed class FaturaExportRequest
{
    /// <summary>Form belge no: <c>docFaturaNo</c></summary>
    public string FaturaBelgeNo { get; set; } = string.Empty;

    /// <summary>PDF üst bilgi tarihi; null ise üretim anı kullanılır.</summary>
    public DateTime? DocumentDate { get; set; }

    /// <summary><c>tboxFaturaNo</c> — doluysa PDF’te gösterilir.</summary>
    public string? FaturaNo { get; set; }

    /// <summary><c>tboxFisNo</c></summary>
    public string? FisNo { get; set; }

    /// <summary><c>tboxIrsaliyeNo</c></summary>
    public string? IrsaliyeNo { get; set; }

    /// <summary><c>dtFaturaTarihi</c> — yalnızca tarih (saat yok).</summary>
    public string? FaturaTarihi { get; set; }

    /// <summary><c>dtFisTarihi</c></summary>
    public string? FisTarihi { get; set; }

    /// <summary><c>dtIrsaliyeTarihi</c></summary>
    public string? IrsaliyeTarihi { get; set; }

    public string? SiparisNo { get; set; }
    public string? TeklifGrupNo { get; set; }
    public string? TeklifNo { get; set; }

    /// <summary>Genel para birimi — grid <c>ParaBirimiTEXT</c>.</summary>
    public string? ParaBirimi { get; set; }

    /// <summary><c>txtEkAciklama</c></summary>
    public string? GenelAciklama { get; set; }

    public string? LogoBase64 { get; set; }

    public FaturaFirma Firma { get; set; } = new();

    public List<FaturaLineItem> Lines { get; set; } = new();

    public List<FaturaOdemeTakvimiItem> OdemeTakvimi { get; set; } = new();
}

public sealed class FaturaFirma
{
    public string? Kod { get; set; }
    public string? Ad { get; set; }

    /// <summary><c>tboxFirmaYetkiliAdSoyad</c></summary>
    public string? YetkiliAdSoyad { get; set; }

    /// <summary><c>tboxFirmaYetkilieMail</c></summary>
    public string? YetkiliEmail { get; set; }

    /// <summary>Eski birleşik alan; yeni alanlar boşsa geriye dönük okuma.</summary>
    public string? Yetkili { get; set; }
}

/// <summary><c>dgFaturaDetaylari</c> — sipariş grid ile aynı hücre adları; açıklama <c>FaturaAciklama</c>.</summary>
public sealed class FaturaLineItem
{
    public string? Kod { get; set; }
    public string? Tanim { get; set; }
    public string? TeknikTanim { get; set; }
    public string? Marka { get; set; }
    public string? Model { get; set; }
    public double? Miktar { get; set; }
    public string? Birim { get; set; }
    public double? BirimFiyat { get; set; }
    public string? ParaBirimi { get; set; }
    public double? KdvYuzde { get; set; }
    public double? IskontoYuzde { get; set; }
    public double? SatirToplam { get; set; }
    public string? TeslimTarihi { get; set; }
    public string? SatirAciklamasi { get; set; }
}

/// <summary><c>dgOdemeTakvimi</c> satırı.</summary>
public sealed class FaturaOdemeTakvimiItem
{
    public int? SiraNo { get; set; }
    public string? OdemeTarihi { get; set; }
    public double? Tutar { get; set; }
    public string? Aciklama { get; set; }
}
