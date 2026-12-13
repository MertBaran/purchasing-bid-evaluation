using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>Fatura PDF metin, tarih ve para gösterimi (fatura modülüne özel).</summary>
public static class FaturaExportCommon
{
    public static readonly CultureInfo TurkishNumberCulture = CultureInfo.GetCultureInfo("tr-TR");

    public static string FormatDocumentDate(FaturaExportRequest request, DateTime fallback)
    {
        var d = request.DocumentDate ?? fallback;
        return d.ToString("dd.MM.yyyy", TurkishNumberCulture);
    }

    public static bool HasText(string? s) => !string.IsNullOrWhiteSpace(s);

    public static string Display(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

    public const int GridAciklamaMaxChars = 350;

    /// <summary>Grid açıklama hücresi — 350 karaktere kadar, taşarsa satır kırılır.</summary>
    public static string DisplayCellText(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        var t = s.Trim();
        return t.Length <= GridAciklamaMaxChars ? t : t.Substring(0, GridAciklamaMaxChars);
    }

    public static string FirmaYetkiliAdSoyad(FaturaFirma firma)
    {
        if (HasText(firma.YetkiliAdSoyad)) return Display(firma.YetkiliAdSoyad);
        if (HasText(firma.Yetkili) && !firma.Yetkili!.Contains('@', StringComparison.Ordinal))
            return Display(firma.Yetkili);
        return "—";
    }

    public static string FirmaYetkiliEmail(FaturaFirma firma)
    {
        if (HasText(firma.YetkiliEmail)) return Display(firma.YetkiliEmail);
        if (HasText(firma.Yetkili) && firma.Yetkili!.Contains('@', StringComparison.Ordinal))
            return Display(firma.Yetkili);
        return "—";
    }

    /// <summary>Form tarih alanları — yalnızca <c>dd.MM.yyyy</c> (saat gösterilmez).</summary>
    public static string FmtDateOnly(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "—";
        var only = FmtDateOnlyRaw(s);
        return FaturaExportCommon.HasText(only) ? only! : "—";
    }

    static string? FmtDateOnlyRaw(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim();

        if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
            || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
            return dto.DateTime.ToString("dd.MM.yyyy", TurkishNumberCulture);

        if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
            || DateTime.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out d)
            || DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);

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

    /// <summary>Grid teslim / ödeme tarihi — saat varsa <c>dd.MM.yyyy HH:mm</c>.</summary>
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

    public static string ResolveParaBirimi(FaturaExportRequest request)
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

    /// <summary><c>tboxImageUrl</c> — Talep/Sipariş ile aynı (HTTP, site-relative, data URL, yerel dosya).</summary>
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
            if (fracLen == 1 || fracLen == 2)
            {
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var invDec))
                    return invDec;
            }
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

    /// <summary><c>dgFaturaDetaylari</c> satırından PDF kalemi.</summary>
    public static FaturaLineItem MapFaturaLine(object? cells)
    {
        var miktar = GridCellDouble(cells, "SiparisMiktari", "Miktar", "Alinacak", "TeklifMiktari");
        var birimFiyat = GridCellDouble(cells, "TeklifFiyati", "BirimFiyat", "TeklifVerilenBirimFiyat");
        double? satirToplam;
        if (miktar != null && birimFiyat != null)
            satirToplam = miktar.Value * birimFiyat.Value;
        else
            satirToplam = GridCellDouble(cells, "ToplamTutar");

        return new FaturaLineItem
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
            SatirAciklamasi = GridCellText(cells, "FaturaAciklama", "Aciklama"),
        };
    }

    /// <summary><c>dgOdemeTakvimi</c> satırı.</summary>
    public static FaturaOdemeTakvimiItem MapOdemeTakvimiLine(object? cells)
    {
        var sira = GridCellDouble(cells, "SiraNo");
        return new FaturaOdemeTakvimiItem
        {
            SiraNo = sira.HasValue ? (int?)Math.Round(sira.Value) : null,
            OdemeTarihi = GridCellText(cells, "OdemeTarihi"),
            Tutar = GridCellDouble(cells, "Tutar"),
            Aciklama = GridCellText(cells, "Aciklama"),
        };
    }

    static object? FindGridCell(object? cells, string columnName)
    {
        if (cells == null || string.IsNullOrEmpty(columnName))
            return null;

        if (cells is IEnumerable enumerable && !(cells is string))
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
            object? raw = null;
            if (propertyName == "Name")
                raw = c.Name;
            else if (propertyName == "Text")
                raw = c.Text;
            else if (propertyName == "Value")
                raw = c.Value;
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
}
