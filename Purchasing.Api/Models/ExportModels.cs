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
