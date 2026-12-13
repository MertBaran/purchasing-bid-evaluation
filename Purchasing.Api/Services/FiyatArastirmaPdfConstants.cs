namespace Purchasing.Api.Services;

/// <summary>ANA ŞABLON_6046 — FİYAT ARAŞTIRMA FORMU sabit metinleri.</summary>
public static class FiyatArastirmaPdfConstants
{
    public const string DocumentTitle = "PİYASA FİYAT ARAŞTIRMA FORMU";

    public const string IntroParagraph =
        "Yapılan piyasa fiyat araştırmasına göre toplanan fiyatlar aşağıdaki tabloda sıralanmıştır.";

    public const string EvaluationParagraphSingular =
        "Yukarıdaki tabloda sıralanan tekliflere göre yapılan değerlendirme sonucunda aşağıda bilgileri bulunan isteklinin vermiş olduğu teklif uygun bulunmuştur.";

    public const string EvaluationParagraphPlural =
        "Yukarıdaki tabloda sıralanan tekliflere göre yapılan değerlendirme sonucunda aşağıda bilgileri bulunan isteklilerin vermiş olduğu teklifler uygun bulunmuştur.";

    public const string EconomicOfferTitleSingular = "Ekonomik Açıdan En Uygun Teklif";
    public const string EconomicOfferTitlePlural = "Ekonomik Açıdan En Uygun Teklifler";

    public const string ContractorLabel = "Yüklenici Firma";
    public const string OfferAmountLabel = "Teklif Tutarı";
    public const string EvaluationDateLabel = "Değerlendirme Tarihi";

    public const string AttachmentsTitle = "Ekler";
    public const string AttachmentEk1 = "EK-1";

    public static string BuildAttachmentDescription(int quoteCount) =>
        $"PİYASA FİYAT ARAŞTIRMASINA KONU OLAN {quoteCount} ADET TEKLİF.";

    public const string PurchasingOfficerTitle = "Satınalma Görevlisi";
    public const string GeneralManagerTitle = "Genel Müdür";

    public const string ColSira = "Sıra";
    public const string ColBidder = "Teklif Veren İstekli";
    public const string ColAmount = "Tutar";
}
