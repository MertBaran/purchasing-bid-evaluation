namespace Purchasing.Api.Services;

/// <summary>ANA ŞABLON_6046 — orn-siparis düzeni ile uyumlu sipariş PDF metinleri.</summary>
public static class SiparisPdfConstants
{
    public const string DocumentTitle = "SİPARİŞ FORMU";
    public const string SiparisNoLabel = "Sipariş No:";
    public const string TeklifGrupNoHeaderLabel = "Teklif/Grup No:";
    public const string FirmSectionHeader = "YÜKLENİCİ FİRMA BİLGİLERİ";
    public const string TableTitle = "BİRİM FİYAT TEKLİF CETVELİ";
    public const string SirketAdiLabel = "Şirket Adı:";
    public const string AddressLabel = "Adres:";
    public const string TaxInfoLabel = "Vergi Dairesi-Vergi No:";
    public const string TotalNumericLabel = "KDV HARİÇ ALT TOPLAM RAKAM İLE";
    public const string TotalWordsLabel = "KDV HARİÇ ALT TOPLAM YAZI İLE";
    public const string GenelMudurTitle = "Genel MÜDÜR";

    public const string DefaultClosingParagraph =
        "Sayın İlgili,\n" +
        "Yukarıda ayrıntıları verilen Mal ve / veya Hizmet alım işinin tarafınızdan tedarik edilmesi uygun görülmüş gönderilmiştir. Ayrıca onaylayarak dönüş yapmanıza gerek yoktur.";
}
