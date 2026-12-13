using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services
{

    /// <summary>Şirket İçi İhtiyaç Formu tablo kolonları.</summary>
    public enum TalepPdfColumn
    {
        Sira,
        Kodu,
        MalHizmetCinsi,
        Miktar,
        Birim,
        StokMiktari,
        TeslimAmbari,
    }

    /// <summary>Görünür kolonlar ve genişlikleri.</summary>
    public sealed class TalepPdfTableLayout
    {
        public TalepPdfColumn[] Columns { get; }
        public double[] Widths { get; }
        public string[] Headers { get; }

        TalepPdfTableLayout(TalepPdfColumn[] columns, double[] widths, string[] headers)
        {
            Columns = columns;
            Widths = widths;
            Headers = headers;
        }

        public static TalepPdfTableLayout Build(IReadOnlyList<TalepLineItem> lines, double contentWidth)
        {
            _ = lines;
            double ratioSum = 0;
            foreach (var def in ColumnDefs)
                ratioSum += def.Ratio;

            var widths = new double[ColumnDefs.Length];
            var headers = new string[ColumnDefs.Length];
            var columns = new TalepPdfColumn[ColumnDefs.Length];
            for (int i = 0; i < ColumnDefs.Length; i++)
            {
                var def = ColumnDefs[i];
                columns[i] = def.Column;
                widths[i] = contentWidth * def.Ratio / ratioSum;
                headers[i] = def.Header;
            }

            return new TalepPdfTableLayout(columns, widths, headers);
        }

        readonly struct ColumnDef
        {
            public TalepPdfColumn Column { get; }
            public string Header { get; }
            public double Ratio { get; }

            public ColumnDef(TalepPdfColumn column, string header, double ratio)
            {
                Column = column;
                Header = header;
                Ratio = ratio;
            }
        }

        static readonly ColumnDef[] ColumnDefs =
        {
            new(TalepPdfColumn.Sira, "SIRA", 0.05),
            new(TalepPdfColumn.Kodu, "KODU", 0.12),
            new(TalepPdfColumn.MalHizmetCinsi, "MAL/HİZMET CİNSİ", 0.38),
            new(TalepPdfColumn.Miktar, "MİKTAR", 0.09),
            new(TalepPdfColumn.Birim, "BİRİM", 0.09),
            // new(TalepPdfColumn.StokMiktari, "STOK MİKTARI", 0.11),
            // new(TalepPdfColumn.TeslimAmbari, "TESLİM AMBARI", 0.16),
        };
    }

    /// <summary>Talep PDF metin, tarih ve para gösterimi (tr-TR). CSP’ye tek başına kopyalanabilir.</summary>
    public static class TalepExportCommon
    {
        public static readonly CultureInfo TurkishNumberCulture = CultureInfo.GetCultureInfo("tr-TR");

        public static string FormatDocumentDate(TalepExportRequest request) =>
            FmtLineDate(request.DocumentDate);

        /// <summary><c>tboxImageUrl</c> vb. — HTTP(S), site-relative (<c>/apps/...</c>) veya yerel dosya yolu.</summary>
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
            return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
        }

        /// <summary>DocumentMetadata: önce <c>Value</c>, sonra <c>Text</c>; yoksa <paramref name="fallback"/> ISO tarih.</summary>
        public static string ResolveDocumentDate(object? controlValue, object? controlText, DateTime fallback) =>
            ParseControlDateToIso(controlValue)
            ?? ParseControlDateToIso(controlText)
            ?? FormatControlDateIso(fallback);

        public static string FormatControlDateIso(DateTime dt) =>
            ToLocalCalendarDate(dt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string? ParseControlDateToIso(object? raw)
        {
            if (raw == null) return null;
            if (raw is DateTime dt)
                return FormatControlDateIso(dt);
            if (raw is string s && !string.IsNullOrWhiteSpace(s))
            {
                if (DateTime.TryParse(s.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
                    || DateTime.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out d))
                    return FormatControlDateIso(d);
            }

            return null;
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
            if (ext is ".jpg" or ".jpeg") return "image/jpeg";
            if (ext is ".gif") return "image/gif";
            if (ext is ".webp") return "image/webp";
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

        public static string FmtLineDate(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "—";
            if (DateTime.TryParse(s.Trim(), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var d))
                return ToLocalCalendarDate(d).ToString("dd.MM.yyyy", TurkishNumberCulture);
            if (DateTime.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out var d2))
                return ToLocalCalendarDate(d2).ToString("dd.MM.yyyy", TurkishNumberCulture);
            return s.Trim();
        }

        /// <summary>İstenen teslim tarihi vb. — Türkiye duvar saati <c>dd.MM.yyyy HH:mm</c>.</summary>
        public static string FmtLineDateTime(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "—";
            var t = s.Trim();

            if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
                || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
                || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
            {
                var turkey = TimeZoneInfo.ConvertTime(dto, GetTurkeyTimeZone());
                return turkey.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture);
            }

            if (TryParseFormDateTimeToTurkeyWallClock(t, out var wall))
                return wall.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture);

            return t;
        }

        /// <summary>CSP form tarih-saat → Türkiye duvar saati (UTC ISO +3 saat kaymasını düzeltir).</summary>
        public static bool TryParseFormDateTimeToTurkeyWallClock(string? raw, out DateTime wallClock)
        {
            wallClock = default;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            var s = raw.Trim();
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                || DateTime.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out dt)
                || DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                wallClock = ToTurkeyWallClock(dt);
                return true;
            }

            return false;
        }

        public static DateTime ToTurkeyWallClock(DateTime dt) =>
            dt.Kind switch
            {
                DateTimeKind.Utc => TimeZoneInfo.ConvertTimeFromUtc(dt, GetTurkeyTimeZone()),
                DateTimeKind.Local => TimeZoneInfo.ConvertTime(dt, GetTurkeyTimeZone()),
                _ => dt,
            };

        static TimeZoneInfo GetTurkeyTimeZone()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
            }
            catch (TimeZoneNotFoundException)
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
                }
                catch (TimeZoneNotFoundException)
                {
                    return TimeZoneInfo.CreateCustomTimeZone(
                        "Turkey",
                        TimeSpan.FromHours(3),
                        "Turkey",
                        "Turkey");
                }
            }
        }

        public static string? ParseControlDateTimeToIso(object? raw)
        {
            if (raw == null) return null;
            if (raw is DateTimeOffset dto)
                return dto.ToString("o", CultureInfo.InvariantCulture);
            if (raw is DateTime dt)
                return dt.ToString("o", CultureInfo.InvariantCulture);
            if (raw is string s && !string.IsNullOrWhiteSpace(s))
            {
                if (DateTimeOffset.TryParse(s.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dto)
                    || DateTimeOffset.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out dto))
                    return dto.ToString("o", CultureInfo.InvariantCulture);
                if (TryParseFormDateTimeToTurkeyWallClock(s, out var wall))
                    return wall.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            }

            return null;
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

        /// <summary>PDF miktar kolonu — her zaman tr-TR virgüllü ondalık (ör. 5 → "5,00").</summary>
        public static string FormatMiktar(double? v) =>
            v.HasValue ? v.Value.ToString("N2", TurkishNumberCulture) : "—";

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

        public static string FormatMalHizmetCinsi(TalepLineItem line) =>
            FormatMalHizmetCinsi(line.Tanimi, line.TeknikTanim);

        public static string Display(string? s) =>
            string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

        /// <summary>CSP grid: <c>row.Cells</c> → Name ile bul → yalnızca <c>Text</c>.</summary>
        public static string? GridCellText(object? cells, string columnName) =>
            ReadCellText(FindGridCell(cells, columnName));

        /// <summary>CSP grid sayı kolonları — önce Text (ekranda görünen), sonra Value parse.</summary>
        public static double? GridCellDouble(object? cells, string columnName) =>
            ReadCellDouble(FindGridCell(cells, columnName));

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

            var normalized = NormalizeTurkishThousandsWithDotDecimal(s);
            if (!string.Equals(normalized, s, StringComparison.Ordinal)
                && double.TryParse(normalized, NumberStyles.Any, TurkishNumberCulture, out var trNormalized))
                return trNormalized;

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

        /// <summary>CSP Value bazen <c>1.115.20</c> gönderir; son noktayı ondalık virgüle çevirir.</summary>
        static string NormalizeTurkishThousandsWithDotDecimal(string s)
        {
            if (s.Contains(',') || !s.Contains('.'))
                return s;

            var lastDot = s.LastIndexOf('.');
            var fracLen = s.Length - lastDot - 1;
            if (fracLen is not (1 or 2))
                return s;

            var dotCount = 0;
            for (var i = 0; i < s.Length; i++)
            {
                if (s[i] == '.')
                    dotCount++;
            }

            if (dotCount < 2)
                return s;

            return s[..lastDot] + "," + s[(lastDot + 1)..];
        }

        static object? FindGridCell(object? cells, string columnName)
        {
            if (cells == null || string.IsNullOrEmpty(columnName))
                return null;

            if (cells is System.Collections.IEnumerable enumerable && cells is not string)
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

            dynamic c = cells;
            try { return c.GetCell(columnName); } catch { }
            return null;
        }

        static string? ReadCellText(object? cell) => ReadCellProperty(cell, "Text");

        static string? ReadCellProperty(object? cell, string propertyName)
        {
            if (cell == null)
                return null;

            if (cell is IDictionary<string, object> objMap &&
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

        static double? ReadCellDouble(object? cell)
        {
            if (cell == null)
                return null;

            if (cell is double d) return d;
            if (cell is float f) return f;
            if (cell is int i) return i;
            if (cell is long l) return l;
            if (cell is decimal m) return (double)m;

            var fromText = ParseGridDouble(ReadCellProperty(cell, "Text"));
            if (fromText.HasValue)
                return fromText;

            if (cell is IDictionary<string, object> map &&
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
                // Value okunamadı
            }

            return ParseGridDouble(ReadCellProperty(cell, "Value"));
        }

        static double? ToNumber(object? raw)
        {
            if (raw is double d) return d;
            if (raw is float f) return f;
            if (raw is int i) return i;
            if (raw is long l) return l;
            if (raw is decimal m) return (double)m;
            return ParseGridDouble(ToTrimmedString(raw));
        }

        static bool TryDictionaryValue<T>(IDictionary<string, T> map, string key, out T? value)
        {
            if (map.TryGetValue(key, out value))
                return true;

            foreach (var pair in map)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    value = pair.Value;
                    return true;
                }
            }

            value = default;
            return false;
        }

        static string? ToTrimmedString(object? value)
        {
            if (value == null) return null;
            if (value is string s)
                return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            var t = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            return string.IsNullOrEmpty(t) ? null : t;
        }

        public static string FormatSartname(bool? b) =>
            !b.HasValue ? "—" : b.Value ? "Evet" : "Hayır";

        /// <summary>Tablo hücresi — sola hizalı metin.</summary>
        public static string TableCellText(TalepPdfColumn column, TalepLineItem line, int sira)
        {
            return column switch
            {
                TalepPdfColumn.Sira => sira.ToString(),
                TalepPdfColumn.Kodu => Display(line.Kodu),
                TalepPdfColumn.MalHizmetCinsi => FormatMalHizmetCinsi(line),
                TalepPdfColumn.TeslimAmbari => Display(line.TeslimAmbari),
                _ => "",
            };
        }

        /// <summary>Tablo hücresi — ortalanmış sayı/metin.</summary>
        public static string TableCellCentered(TalepPdfColumn column, TalepLineItem line)
        {
            return column switch
            {
                TalepPdfColumn.Miktar => FormatMiktar(line.TalepMiktari),
                TalepPdfColumn.Birim => Display(line.Birim),
                TalepPdfColumn.StokMiktari => FormatMiktar(line.StokMiktari),
                _ => "",
            };
        }

        public static bool IsCenteredTableColumn(TalepPdfColumn column) =>
            column is TalepPdfColumn.Sira
                or TalepPdfColumn.Miktar
                or TalepPdfColumn.Birim
                or TalepPdfColumn.StokMiktari;
    }
}
