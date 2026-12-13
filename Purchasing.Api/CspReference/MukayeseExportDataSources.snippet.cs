// BC_SatinAlma_Teklif projesine kopyalayın — örn. DTO/MukayeseExportDataSources.cs
// DataSourceApi.GetData<TDto,TRequest> için manuel DTO/Request sınıfları (Studio üretmez).
// Alan adları form DataSource SQL alias'ları ile aynı olmalı.
//
// namespace BC_SatinAlma_Teklif.DTO;

using System;

namespace BC_SatinAlma_Teklif.DTO
{
    // ─── Request modelleri ───

    public sealed class GetMukayeseFirmalarByTeklifGrupNoRequest
    {
        public string prmTeklifGrupNo { get; set; } = "";
    }

    public sealed class GetMukayeseQuotesByTeklifGrupNoRequest
    {
        public string prmTeklifGrupNo { get; set; } = "";
    }

    /// <summary><c>GetExchangeRatesToday</c> — opsiyonel <c>prmTeklifGrupNo</c></summary>
    public sealed class GetExchangeRatesTodayRequest
    {
        public string prmTeklifGrupNo { get; set; } = "";
    }

    /// <summary>Parametresiz — <c>getTeklifDegerlendirmeKalemParcalama</c></summary>
    public sealed class GetTeklifDegerlendirmeKalemParcalamaRequest
    {
    }

    // ─── Result satırları (DataSource result) ───

    /// <summary>GetMukayeseFirmalarByTeklifGrupNo</summary>
    public sealed class MukayeseFirmaDTO
    {
        public long ProcessId { get; set; }
        public long FormId { get; set; }
        public long DocumentId { get; set; }
        public string TeklifGrupNo { get; set; } = "";
        public long FirmaRowId { get; set; }
        public int SupplierId { get; set; }
        public string SupplierUniqueId { get; set; } = "";
        public string SupplierCode { get; set; } = "";
        public string SupplierName { get; set; } = "";
        public long? CariDocumentId { get; set; }
        public string? VergiVeyaTCNo { get; set; }
        public string? YetkiliAdSoyad { get; set; }
        public string? YetkilieMail { get; set; }
    }

    /// <summary>GetMukayeseQuotesByTeklifGrupNo</summary>
    public sealed class MukayeseQuoteDTO
    {
        public long ProcessId { get; set; }
        public long RequestId { get; set; }
        public long FormId { get; set; }
        public long DocumentId { get; set; }
        public string TeklifVermeUniqueId { get; set; } = "";
        public string? TeklifAlinmaTarihi { get; set; }
        public string TeklifGrupNo { get; set; } = "";
        public int SupplierId { get; set; }
        public string SupplierCode { get; set; } = "";
        public string SupplierName { get; set; } = "";
        public string? TeklifNo { get; set; }
        public double? DipToplamTutar { get; set; }
        public string? ToplamParaBirimi { get; set; }
        public long QuoteRowId { get; set; }
        public double ItemMatchId { get; set; }
        public string ItemCode { get; set; } = "";
        public string ItemName { get; set; } = "";
        public string? ItemDesc { get; set; }
        public string? ItemTechnicalDesc { get; set; }
        public double? RequestQuoteQuantity { get; set; }
        public double QuoteQuantity { get; set; }
        public string Unit { get; set; } = "";
        public double QuoteUnitPrice { get; set; }
        public double TotalPrice { get; set; }
        public string? Currency { get; set; }
        public double? KDVOrani { get; set; }
        public double? Iskonto { get; set; }
        public string? RequestTerminDate { get; set; }
        public string? QuoteTerminDate { get; set; }
        public bool? Dahil { get; set; }
        public string? ItemType { get; set; }
        public string? KikMaddesi { get; set; }
        public string? MainGroup { get; set; }
        public string? SubGroup { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
    }

    /// <summary><c>getTeklifIstemeMalzemeTalepleri</c></summary>
    public sealed class GetTeklifIstemeMalzemeTalepleriRequest
    {
        public string prmTeklifGrupNo { get; set; } = "";
    }

    /// <summary>getTeklifIstemeMalzemeTalepleri satırı</summary>
    public sealed class TeklifIstemeMalzemeTalepDTO
    {
        public string UNIQUEID { get; set; } = "";
        public double? GridRowId { get; set; }
        public double? MalzemeKartiDocumentId { get; set; }
        public double? TalepProcessId { get; set; }
        public double? TalepRequestId { get; set; }
        public double? TalepMiktari { get; set; }
        public string MalzemeKodu { get; set; } = "";
        public string TalepUniqueId { get; set; } = "";
    }

    /// <summary>getExchangeRatesToday — EXCHANGERATES</summary>
    public sealed class ExchangeRatesTodayDTO
    {
        public string CurrencyCode { get; set; } = "";
        public double ForexSelling { get; set; }
        public DateTime? ExchangeDate { get; set; }
        public DateTime? CreatedDate { get; set; }
    }

    /// <summary>getTeklifDegerlendirmeKalemParcalama — 1: tek firma, 2: çok firma</summary>
    public sealed class TeklifDegerlendirmeKalemParcalamaDTO
    {
        public int VALUE { get; set; }
        public bool? ChcEnabledTalepMiktardanAz { get; set; }
        public bool? ChcEnabledTalepMiktardanFazla { get; set; }
    }
}
