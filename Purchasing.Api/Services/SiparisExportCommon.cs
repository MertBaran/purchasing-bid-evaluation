using System.Globalization;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>Sipariş PDF metin ve para gösterimi (Mukayese ile aynı tr-TR sayı biçimi).</summary>
public static class SiparisExportCommon
{
    public static readonly CultureInfo TurkishNumberCulture = CultureInfo.GetCultureInfo("tr-TR");

    public static string FormatDocumentDate(SiparisExportRequest request, DateTime fallback)
    {
        var d = request.DocumentDate ?? fallback;
        return d.ToString("dd.MM.yyyy", TurkishNumberCulture);
    }

    public static string FmtLineDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        if (DateTime.TryParse(s.Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var d))
            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);
        if (DateTime.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out var d2))
            return d2.ToString("dd.MM.yyyy", TurkishNumberCulture);
        return s.Trim();
    }

    public static string FormatMoney(double? v) =>
        v.HasValue ? v.Value.ToString("N2", TurkishNumberCulture) : "—";

    /// <summary>Para tutarı + PDF/Arial ile güvenli ASCII sonek (TRY → boşluk+TL; ₺ gömülü fontta yok).</summary>
    public static string CurrencySuffix(string? code)
    {
        var c = (code ?? "").Trim().ToUpperInvariant();
        return c switch
        {
            "TRY" or "TRL" => " TL",
            "USD" => " USD",
            "EUR" => " EUR",
            "GBP" => " GBP",
            "" => "",
            _ => " " + c
        };
    }

    public static string FormatMoneyWithCurrency(double? v, string? paraBirimi) =>
        v.HasValue ? FormatMoney(v) + CurrencySuffix(paraBirimi) : "—";

    public static string FormatPercent(double? v) =>
        v.HasValue ? v.Value.ToString("N2", TurkishNumberCulture) : "—";

    public static string FormatQty(double? v)
    {
        if (!v.HasValue) return "—";
        var x = v.Value;
        return Math.Abs(x - Math.Round(x)) < 1e-6
            ? Math.Round(x).ToString("N0", TurkishNumberCulture)
            : x.ToString("N2", TurkishNumberCulture);
    }

    public static string Display(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

    /// <summary>PDF’te Arial’de olmayan sembol (ör. ₺) yerine ISO kod.</summary>
    public static string PdfCurrencySuffix(string? currencyCode, string? currencySymbol)
    {
        var code = (currencyCode ?? "").Trim();
        var sym = (currencySymbol ?? "").Trim();
        if (sym.Length == 0)
            return string.IsNullOrEmpty(code) ? "" : code;
        foreach (var c in sym)
        {
            if (c > 127)
                return string.IsNullOrEmpty(code) ? sym : code;
        }

        return sym;
    }
}
