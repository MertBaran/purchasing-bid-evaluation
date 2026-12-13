using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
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

    public static string FmtLineDate(string? s) => FmtLineDateTime(s);

    /// <summary>Grid teslim tarihi — yalnızca <c>dd.MM.yyyy</c>.</summary>
    public static string FmtDateOnly(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        var t = s.Trim();

        if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
            || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
            return dto.DateTime.ToString("dd.MM.yyyy", TurkishNumberCulture);

        if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
            || DateTime.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out d)
            || DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);

        var space = t.IndexOf(' ');
        if (space > 0)
            return t.Substring(0, space);

        return t;
    }

    /// <summary>Grid Teslim — tek satır gösterim (geriye dönük).</summary>
    public static string FmtGridTeslim(string? s)
    {
        FmtGridTeslimLines(s, out var date, out var time);
        if (date == "—") return "—";
        return string.IsNullOrEmpty(time) ? date : $"{date} {time}";
    }

    /// <summary>Grid Teslim sütunu — üst satır tarih, alt satır saat.</summary>
    public static void FmtGridTeslimLines(string? s, out string dateLine, out string timeLine)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            dateLine = "—";
            timeLine = "";
            return;
        }

        if (!TryParseGridDate(s.Trim(), out var dt))
        {
            dateLine = s.Trim();
            timeLine = "";
            return;
        }

        dateLine = dt.ToString("dd.MM.yyyy", TurkishNumberCulture);
        timeLine = dt.ToString("HH:mm", TurkishNumberCulture);
    }

    static bool TryParseGridDate(string t, out DateTime dt)
    {
        if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
            || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
        {
            dt = dto.DateTime;
            return true;
        }

        if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dt)
            || DateTime.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dt)
            || DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            return true;

        dt = default;
        return false;
    }

    /// <summary>ISO offset dahil — saat varsa <c>dd.MM.yyyy HH:mm</c>.</summary>
    public static string FmtLineDateTime(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        var t = s.Trim();

        if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
            || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
        {
            return LineDateTimeHasClock(t, dto.DateTime)
                ? dto.DateTime.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture)
                : dto.DateTime.ToString("dd.MM.yyyy", TurkishNumberCulture);
        }

        if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
            || DateTime.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out d)
            || DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
        {
            return LineDateTimeHasClock(t, d)
                ? d.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture)
                : d.ToString("dd.MM.yyyy", TurkishNumberCulture);
        }

        return t;
    }

    static bool LineDateTimeHasClock(string raw, DateTime dt)
    {
        if (raw.Contains("T", StringComparison.Ordinal))
        {
            var timePart = raw.Substring(raw.IndexOf('T') + 1);
            var cut = timePart.IndexOfAny(new[] { '+', '-', 'Z' });
            if (cut > 0)
                timePart = timePart.Substring(0, cut);
            if (timePart.Contains(":", StringComparison.Ordinal))
                return true;
        }

        if (raw.Contains(":", StringComparison.Ordinal))
            return true;

        return dt.TimeOfDay.TotalSeconds > 0;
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
    /// <summary><c>tboxImageUrl</c> — TalepExportCommon ile aynı (HTTP, site-relative, data URL, yerel dosya).</summary>
    public static string? LoadLogoBase64FromImageUrl(string? imageUrl, string? siteBaseUrl = null)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        var url = imageUrl.Trim();
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return url;

        byte[]? bytes = TryReadLogoBytes(url, siteBaseUrl);
        if (bytes == null || bytes.Length == 0 || bytes.Length > 512 * 1024)
            return null;

        var mime = GuessImageMimeType(url, bytes);
        return "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
    }

    public static string FormatMoneyWithCurrency(double? v, string? paraBirimi) =>
        v.HasValue ? FormatMoney(v) + CurrencySuffix(paraBirimi) : "—";

    /// <summary>Yüzde — tam sayı ise ondalıksız (örn. 20); aksi halde N2.</summary>
    public static string FormatPercent(double? v)
    {
        if (!v.HasValue) return "—";
        var x = v.Value;
        return Math.Abs(x - Math.Round(x)) < 1e-6
            ? Math.Round(x).ToString("N0", TurkishNumberCulture)
            : x.ToString("N2", TurkishNumberCulture);
    }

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

    public static string BuildTaxLine(SiparisFirma firma)
    {
        var vd = (firma.VergiDairesi ?? "").Trim();
        var no = (firma.VergiNo ?? "").Trim();
        if (string.IsNullOrEmpty(vd) && string.IsNullOrEmpty(no))
            return "-";
        if (string.IsNullOrEmpty(vd))
            return $"-{no}";
        if (string.IsNullOrEmpty(no))
            return $"{vd}-";
        return $"{vd}-{no}";
    }

    public const int GridAciklamaMaxChars = 350;

    public static string DisplayCellText(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        var t = s.Trim();
        return t.Length <= GridAciklamaMaxChars ? t : t.Substring(0, GridAciklamaMaxChars);
    }

    public static string FormatMalHizmetCinsi(string? tanim, string? teknikTanim)
    {
        var t = (tanim ?? "").Trim();
        var tt = (teknikTanim ?? "").Trim();
        if (string.IsNullOrEmpty(t) && string.IsNullOrEmpty(tt))
            return "—";
        if (string.IsNullOrEmpty(t))
            return tt;
        if (string.IsNullOrEmpty(tt))
            return t;
        return $"{t} - {tt}";
    }

    public static string FormatMalHizmetCinsi(SiparisLineItem line) =>
        FormatMalHizmetCinsi(line.Tanim, line.TeknikTanim);

    public static double SumLineTotals(SiparisExportRequest request) =>
        request.Lines.Sum(l => l.SatirToplam ?? 0);

    public static string FirmaYetkiliAdSoyad(SiparisFirma firma)
    {
        ResolveFirmaContact(firma, out var ad, out _);
        return string.IsNullOrWhiteSpace(ad) ? "—" : Display(ad);
    }

    public static string FirmaYetkiliEmail(SiparisFirma firma)
    {
        ResolveFirmaContact(firma, out _, out var email);
        return string.IsNullOrWhiteSpace(email) ? "—" : Display(email);
    }

    /// <summary>Birleşik yetkili metnini ad / e-posta olarak ayırır (PDF öncesi isteğe bağlı).</summary>
    public static void NormalizeFirmaContact(SiparisFirma firma)
    {
        ResolveFirmaContact(firma, out var ad, out var email);
        firma.YetkiliAdSoyad = string.IsNullOrWhiteSpace(ad) ? null : ad;
        firma.YetkiliEmail = string.IsNullOrWhiteSpace(email) ? null : email;
    }

    static void ResolveFirmaContact(SiparisFirma firma, out string adSoyad, out string email)
    {
        adSoyad = firma.YetkiliAdSoyad?.Trim() ?? "";
        email = firma.YetkiliEmail?.Trim() ?? "";

        if (ContactFieldNeedsSplit(adSoyad, email))
            SplitContactField(ref adSoyad, ref email);

        if (string.IsNullOrWhiteSpace(adSoyad) && string.IsNullOrWhiteSpace(email)
            && !string.IsNullOrWhiteSpace(firma.Yetkili))
        {
            SplitContactField(ref adSoyad, ref email, firma.Yetkili.Trim());
        }
        else if (string.IsNullOrWhiteSpace(adSoyad) && !string.IsNullOrWhiteSpace(email))
        {
            SplitContactField(ref adSoyad, ref email, email);
        }
    }

    static bool ContactFieldNeedsSplit(string adSoyad, string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;
        if (ContainsContactSeparator(email))
            return true;
        return string.IsNullOrWhiteSpace(adSoyad)
               && email.Contains('@', StringComparison.Ordinal)
               && email.Contains(' ', StringComparison.Ordinal);
    }

    static bool ContainsContactSeparator(string s) =>
        s.Contains('\u00B7', StringComparison.Ordinal)
        || s.Contains('·', StringComparison.Ordinal)
        || s.Contains(';', StringComparison.Ordinal)
        || s.Contains('|', StringComparison.Ordinal)
        || s.Contains(" . ", StringComparison.Ordinal);

    static void SplitContactField(ref string adSoyad, ref string email, string? combined = null)
    {
        var source = combined ?? email;
        if (string.IsNullOrWhiteSpace(source))
            return;

        var s = source.Trim();
        if (s.Contains(" . ", StringComparison.Ordinal))
        {
            var parts = s.Split(new[] { " . " }, StringSplitOptions.None);
            if (parts.Length >= 2)
            {
                if (string.IsNullOrWhiteSpace(adSoyad))
                    adSoyad = parts[0].Trim();
                email = parts[parts.Length - 1].Trim();
                return;
            }
        }

        var mail = ExtractEmailAddress(s);
        if (!string.IsNullOrWhiteSpace(mail))
        {
            email = mail;

            if (string.IsNullOrWhiteSpace(adSoyad))
            {
                var name = s.Replace(mail, "", StringComparison.Ordinal).Trim();
                name = TrimContactSeparators(name);
                if (!string.IsNullOrWhiteSpace(name))
                    adSoyad = name;
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(adSoyad))
            adSoyad = s;
    }

    static string TrimContactSeparators(string s) =>
        s.Trim(' ', '.', ',', ';', '·', '\u00B7', '|', '-');

    static string? ExtractEmailAddress(string s)
    {
        var at = s.IndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            return null;

        var start = at;
        while (start > 0)
        {
            var ch = s[start - 1];
            if (char.IsWhiteSpace(ch) || ch is '·' or '\u00B7' or ';' or '|')
                break;
            start--;
        }

        var end = at + 1;
        while (end < s.Length)
        {
            var ch = s[end];
            if (char.IsWhiteSpace(ch) || ch is '·' or '\u00B7' or ';' or '|')
                break;
            end++;
        }

        var mail = s.Substring(start, end - start).Trim();
        return mail.Contains('@', StringComparison.Ordinal) ? mail : null;
    }

    /// <summary>CSP grid hücresi — ilk eşleşen kolon adı.</summary>
    public static string? GridCellText(object? cells, params string[] columnNames)
    {
        foreach (var name in columnNames)
        {
            var text = ReadCellText(FindGridCell(cells, name));
            if (!string.IsNullOrWhiteSpace(text))
                return text.Trim();
        }

        return null;
    }

    /// <summary>CSP grid sayı kolonu — önce tip güvenli Value, sonra Text parse.</summary>
    public static double? GridCellDouble(object? cells, params string[] columnNames)
    {
        foreach (var name in columnNames)
        {
            var n = ReadCellDouble(FindGridCell(cells, name));
            if (n.HasValue)
                return n;
        }

        return null;
    }

    public static double? ParseGridDouble(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return null;

        s = s.Trim();

        if (s.Contains(','))
        {
            if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var trComma))
                return trComma;
        }

        var dotCount = 0;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '.')
                dotCount++;
        }
        if (dotCount >= 2)
        {
            if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var trMulti))
                return trMulti;
        }

        if (dotCount == 1)
        {
            var fracLen = s.Length - s.IndexOf('.') - 1;
            // Convert.ToString(10000.0) → "10000.00" — tr-TR bunu 1.000.000 sanır.
            if (fracLen == 1 || fracLen == 2)
            {
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var invDec))
                    return invDec;
            }
            // "10.000" gibi binlik ayraç
            else if (fracLen == 3)
            {
                if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var trThousands))
                    return trThousands;
            }
        }

        if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var tr))
            return tr;

        if (double.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var inv))
            return inv;

        return null;
    }

    /// <summary><c>dgSiparisDetaylari</c> satırından PDF kalemi.</summary>
    public static SiparisLineItem MapGridLine(object? cells)
    {
        var miktar = GridCellDouble(cells, "SiparisMiktari", "Miktar", "Alinacak", "TeklifMiktari");
        var birimFiyat = GridCellDouble(cells, "TeklifFiyati", "BirimFiyat", "TeklifVerilenBirimFiyat");
        var satirToplam = GridCellDouble(cells, "ToplamTutar");
        if (satirToplam == null && miktar != null && birimFiyat != null)
            satirToplam = miktar.Value * birimFiyat.Value;

        return new SiparisLineItem
        {
            Kod = GridCellText(cells, "KoduTEXT", "Kodu"),
            Tanim = GridCellText(cells, "MalzemeTanim"),
            TeknikTanim = GridCellText(cells, "MalzemeTeknikTanim"),
            Marka = GridCellText(cells, "Marka"),
            Model = GridCellText(cells, "Model"),
            Miktar = miktar,
            Birim = GridCellText(cells, "BirimText", "Birim"),
            BirimFiyat = birimFiyat,
            ParaBirimi = GridCellText(cells, "ParaBirimiTEXT", "ParaBirimi"),
            KdvYuzde = GridCellDouble(cells, "KDVOrani"),
            IskontoYuzde = GridCellDouble(cells, "Iskonto"),
            SatirToplam = satirToplam,
            TeslimTarihi = GridCellText(cells, "TeklifVerilenTeslimTarihi", "TeslimTarihi"),
            SatirAciklamasi = GridCellText(cells, "SiparisAciklama", "Aciklama"),
        };
    }

    static object? FindGridCell(object? cells, string columnName)
    {
        if (cells == null || string.IsNullOrEmpty(columnName))
            return null;

        if (cells is System.Collections.IEnumerable enumerable && !(cells is string))
        {
            foreach (var item in enumerable)
            {
                if (item == null)
                    continue;
                var name = ReadCellProperty(item, "Name");
                if (name != null && string.Equals(name, columnName, StringComparison.OrdinalIgnoreCase))
                    return item;
            }
        }

        return null;
    }

    static string? ReadCellText(object? cell)
    {
        var text = ReadCellProperty(cell, "Text");
        if (!string.IsNullOrWhiteSpace(text))
            return text;
        return ReadCellProperty(cell, "Value");
    }

    static string? ReadCellProperty(object? cell, string propertyName)
    {
        if (cell == null)
            return null;

        if (cell is IDictionary<string, object?> objMap &&
            TryDictionaryValue(objMap, propertyName, out var objVal))
            return ToTrimmedString(objVal);

        if (cell is IDictionary<string, string> strMap &&
            TryDictionaryValue(strMap, propertyName, out var strVal))
            return ToTrimmedString(strVal);

        dynamic c = cell;
        try
        {
            object? raw = propertyName switch
            {
                "Name" => c.Name,
                "Text" => c.Text,
                "Value" => c.Value,
                _ => null,
            };
            return ToTrimmedString(raw);
        }
        catch
        {
            return null;
        }
    }

    static bool TryDictionaryValue<T>(IDictionary<string, T> map, string key, out T value)
    {
        if (map.TryGetValue(key, out value!))
            return true;

        foreach (var kv in map)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }

        value = default!;
        return false;
    }

    static double? ReadCellDouble(object? cell)
    {
        if (cell == null)
            return null;

        if (cell is double d)
            return d;
        if (cell is float f)
            return f;
        if (cell is int i)
            return i;
        if (cell is long l)
            return l;
        if (cell is decimal m)
            return (double)m;

        if (cell is IDictionary<string, object?> map &&
            TryDictionaryValue(map, "Value", out var raw))
        {
            var n = ToNumber(raw);
            if (n.HasValue)
                return n;
        }

        dynamic c = cell;
        try
        {
            if (c.Value is double dv) return dv;
            if (c.Value is float fv) return fv;
            if (c.Value is int iv) return iv;
            if (c.Value is long lv) return lv;
            if (c.Value is decimal mv) return (double)mv;
        }
        catch
        {
            // ignore
        }

        return ParseGridDouble(ReadCellProperty(cell, "Value"))
               ?? ParseGridDouble(ReadCellProperty(cell, "Text"));
    }

    static double? ToNumber(object? raw)
    {
        if (raw == null)
            return null;
        if (raw is double d)
            return d;
        if (raw is float f)
            return f;
        if (raw is int i)
            return i;
        if (raw is long l)
            return l;
        if (raw is decimal m)
            return (double)m;
        return ParseGridDouble(ToTrimmedString(raw));
    }

    static string? ToTrimmedString(object? raw)
    {
        if (raw == null)
            return null;
        var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

    /// <summary>Sipariş genel para birimi — önce request, sonra kalemlerdeki <c>ParaBirimiTEXT</c>.</summary>
    public static string ResolveParaBirimi(SiparisExportRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.ParaBirimi))
            return request.ParaBirimi.Trim();

        foreach (var line in request.Lines)
        {
            var p = line.ParaBirimi?.Trim();
            if (!string.IsNullOrEmpty(p))
                return p;
        }

        return "—";
    }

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
    static byte[]? TryReadLogoBytes(string url, string? siteBaseUrl)
    {
        if (File.Exists(url))
            return File.ReadAllBytes(url);

        var underBase = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, url.TrimStart('/'));
        if (File.Exists(underBase))
            return File.ReadAllBytes(underBase);

        if (url.StartsWith("/", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(siteBaseUrl))
            return DownloadUrlBytes(CombineUrl(siteBaseUrl.TrimEnd('/'), url));

        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return DownloadUrlBytes(url);

        return null;
    }

    static byte[]? DownloadUrlBytes(string url)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            return client.GetByteArrayAsync(url).GetAwaiter().GetResult();
        }
        catch
        {
            return null;
        }
    }

    static string CombineUrl(string baseUrl, string relativePath) =>
        baseUrl + (relativePath.StartsWith('/') ? relativePath : "/" + relativePath);

    static string GuessImageMimeType(string url, byte[] bytes)
    {
        var ext = Path.GetExtension(url).ToLowerInvariant();
        if (ext == ".jpg" || ext == ".jpeg") return "image/jpeg";
        if (ext == ".gif") return "image/gif";
        if (ext == ".webp") return "image/webp";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            return "image/png";
        return "image/png";
    }

    static DateTime ToLocalCalendarDate(DateTime dt)
    {
        if (dt.Kind == DateTimeKind.Utc)
            dt = dt.ToLocalTime();
        return dt.Date;
    }
}
