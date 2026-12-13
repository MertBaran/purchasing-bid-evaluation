using System.Text.Json.Serialization;
using System.Collections.Generic;

namespace Purchasing.Api.Models;

public class ExportRequest
{
    [JsonPropertyName("currency")]
    public string Currency { get; set; } = string.Empty;

    [JsonPropertyName("currencySymbol")]
    public string CurrencySymbol { get; set; } = string.Empty;

    /// <summary>
    /// TRY dışı para biriminde: kullanılan kur ve tarih (örn. istemci üretir).
    /// Boşsa çıktıda kur satırı yok.
    /// </summary>
    [JsonPropertyName("currencyExchangeRateNote")]
    public string? CurrencyExchangeRateNote { get; set; }

    [JsonPropertyName("items")]
    public List<ExportItem> Items { get; set; } = new();

    [JsonPropertyName("totals")]
    public List<double> Totals { get; set; } = new();

    [JsonPropertyName("minTotal")]
    public double MinTotal { get; set; }

    [JsonPropertyName("maxTotal")]
    public double MaxTotal { get; set; }

    [JsonPropertyName("selectedTotal")]
    public double? SelectedTotal { get; set; }

    /// <summary>PDF üst sağ: teklif grup numarası (örn. TG-2026-001).</summary>
    [JsonPropertyName("teklifGrupNo")]
    public string? TeklifGrupNo { get; set; }

    /// <summary>PDF üst sağ tarih; ISO yyyy-MM-dd veya boş (sunucu bugünü kullanılır).</summary>
    [JsonPropertyName("documentDate")]
    public string? DocumentDate { get; set; }

    /// <summary>Karar özeti PDF sonunda; boşsa yer tutucu metin kullanılır.</summary>
    [JsonPropertyName("kararSonucu")]
    public string? KararSonucu { get; set; }

    /// <summary>İstemci/geriye uyumluluk alanı; export doğrulamasında kullanılmaz.</summary>
    [JsonPropertyName("capAlinacakSumAtTalep")]
    public bool? CapAlinacakSumAtTalep { get; set; }

    /// <summary>Form lookup `luKikMaddesi` — kalem bazlı değil.</summary>
    [JsonPropertyName("kikMaddesi")]
    public string? KikMaddesi { get; set; }

    /// <summary>Form `docNo` — Değerlendirme Belge No.</summary>
    [JsonPropertyName("degerlendirmeBelgeNo")]
    public string? DegerlendirmeBelgeNo { get; set; }

    /// <summary>PDF sol üst logo (data URL veya ham base64).</summary>
    [JsonPropertyName("logoBase64")]
    public string? LogoBase64 { get; set; }

    /// <summary>Logo kaynağı URL — sunucuda <see cref="LogoBase64"/> üretilir.</summary>
    [JsonPropertyName("logoImageUrl")]
    public string? LogoImageUrl { get; set; }

    /// <summary>
    /// true: seçili her firma için tam form kopyası (tek PDF, ardışık).
    /// false/null: mevcut davranış — tek formda birleşik ekonomik tablo.
    /// </summary>
    [JsonPropertyName("economicOfferPerSupplierCopy")]
    public bool? EconomicOfferPerSupplierCopy { get; set; }

    /// <summary>ONAY BELGESİ — idarenin adı.</summary>
    [JsonPropertyName("usrFirmaAdi")]
    public string? UsrFirmaAdi { get; set; }

    /// <summary>ONAY BELGESİ — genel müdür adı.</summary>
    [JsonPropertyName("genelMudurAdi")]
    public string? GenelMudurAdi { get; set; }

    /// <summary>ONAY BELGESİ — alım görevlisi ad soyad.</summary>
    [JsonPropertyName("alimGorevlisiAdSoyad")]
    public string? AlimGorevlisiAdSoyad { get; set; }

    /// <summary>ONAY BELGESİ — alım görevlisi unvan.</summary>
    [JsonPropertyName("alimGorevlisiUnvan")]
    public string? AlimGorevlisiUnvan { get; set; }

    /// <summary>ONAY BELGESİ — form <c>tboxIsinAdi</c>.</summary>
    [JsonPropertyName("isinAdi")]
    public string? IsinAdi { get; set; }

    /// <summary>ONAY BELGESİ — form <c>nboxYaklasikMaliyet</c>.</summary>
    [JsonPropertyName("yaklasikMaliyet")]
    public double? YaklasikMaliyet { get; set; }

    /// <summary>ONAY BELGESİ — form <c>nboxKullanilabilirOdenekTutari</c>.</summary>
    [JsonPropertyName("kullanilabilirOdenekTutari")]
    public double? KullanilabilirOdenekTutari { get; set; }

    /// <summary>ONAY BELGESİ — form <c>tboxButceTertibi</c>.</summary>
    [JsonPropertyName("butceTertibi")]
    public string? ButceTertibi { get; set; }

    /// <summary>ONAY BELGESİ — form <c>rdlAvansVerilecekmi</c> (<c>YES</c>/<c>NO</c>).</summary>
    [JsonPropertyName("avansVerilecekMi")]
    public string? AvansVerilecekMi { get; set; }

