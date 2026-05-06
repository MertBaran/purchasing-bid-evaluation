using System.Globalization;
using System.Linq;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>PDF ve Excel için ortak metin/miktar yardımcıları.</summary>
public static class MukayeseExportCommon
{
    /// <summary>PDF/Word metin çıktısı — binlik/ondalık Excel (Türkiye) ile uyumlu.</summary>
    public static readonly CultureInfo TurkishNumberCulture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Tek seçim veya çoklu seçimde ilk satır (geri uyumluluk / özet başlık).</summary>
    public static ExportQuote? SelectedQuote(ExportItem item)
    {
        if (item.SupplierAllocations is { Count: > 0 } a)
        {
            var first = a[0];
            return item.Quotes.FirstOrDefault(q => q.SupplierId == first.SupplierId);
        }

        if (!item.SelectedSupplierId.HasValue) return null;
        return item.Quotes.FirstOrDefault(q => q.SupplierId == item.SelectedSupplierId.Value);
    }

    /// <summary>PDF/Excel teklif satırında “Seçim” ve alınacak için.</summary>
    public static bool IsQuoteSelected(ExportItem item, int supplierId)
    {
        if (item.SupplierAllocations is { Count: > 0 } alloc)
            return alloc.Any(x => x.SupplierId == supplierId);
        return item.SelectedSupplierId == supplierId;
    }

    public static double SelectedAmount(ExportQuote q) => q.LineTotalAdjusted;

    /// <summary>Malzeme kartı / özet: bu kalemda seçilen teklif satırlarının tutar toplamı.</summary>
    public static double SelectedLineTotalForItem(ExportItem item)
    {
        double s = 0;
        foreach (var q in item.Quotes)
        {
            if (IsQuoteSelected(item, q.SupplierId))
                s += SelectedAmount(q);
        }

        return s;
    }

    /// <summary>Firma detay tablosu: seçili satırda tutar; seçili değilse gösterilmez.</summary>
    public static string FormatQuoteRowTotalCell(ExportItem item, ExportQuote q, bool isSelected)
    {
        if (!isSelected) return "—";
        return FormatMoney(SelectedAmount(q));
    }

    public static double EffectiveAlinacak(ExportQuote q) =>
        q.AlinacakMiktar ?? q.TeklifMiktari;

    public static string FirmaOzetMalzemeSatir(ExportItem item, ExportQuote q)
    {
        var adKod = string.IsNullOrWhiteSpace(item.Code)
            ? item.Material
            : $"{item.Material} ({item.Code})";
        var qty = FormatQty(EffectiveAlinacak(q));
        var birim = string.IsNullOrWhiteSpace(item.Unit) ? "" : item.Unit.Trim();
        var alinacakBirim = string.IsNullOrEmpty(birim) ? qty : $"{qty} {birim}";
        return $"{adKod}, {alinacakBirim}, {FmtDate(q.QuoteTerminDate)}";
    }

    public static double SumSelected(ExportRequest request)
    {
        double s = 0;
        foreach (var item in request.Items)
        {
            if (item.SupplierAllocations is { Count: > 0 } a)
            {
                foreach (var alloc in a)
                {
                    var q = item.Quotes.FirstOrDefault(x => x.SupplierId == alloc.SupplierId);
                    if (q != null) s += SelectedAmount(q);
                }

                continue;
            }

            var q1 = SelectedQuote(item);
            if (q1 != null) s += SelectedAmount(q1);
        }

        return s;
    }

    public static string FormatDocumentHeaderDate(string? documentDateIso)
    {
        if (!string.IsNullOrWhiteSpace(documentDateIso) &&
            DateTime.TryParse(documentDateIso.Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var d))
        {
            return d.ToString("dd.MM.yyyy");
        }

        return DateTime.Now.ToString("dd.MM.yyyy");
    }

