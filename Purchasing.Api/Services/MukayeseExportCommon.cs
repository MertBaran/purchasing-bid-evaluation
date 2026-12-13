using System.Globalization;
using System.Linq;
using System.IO;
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

    /// <summary>Firma detay tablosu: seçili satırda ayarlı tutar; seçili değilse teklif toplamı.</summary>
    public static string FormatQuoteRowTotalCell(ExportItem item, ExportQuote q, bool isSelected)
    {
        if (isSelected)
            return FormatMoney(SelectedAmount(q));
        var displayTotal = q.Total > 0 ? q.Total : q.LineTotalAdjusted;
        return FormatMoney(displayTotal);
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

    /// <summary>PDF/Word sayfa üstü: yalnızca değerler (KİK hariç).</summary>
    public static string FormatDocumentHeaderValuesLine(ExportRequest r)
    {
        var belge = string.IsNullOrWhiteSpace(r.DegerlendirmeBelgeNo) ? "—" : r.DegerlendirmeBelgeNo.Trim();
        var grup = string.IsNullOrWhiteSpace(r.TeklifGrupNo) ? "—" : r.TeklifGrupNo.Trim();
        var tarih = FormatDocumentHeaderDate(r.DocumentDate);
        return $"{belge} {grup} {tarih}";
    }

    /// <summary>Excel meta satırı ve PDF/Word ilk sayfa başlık altı: etiketli tam satır.</summary>
    public static string FormatDocumentMetaLine(ExportRequest r)
    {
        var belge = string.IsNullOrWhiteSpace(r.DegerlendirmeBelgeNo) ? "—" : r.DegerlendirmeBelgeNo.Trim();
        var grup = string.IsNullOrWhiteSpace(r.TeklifGrupNo) ? "—" : r.TeklifGrupNo.Trim();
        var tarih = FormatDocumentHeaderDate(r.DocumentDate);
        var kik = string.IsNullOrWhiteSpace(r.KikMaddesi) ? "—" : r.KikMaddesi.Trim();
        return
            $"Değerlendirme Belge No: {belge}     Teklif Grup No: {grup}     Tarih: {tarih}     KİK Maddesi: {kik}";
    }

    public static bool TryParseExportDateTime(string? s, out DateTime wallClock)
    {
        wallClock = default;
        if (string.IsNullOrWhiteSpace(s)) return false;
        var t = s.Trim();

        // SQL: 2026-06-24T08:00:00+03:00 — DateTimeOffset duvar saatini korur (UTC sunucuda kayma olmaz).
        if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
            || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
        {
            wallClock = dto.DateTime;
            return true;
        }

        return DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out wallClock)
               || DateTime.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out wallClock)
               || DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out wallClock);
    }

    static bool ExportDateTimeHasClock(string? raw, DateTime dt)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var t = raw.Trim();
            if (t.Contains('T', StringComparison.Ordinal))
            {
                var timePart = t[(t.IndexOf('T') + 1)..];
                var cut = timePart.IndexOfAny(new[] { '+', '-', 'Z' });
                if (cut > 0)
                    timePart = timePart[..cut];
                if (timePart.Contains(':', StringComparison.Ordinal))
                    return true;
            }

            if (t.Contains(':', StringComparison.Ordinal))
                return true;
        }

        return dt.TimeOfDay.TotalSeconds > 0;
    }

    /// <summary>Teslim / istenen teslim — saat varsa <c>dd.MM.yyyy HH:mm</c>.</summary>
    public static string FmtDateTime(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        if (TryParseExportDateTime(s, out var d))
        {
            return ExportDateTimeHasClock(s, d)
                ? d.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture)
                : d.ToString("dd.MM.yyyy", TurkishNumberCulture);
        }

        return s.Trim();
    }

    /// <summary>Geri uyumluluk — termin alanları için <see cref="FmtDateTime"/>.</summary>
    public static string FmtDate(string? s) => FmtDateTime(s);

    /// <summary>PDF tablo hücresi — saat varsa tarih ve saat ayrı satırda.</summary>
    public static string FmtDatePdfCell(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        if (TryParseExportDateTime(s, out var d))
        {
            if (ExportDateTimeHasClock(s, d))
            {
                return d.ToString("dd.MM.yyyy", TurkishNumberCulture) + "\n" +
                       d.ToString("HH:mm", TurkishNumberCulture);
            }

            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);
        }

        return s.Trim();
    }

    /// <summary>Yüzde işareti yalnızca kolon başlığında; hücrede sayı.</summary>
    public static string FmtKdv(string? s)
    {
        var n = TryParseKdvPercent(s);
        if (n.HasValue)
            return n.Value.ToString("0.##", TurkishNumberCulture);
        if (string.IsNullOrWhiteSpace(s)) return "—";
        return s.Trim().Replace("%", "", StringComparison.Ordinal).Trim();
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

    /// <summary>Excel Karar Özeti: çoklu talep no alt alta.</summary>
    public static string DisplayRequestNumbersExcel(ExportItem item)
    {
        if (item.RequestNumbersList is { Count: > 0 })
        {
            var parts = item.RequestNumbersList
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .ToList();
            if (parts.Count > 0)
                return string.Join(Environment.NewLine, parts);
        }

        if (!string.IsNullOrWhiteSpace(item.RequestNumbers))
            return item.RequestNumbers.Trim();
        return "—";
    }

    public static string DisplayJustificationExcel(ExportItem item) =>
        string.IsNullOrWhiteSpace(item.Justification) ? "—" : item.Justification.Trim();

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

    /// <summary>Seçim yapılmış benzersiz firma sayısı (Karar Özeti “geçerli teklif sayısı”).</summary>
    public static int CountDistinctSelectedSuppliers(ExportRequest r)
    {
        var ids = new HashSet<int>();
        foreach (var item in r.Items)
        {
            if (item.SupplierAllocations is { Count: > 0 } alloc)
            {
                foreach (var a in alloc)
                    ids.Add(a.SupplierId);
            }
            else if (item.SelectedSupplierId.HasValue)
                ids.Add(item.SelectedSupplierId.Value);
        }

        return ids.Count;
    }

    /// <summary>Fiyat araştırma tablosu satırı.</summary>
    public sealed class FiyatArastirmaSupplierRow
    {
        public int SupplierId { get; init; }
        public string SupplierDisplay { get; init; } = "";
        public double TotalAmount { get; init; }
    }

    /// <summary>Tüm teklif veren firmalar ve teklif toplamları (tablo için).</summary>
    public static List<FiyatArastirmaSupplierRow> EnumerateAllSupplierTotals(ExportRequest r)
    {
        return r.Items
            .SelectMany(i => i.Quotes)
            .GroupBy(q => q.SupplierId)
            .Select(g =>
            {
                var rep = g.First();
                double sum = 0;
                foreach (var item in r.Items)
                {
                    var q = item.Quotes.FirstOrDefault(x => x.SupplierId == g.Key);
                    if (q != null)
                        sum += q.Total > 0 ? q.Total : q.LineTotalAdjusted;
                }

                return new FiyatArastirmaSupplierRow
                {
                    SupplierId = g.Key,
                    SupplierDisplay = FormatCariAdiKodu(rep),
                    TotalAmount = sum,
                };
            })
            .OrderBy(x => x.TotalAmount)
            .ThenBy(x => x.SupplierDisplay, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Seçilen firmalar ve seçili tutar toplamları.</summary>
    public static List<FiyatArastirmaSupplierRow> EnumerateSelectedSupplierTotals(ExportRequest r) =>
        EnumerateSelectedItemQuotes(r)
            .GroupBy(x => x.Quote.SupplierId)
            .Select(g => new FiyatArastirmaSupplierRow
            {
                SupplierId = g.Key,
                SupplierDisplay = FormatCariAdiKodu(g.First().Quote),
                TotalAmount = SelectedTotalForSupplier(r, g.Key),
            })
            .OrderBy(x => x.TotalAmount)
            .ThenBy(x => x.SupplierDisplay, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>ONAY BELGESİ — firmadan alınacak kalemler: <c>Malzeme - TeknikTanim</c>; <c>; </c> ile.</summary>
    public static string BuildIsinAdiForSupplier(ExportRequest request, int supplierId)
    {
        var parts = new List<string>();
        foreach (var pair in EnumerateSelectedItemQuotes(request))
        {
            if (pair.Quote.SupplierId != supplierId)
                continue;
            var material = (pair.Item.Material ?? "").Trim();
            var tech = (pair.Item.TechnicalDesc ?? "").Trim();
            if (string.IsNullOrEmpty(material) && string.IsNullOrEmpty(tech))
                continue;
            parts.Add(string.IsNullOrEmpty(tech)
                ? material
                : string.IsNullOrEmpty(material)
                    ? tech
                    : $"{material} - {tech}");
        }

        return parts.Count == 0 ? "" : string.Join("; ", parts);
    }

    /// <summary>ONAY BELGESİ — firmaya ait kalemlerin tahmini fiyat toplamı; hiçbiri yoksa null.</summary>
    public static double? SumEstimatedPriceForSupplier(ExportRequest request, int supplierId)
    {
        double sum = 0;
        var any = false;
        foreach (var pair in EnumerateSelectedItemQuotes(request))
        {
            if (pair.Quote.SupplierId != supplierId)
                continue;
            if (!pair.Item.EstimatedPrice.HasValue)
                continue;
            any = true;
            sum += pair.Item.EstimatedPrice.Value;
        }

        return any ? sum : null;
    }

    /// <summary>ONAY BELGESİ — firmaya ait kalemlerin gerekçe birleşimi.</summary>
    public static string JoinJustificationsForSupplier(ExportRequest request, int supplierId)
    {
        var parts = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in EnumerateSelectedItemQuotes(request))
        {
            if (pair.Quote.SupplierId != supplierId)
                continue;
            if (string.IsNullOrWhiteSpace(pair.Item.Justification))
                continue;
            var j = pair.Item.Justification.Trim();
            if (IsPlaceholderJustification(j))
                continue;
            if (!seen.Add(j))
                continue;
            parts.Add(j);
        }

        return parts.Count == 0 ? "" : string.Join("; ", parts);
    }

    static bool IsPlaceholderJustification(string value) =>
        value == "-" || value == "—";

    /// <summary>ONAY BELGESİ — Belge Tarih ve Sayısı satırı; çok firmada <c>{docNo}-{sıra}</c>.</summary>
    public static string FormatOnayBelgesiSayisi(string? docNo, int firmIndex, int totalFirms)
    {
        var baseNo = docNo?.Trim();
        if (string.IsNullOrEmpty(baseNo))
            return "";
        if (totalFirms <= 1)
            return baseNo;
        return $"{baseNo}-{firmIndex}";
    }

    public static string FormatAmountWithCurrency(ExportRequest r, double amount)
    {
        var suffix = string.IsNullOrWhiteSpace(r.Currency) ? "" : r.Currency.Trim();
        if (string.IsNullOrEmpty(suffix))
        {
            var sym = (r.CurrencySymbol ?? "").Trim();
            foreach (var c in sym)
            {
                if (c > 127)
                {
                    suffix = string.IsNullOrEmpty(r.Currency) ? sym : r.Currency;
                    break;
                }
            }

            if (string.IsNullOrEmpty(suffix))
                suffix = sym;
        }

        return string.IsNullOrEmpty(suffix)
            ? FormatMoney(amount)
            : $"{FormatMoney(amount)} {suffix}";
    }

    public static string FormatOptionalAmountWithCurrency(ExportRequest r, double? amount) =>
        amount.HasValue ? FormatAmountWithCurrency(r, amount.Value) : "";

    /// <summary>RadioList YES/NO veya Evet/Hayır → görünen metin; boşsa boş.</summary>
    public static string FormatYesNoDisplay(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        var v = value.Trim();
        if (v.Equals("YES", StringComparison.OrdinalIgnoreCase)
            || v.Equals("true", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Evet", StringComparison.OrdinalIgnoreCase))
            return "Evet";
        if (v.Equals("NO", StringComparison.OrdinalIgnoreCase)
            || v.Equals("false", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Hayır", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Hayir", StringComparison.OrdinalIgnoreCase))
            return "Hayır";
        return v;
    }

    /// <summary>Evet ise <c>Evet - {dayanak}</c>; Hayır ise <c>Hayır</c>; boşsa boş.</summary>
    public static string FormatFiyatFarkiDayanagi(string? yesNo, string? dayanak)
    {
        var display = FormatYesNoDisplay(yesNo);
        if (string.IsNullOrEmpty(display))
            return "";
        if (!display.Equals("Evet", StringComparison.OrdinalIgnoreCase))
            return display;

        var d = dayanak?.Trim();
        return string.IsNullOrEmpty(d) ? "Evet" : $"Evet - {d}";
    }

    public static void PrepareExportLogo(ExportRequest req, string? siteBaseUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(req.LogoBase64))
            return;

        if (!string.IsNullOrWhiteSpace(req.LogoImageUrl))
        {
            req.LogoBase64 = TalepExportCommon.LoadLogoBase64FromImageUrl(req.LogoImageUrl, siteBaseUrl);
            if (!string.IsNullOrWhiteSpace(req.LogoBase64))
                return;
        }
    }
}