    /// <summary>ONAY BELGESİ — form <c>tboxIhaleAlimTuru</c>.</summary>
    [JsonPropertyName("ihaleVeyaAlimTuru")]
    public string? IhaleVeyaAlimTuru { get; set; }

    /// <summary>ONAY BELGESİ — form <c>rdlFiyatFarkiOdenecekMi</c> (<c>YES</c>/<c>NO</c>).</summary>
    [JsonPropertyName("fiyatFarkiOdenecekMi")]
    public string? FiyatFarkiOdenecekMi { get; set; }

    /// <summary>ONAY BELGESİ — form <c>tboxDayanak</c>.</summary>
    [JsonPropertyName("fiyatFarkiDayanak")]
    public string? FiyatFarkiDayanak { get; set; }

    /// <summary>GÖREVLENDİRME BELGESİ — form <c>tboxAsilGorevli</c>.</summary>
    [JsonPropertyName("asilGorevli")]
    public string? AsilGorevli { get; set; }

    /// <summary>GÖREVLENDİRME BELGESİ — form <c>tboxYedekGorevli</c>.</summary>
    [JsonPropertyName("yedekGorevli")]
    public string? YedekGorevli { get; set; }

    /// <summary>ONAY BELGESİ — DİĞER AÇIKLAMALAR; form <c>txtMukayeseAciklama</c>.</summary>
    [JsonPropertyName("mukayeseAciklama")]
    public string? MukayeseAciklama { get; set; }
}

public class ExportItem
{
    [JsonPropertyName("material")]
    public string Material { get; set; } = string.Empty;

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public double Quantity { get; set; }

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyName("itemId")]
    public int ItemId { get; set; }

    [JsonPropertyName("selectedSupplierId")]
    public int? SelectedSupplierId { get; set; }

    /// <summary>
    /// Birden fazla firma seçimi: her kayıt için alınacak miktar.
    /// Gönderilmez veya boşsa <see cref="SelectedSupplierId"/> tek seçim mantığında kullanılır.
    /// </summary>
    [JsonPropertyName("supplierAllocations")]
    public List<SupplierAllocation>? SupplierAllocations { get; set; }

    [JsonPropertyName("requestTerminDate")]
    public string? RequestTerminDate { get; set; }

    [JsonPropertyName("vatRate")]
    public string? VatRate { get; set; }

    [JsonPropertyName("quotes")]
    public List<ExportQuote> Quotes { get; set; } = new();

    /// <summary>Request numbers (PDF “Talep No(lar):” line).</summary>
    [JsonPropertyName("requestNumbers")]
    public string? RequestNumbers { get; set; }

    /// <summary>Multiple request numbers (preferred; joined with comma).</summary>
    [JsonPropertyName("requestNumbersList")]
    public List<string>? RequestNumbersList { get; set; }

    /// <summary>Selection justification; empty → PDF placeholder.</summary>
    [JsonPropertyName("justification")]
    public string? Justification { get; set; }

    [JsonPropertyName("itemType")]
    public string? ItemType { get; set; }

    [JsonPropertyName("mainGroup")]
    public string? MainGroup { get; set; }

    [JsonPropertyName("subGroup")]
    public string? SubGroup { get; set; }

    [JsonPropertyName("brand")]
    public string? Brand { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    /// <summary>Örn. 22/a, 22/b — raw text.</summary>
    [JsonPropertyName("kikArticle")]
    public string? KikArticle { get; set; }

    /// <summary>Malzeme teknik tanım — ONAY BELGESİ iş adı.</summary>
    [JsonPropertyName("technicalDesc")]
    public string? TechnicalDesc { get; set; }

    /// <summary>Tahmini fiyat — ONAY BELGESİ yaklaşık maliyet.</summary>
    [JsonPropertyName("estimatedPrice")]
    public double? EstimatedPrice { get; set; }
}

public class SupplierAllocation
{
    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("alinacakMiktar")]
    public double AlinacakMiktar { get; set; }
}

public class ExportQuote
{
    [JsonPropertyName("supplierId")]
    public int SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string SupplierName { get; set; } = string.Empty;

    [JsonPropertyName("teklifMiktari")]
    public double TeklifMiktari { get; set; }

    [JsonPropertyName("unitPrice")]
    public double UnitPrice { get; set; }

    [JsonPropertyName("total")]
    public double Total { get; set; }

    [JsonPropertyName("isMin")]
    public bool IsMin { get; set; }

    [JsonPropertyName("isMax")]
    public bool IsMax { get; set; }

    [JsonPropertyName("quoteTerminDate")]
    public string? QuoteTerminDate { get; set; }

    [JsonPropertyName("lineTotalAdjusted")]
    public double LineTotalAdjusted { get; set; }

    /// <summary>JSON’da yoksa null; PDF’de null ise teklif miktarı gösterilir.</summary>
    [JsonPropertyName("alinacakMiktar")]
    public double? AlinacakMiktar { get; set; }

    [JsonPropertyName("cariKodu")]
    public string? CariKodu { get; set; }

    [JsonPropertyName("teklifTalepNo")]
    public string? TeklifTalepNo { get; set; }

    /// <summary>Firmaya uygulanan iskonto yüzdesi (örn. 5); çıktıda % yalnızca kolon başlığında.</summary>
    [JsonPropertyName("iskontoOrani")]
    public double? IskontoOrani { get; set; }
}