    public static string FmtDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var d))
        {
            return d.ToString("dd.MM.yyyy");
        }

        if (DateTime.TryParse(s, out var d2)) return d2.ToString("dd.MM.yyyy");
        return s;
    }

    public static string FmtKdv(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        return s.Trim();
    }

    /// <summary>Yüzde işareti yalnızca kolon başlığında; hücrede yalnızca sayı.</summary>
    public static string FormatIskontoOrani(double? v) =>
        v.HasValue ? v.Value.ToString("0.##", TurkishNumberCulture) : "—";

    /// <summary>Para birimi satırları (N2, tr-TR).</summary>
    public static string FormatMoney(double v) => v.ToString("N2", TurkishNumberCulture);

    /// <summary>Excel hücresi: % işareti olmadan sayı; ayrıştırılamazsa null.</summary>
    public static double? TryParseKdvPercent(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim();
        t = t.Replace("%", "", StringComparison.Ordinal).Trim();
        t = t.Replace(',', '.');
        if (double.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
        {
            return v;
        }

        return null;
    }

    /// <summary>Arayüzdeki GENEL TOPLAM — bu firmaya ait tüm kalemlerde birim fiyat toplamı.</summary>
    public static double UnitPriceSumForSupplier(ExportRequest request, int supplierId)
    {
        double sum = 0;
        foreach (var item in request.Items)
        {
            var q = item.Quotes.FirstOrDefault(x => x.SupplierId == supplierId);
            if (q != null) sum += q.UnitPrice;
        }

        return sum;
    }

    /// <summary>Arayüzdeki GENEL TOPLAM — bu firmada seçilen kalemlerin tutar toplamı.</summary>
    public static double SelectedTotalForSupplier(ExportRequest request, int supplierId)
    {
        double sum = 0;
        foreach (var item in request.Items)
        {
            if (item.SupplierAllocations is { Count: > 0 } a)
            {
                foreach (var alloc in a)
                {
                    if (alloc.SupplierId != supplierId) continue;
                    var q = item.Quotes.FirstOrDefault(x => x.SupplierId == alloc.SupplierId);
                    if (q != null) sum += SelectedAmount(q);
                }

                continue;
            }

            if (item.SelectedSupplierId != supplierId) continue;
            var q1 = SelectedQuote(item);
            if (q1 != null) sum += SelectedAmount(q1);
        }

        return sum;
    }

    /// <summary>Firma özet tablosu: kalem × seçili teklif satırları (çoklu seçimde aynı kalem birden fazla kez).</summary>
    public static IEnumerable<(ExportItem Item, ExportQuote Quote)> EnumerateSelectedItemQuotes(ExportRequest request)
    {
        foreach (var item in request.Items)
        {
            if (item.SupplierAllocations is { Count: > 0 } a)
            {
                foreach (var alloc in a)
                {
                    var q = item.Quotes.FirstOrDefault(x => x.SupplierId == alloc.SupplierId);
                    if (q != null) yield return (item, q);
                }

                continue;
            }

            var q1 = SelectedQuote(item);
            if (q1 != null) yield return (item, q1);
        }
    }

    public static string FormatQty(double v) =>
        Math.Abs(v - Math.Round(v)) < 1e-6
            ? Math.Round(v).ToString("N0", TurkishNumberCulture)
            : v.ToString("N2", TurkishNumberCulture);

    public const string PdfPlaceholderLoremParagraph =
        "Lorem ipsum dolor sit amet, consectetur adipiscing elit. Integer aliquet, nisi vitae feugiat faucibus, urna elit tincidunt massa, vel consequat urna lacus non augue.";

    public static string DisplayRequestNumbers(ExportItem item)
    {
        if (item.RequestNumbersList is { Count: > 0 })
        {
            var parts = item.RequestNumbersList
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .ToList();
            if (parts.Count > 0)
                return string.Join(", ", parts);
        }

        if (!string.IsNullOrWhiteSpace(item.RequestNumbers))
            return item.RequestNumbers.Trim();
        return "—";
    }

    public static string DisplayJustification(ExportItem item) =>
        string.IsNullOrWhiteSpace(item.Justification) ? PdfPlaceholderLoremParagraph : item.Justification.Trim();

    /// <summary>PDF malzeme kartı: boş alan için —</summary>
    public static string DisplayMetaField(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

    /// <summary>Teklif varken firma seçilmemiş — özet / teklif tablosu satırı vurgusu.</summary>
    public static bool ItemSelectionMissing(ExportItem item)
    {
        if (item.Quotes.Count == 0) return false;
        if (item.SupplierAllocations is { Count: > 0 }) return false;
        return !item.SelectedSupplierId.HasValue;
    }

    /// <summary>Excel / Word tablo satırı (#FFEBEE).</summary>
    public const string NoSelectionFillHex = "FFEBEE";

    public static string DisplayKararSonucu(ExportRequest req) =>
        string.IsNullOrWhiteSpace(req.KararSonucu) ? "" : req.KararSonucu.Trim();

    public static string DisplayCariKodu(ExportQuote q) =>
        string.IsNullOrWhiteSpace(q.CariKodu) ? "—" : q.CariKodu.Trim();

    public static string DisplayTeklifTalepNo(ExportQuote q) =>
        string.IsNullOrWhiteSpace(q.TeklifTalepNo) ? "—" : q.TeklifTalepNo.Trim();

    /// <summary>PDF/Excel: "CariUnvanı - CariKodu" (kod yoksa sadece unvan).</summary>
    public static string FormatCariAdiKodu(ExportQuote q)
    {
        var name = (q.SupplierName ?? "").Trim();
        var kod = string.IsNullOrWhiteSpace(q.CariKodu) ? null : q.CariKodu.Trim();
        if (string.IsNullOrEmpty(name)) return kod ?? "—";
        if (string.IsNullOrEmpty(kod)) return name;
        return $"{name} - {kod}";
    }

    /// <summary>Teklif veren benzersiz firma sayısı (kalem × teklif satırı değil).</summary>
    public static int CountDistinctSuppliersWithQuotes(ExportRequest r) =>
        r.Items.SelectMany(i => i.Quotes).Select(q => q.SupplierId).Distinct().Count();

    /// <summary>Geçerli teklifi olan benzersiz firma sayısı.</summary>
    public static int CountDistinctSuppliersWithValidQuotes(ExportRequest r) =>
        r.Items.SelectMany(i => i.Quotes).Where(q => q.TeklifMiktari > 0).Select(q => q.SupplierId).Distinct()
            .Count();
}
