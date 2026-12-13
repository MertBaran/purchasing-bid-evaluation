using System.Collections.Generic;

namespace Purchasing.Api.Models;

/// <summary>Firma teklif Excel şablonu — CSP TeklifVerme form verisi.</summary>
public sealed class TeklifVermeExportRequest
{
    public string? TeklifNo { get; set; }
    public string? TeklifGrupNo { get; set; }
    public string? Durum { get; set; }
    public string BelgeNo { get; set; } = string.Empty;
    public string? BelgeTarihi { get; set; }
    public string? TeklifGecerlilikTarihi { get; set; }
    public string? SatinAlmaYontemi { get; set; }
    public string? FirmaAdi { get; set; }
    public string? FirmaKodu { get; set; }
    public string? FirmaAdres { get; set; }
    public string? FirmaTelefon { get; set; }
    public string? VergiDairesi { get; set; }
    public string? VergiTcNo { get; set; }
    public string? TeklifVerenAdSoyadUnvan { get; set; }
    public string? FirmaYetkilisi { get; set; }
    public string? TeklifiSunanUnvan { get; set; }
    public bool ShowSeparateTeklifiSunan { get; set; }
    public string? TeklifAlinmaTarihi { get; set; }
    public bool FirmaAdina { get; set; }
    public string? YetkiliEmail { get; set; }
    public string? TeklifiSunanAdSoyad { get; set; }
    public string? TeklifGonderilmeTarihi { get; set; }
    public string? DipToplamParaBirimi { get; set; }

    /// <summary>Form dip toplam (KDV hariç) — kaşeli PDF genel toplam satırı.</summary>
    public double? DipToplamTutar { get; set; }

    /// <summary>TCMB satış: 1 birim yabancı para = kaç TRY. CSP GetExchangeRatesToday ile doldurulur.</summary>
    public List<TeklifVermeExchangeRate> ExchangeRates { get; set; } = new List<TeklifVermeExchangeRate>();

    /// <summary>Kur notu için tarih (örn. 2026-06-12 veya 12.06.2026).</summary>
    public string? KurTarihi { get; set; }

    /// <summary>true → tabloda Teklif Verilen Miktar hücresi düzenlenebilir.</summary>
    public bool AllowEditOfferedQty { get; set; }

    /// <summary>Form altı genel açıklama — Excel'de birkaç satırlık düzenlenebilir alan.</summary>
    public string? GenelAciklama { get; set; }

    public string? KikBend { get; set; }
    /// <summary>Boş teklif isteme formu: Teklif No yok; grup etiketi “Teklif Grup No”.</summary>
    public bool IsBlankTeklifIstemeForm { get; set; }
    public string? KikMaddesi { get; set; }
    public string? LogoBase64 { get; set; }
    public string? LogoImageUrl { get; set; }
    public string? DocTeklifVermeNoText { get; set; }
    public string? UsrFirmaAdi { get; set; }
    public string? GenelMudurAdi { get; set; }

    public List<TeklifVermeLineItem> Lines { get; set; } = new List<TeklifVermeLineItem>();
}

public sealed class TeklifVermeExchangeRate
{
    public string ParaBirimi { get; set; } = string.Empty;

    /// <summary>1 birim <see cref="ParaBirimi"/> = kaç TRY (döviz kuru satış).</summary>
    public double TryKuru { get; set; }
}

public sealed class TeklifVermeLineItem
{
    public string? Tipi { get; set; }
    public string? Kodu { get; set; }
    public string? Tanim { get; set; }
    public string? TeknikTanim { get; set; }
    public string? AnaGrubu { get; set; }
    public string? AltGrubu { get; set; }
    public string? Marka { get; set; }
    public string? Model { get; set; }
    public double? TalepMiktari { get; set; }
    public double? TeklifVerilenMiktar { get; set; }
    public string? Birim { get; set; }
    public double? TeklifVerilenBirimFiyat { get; set; }
    /// <summary>Talep satırındaki tahmini birim fiyat — teklif isteme PDF cetvelinde gösterilir.</summary>
    public double? TahminiFiyat { get; set; }
    public string? ParaBirimi { get; set; }
    public double? KdvOrani { get; set; }
    public double? IskontoYuzde { get; set; }
    public string? IstenenTeslimTarihi { get; set; }
    public string? TeslimTarihi { get; set; }
    public string? Aciklama { get; set; }
    public string? TeklifAciklama { get; set; }
}

/// <summary>Excel Custom Properties + registry kaydı.</summary>
public sealed class TeklifVermeExportMetadata
{
    public string ExportGuid { get; set; } = string.Empty;
    public string BelgeNo { get; set; } = string.Empty;
    public string ExportUtc { get; set; } = string.Empty;
    public int LineCount { get; set; }
    public bool AllowEditOfferedQty { get; set; }
    public int FirstDataRow { get; set; }
    public int LastDataRow { get; set; }
    public string? FileName { get; set; }
}

public sealed class TeklifVermeVerifyCheck
{
    public string Name { get; set; } = string.Empty;
    public bool Ok { get; set; }
    public string? Message { get; set; }
}

public sealed class TeklifVermeVerifyResult
{
    public bool Match { get; set; }
    public string Summary { get; set; } = string.Empty;
    public TeklifVermeExportMetadata? FileMetadata { get; set; }
    public TeklifVermeExportMetadata? LastExportMetadata { get; set; }
    public List<TeklifVermeVerifyCheck> Checks { get; set; } = new List<TeklifVermeVerifyCheck>();
    public TeklifVermeContentValidationResult? ContentValidation { get; set; }
}

public sealed class TeklifVermeContentValidationResult
{
    public bool Ok { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? UserMessage { get; set; }
    public List<TeklifVermeContentIssue> Issues { get; set; } = new List<TeklifVermeContentIssue>();
}

public sealed class TeklifVermeContentIssue
{
    public int Row { get; set; }
    public string? Kodu { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
