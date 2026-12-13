namespace Purchasing.Api.Services;

/// <summary>ANA ŞABLON_6046.xlsx — TEKLİF YENİ sayfasındaki sabit metinler.</summary>
public static class TeklifVermePdfConstants
{
    public const string DocumentTitle = "TEKLİF İSTEME FORMU";
    public const string TeklifNoLabel = "Teklif No:";
    public const string GrupNoLabel = "Grup No:";
    public const string TeklifGrupNoLabel = "Teklif Grup No:";
    public const string IstekliFirmaBilgileriHeader = "İSTEKLİ FİRMA BİLGİLERİ";
    public const string SirketAdiLabel = "Şirket Adı:";
    public const string TableTitle = "BİRİM FİYAT TEKLİF CETVELİ";
    public const string ConditionsTitle = "TEKLİF ŞARTLARI";
    public const string DeadlineLabel = "TEKLİF VERİLECEK SON TARİH";
    public const string TeklifAlinmaTarihiLabel = "Teklif Alınma Tarihi";
    public const string TotalNumericLabel = "GENEL TOPLAM(KDV HARİÇ) RAKAM İLE";
    public const string TotalWordsLabel = "GENEL TOPLAM(KDV HARİÇ) YAZI İLE";
    public const string AddressLabel = "Adres:";
    public const string PhoneLabel = "Telefon:";
    public const string AuthorizedPersonLabel = "Teklif Vermeye Yetkili Kişi Ad Soyad:";
    public const string AuthorizedPersonWithUnvanLabel = "Teklif Vermeye Yetkili Kişi Ad Soyad/Unvan:";
    public const string TeklifiSunanLabel = "Teklifi Sunan Ad Soyad/Unvan:";
    public const string TaxInfoLabel = "Vergi Dairesi-Vergi/TC No:";
    public const string AcceptanceText =
        "Yukarıda belirtilen teklif vermeye ait şartları okudum,aynen kabul ediyorum";
    public const string StampSignLabel = "Unvan, kaşe, imza";
    public const string GenelMudurTitle = "Genel MÜDÜR";

    public static string BuildKikIntroParagraph(string? kikBend)
    {
        var bend = (kikBend ?? "").Trim();
        if (string.IsNullOrEmpty(bend))
        {
            return "Aşağıdaki tabloda belirtilen mal/hizmet alımı 4734 sayılı KİK kapsamında alınacaktır. Belirtilen süre içerisinde dönüş yapmanızı rica ederim.";
        }

        return $"Aşağıdaki tabloda belirtilen mal/hizmet alımı 4734 sayılı KİK {bend} bendi kapsamında alınacaktır. Belirtilen süre içerisinde dönüş yapmanızı rica ederim.";
    }

    public static readonly string[] ConditionClauses = new[]
    {
        "Teklif edilen bedel KDV Hariç olarak ve Türk Lirası olarak verilecektir.",
        "Tarafımıza verilen teklifler aksi belirtilmedikçe 30(Otuz) Takvim günü geçerli sayılacaktır.",
        "Şirketimize teklif olarak vermiş olduğunuz mal ve/veya hizmet aksi belirtilmedikçe 10(on) Takvim günü içerisinde şirketimizce belirtilen yer ve şartlarda teslim edilecektir.",
        "Verilen fiyat teklifi nakliye, gümrükleme, hamaliye dahil olarak verilecektir.",
        "Şirketimizin gerekli görmesi durumunda mal-ve/veya hizmet alımına ilişkin ayrıca bir sözleşme imzalanabilir.",
        "Şirketimize kesilecek fatura bedeli KDV dahil 5.000(Beş Bin) Türk Lirası üzerinde olması durumunda, fatura ile birlikte, güncel \"BORÇ DURUM YAZISI\"(Islak İmzalı veya Elektronik İmzalı-Barkodlu) fatura ile birlikte sunulacaktır.",
        "Tekliflerde yapılan maddi hatalarda tüm sorumluluk teklif veren yükleniciye aittir.",
        "Ödeme yeri, şartları ve tarihi şirketimizce belirlenecek program dahilinde yapılacak olup, şirketimiz ayrıca bilgilendirme yapmadan değişiklik yapma hakkını saklı tutacaktır.",
        "Şirketimiz, tarafımızca alınacak olan; mal ve/veya hizmet, yapım işinin tamamını veya bir kısmını iptal etme hakkını saklı tutar.",
        "Teklif verilirken iş bu teklif formu ekinde iletilen, her türlü ek(Proje, taslak, ürün görseli, teknik şartname vb.) içeriğini de kabul etmiş sayılacaktır.",
        "İş bu evrakla birlikte teklif veren firmalar, 11(on bir) maddelik tüm şartları kabul etmiş sayılır ve ayrıca bir itirazda bulunmayacağını taahhüt eder.",
    };
}
