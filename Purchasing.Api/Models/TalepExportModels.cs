namespace Purchasing.Api.Models;

/// <summary>Satın alma talebi — CSP grid ve üst alanların PDF çıktısı.</summary>
public sealed class TalepExportRequest
{
    public string TalepNo { get; set; } = string.Empty;
    /// <summary>ISO (<c>yyyy-MM-dd</c>) veya tr-TR tarih metni; PDF üst bilgide dd.MM.yyyy.</summary>
    public string? DocumentDate { get; set; }
    public string Durum { get; set; }
    public string AdSoyad { get; set; }
    public string Pozisyon { get; set; }
    /// <summary>PDF onay bloğu — form <c>usrUnvan</c> (talep yapanın unvanı).</summary>
    public string Unvan { get; set; }
    public string Sirket { get; set; }
    public string Birim { get; set; }
    public string Departman { get; set; }
    public string IstenenTeslimTarihi { get; set; }
    public string AlimTipi { get; set; }
    public string TeslimAmbari { get; set; }
    public string AlimTuru { get; set; }
    public string? TalepOnceligi { get; set; }
    public bool? SartnameGerekli { get; set; }
    public string? TalepNedeni { get; set; }
    public string? KikMaddesi { get; set; }
    /// <summary>PDF onay bloğu — form <c>tboxDepManagerFullName</c> (doluysa sağ kolon).</summary>
    public string? DepManagerFullName { get; set; }
    /// <summary>PDF onay bloğu — form <c>tboxDepManagerProfession</c> (yönetici unvanı).</summary>
    public string? DepManagerProfession { get; set; }
    /// <summary>PDF onay bloğu — form <c>txtGenelMudurAdi</c>.</summary>
    public string? GenelMudurAdi { get; set; }
    // public string? IsinAdi { get; set; }  // Gelecekte form alanı eklendiğinde kullanılacak
    public string? SabitMetin { get; set; }
    public string? LogoBase64 { get; set; }
    public List<TalepLineItem> Lines { get; set; } = new();
}

public sealed class TalepLineItem
{
    public string? Tipi { get; set; }
    public string? Kodu { get; set; }
    public string? Tanimi { get; set; }
    public string? TeknikTanim { get; set; }
    public string? Marka { get; set; }
    public string? Model { get; set; }

    /// <summary>Opsiyonel — hiçbir satırda dolu değilse PDF kolonu çıkmaz.</summary>
    public string? BarkodNo { get; set; }

    public string? AnaGrubu { get; set; }
    public string? AltGrubu { get; set; }
    public double? TalepMiktari { get; set; }
    public string? Birim { get; set; }

    /// <summary>Opsiyonel — hiçbir satırda dolu değilse PDF kolonu çıkmaz.</summary>
    public double? StokMiktari { get; set; }

    /// <summary>Opsiyonel — hiçbir satırda dolu değilse PDF kolonu çıkmaz.</summary>
    public double? SonSatinalmaMiktari { get; set; }

    /// <summary>Opsiyonel — hiçbir satırda dolu değilse PDF kolonu çıkmaz.</summary>
    public double? TahminiFiyat { get; set; }

    /// <summary>Tahmini fiyat ile birlikte kullanılır; PDF’de ayrı kolon (fiyat kolonu görünürse para birimi de görünür).</summary>
    public string? ParaBirimi { get; set; }

    /// <summary>Opsiyonel — hiçbir satırda dolu değilse PDF kolonu çıkmaz.</summary>
    public double? KdvYuzde { get; set; }
    public string? TeslimAmbari { get; set; }
    public string? Aciklama { get; set; }

    /// <summary>Opsiyonel — hiçbir satırda dolu değilse PDF kolonu çıkmaz.</summary>
    public string? SatinalmaSorumlusu { get; set; }
}