namespace Purchasing.Api.Services;

/// <summary>ONAY BELGESİ — orn-degerlendirme-onay.pdf sabit metinleri.</summary>
public static class DegerlendirmeOnayPdfConstants
{
    public const string DocumentTitle = "ONAY BELGESİ";

    public const string LabelIdareninAdi = "İdarenin Adı";
    public const string LabelBelgeTarihVeSayisi = "Belge Tarih ve Sayısı";
    public const string BelgeSayisiFixed = "0";

    public const string SectionAlimBilgileri = "ALIM İLE İLGİLİ BİLGİLER";
    public const string LabelIsinAdi = "İşin Adı";
    public const string LabelYaklasikMaliyet = "Yaklaşık Maliyet(Varsa)";
    public const string LabelKullanilabilirOdenek = "Kullanılabilir Ödenek Tutarı";
    public const string LabelButceTertibi = "Bütçe Tertibi(Varsa)";
    public const string LabelAvans = "Avans Verilecek mi?";
    public const string LabelIhaleVeyaAlimTuru = "İhale veya Alım Türü";
    public const string LabelFiyatFarki = "Fiyat Farkı Ödenecek mi? Evet İse Dayanağı";
    public const string LabelEkonomikEnUygun = "Ekonomik Açıdan En Uygun Teklif Sahibi ve Tutarı";

    public const string KikPrefix = "4734 Sayılı K.İ.K. ";

    public const string SectionDigerAciklamalar = "DİĞER AÇIKLAMALAR";

    public const string LabelAlimGorevlisi = "Alım Görevlisi";
    public const string LabelOnay = "ONAY";

    public const string AlimGorevlisiPetition =
        "Yukarıda belirtilen işin yaptırılması için alıma çıkılması hususunu onaylarınıza arz ederim";

    public const string LabelAdiSoyadi = "Adı Soyadı";
    public const string LabelUnvani = "Unvanı";

    public const string OnayUygundur = "Uygundur";
    public const string OnayHarcamaYetkilisi = "Harcama Yetkilisi";
    public const string OnayGenelMudurTitle = "Genel Müdür";
}
