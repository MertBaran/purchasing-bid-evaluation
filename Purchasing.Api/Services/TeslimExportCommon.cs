using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services
{
    public static class TeslimExportCommon
    {
        public static readonly CultureInfo TurkishNumberCulture = CultureInfo.GetCultureInfo("tr-TR");

        public static string FormatDocumentDate(TeslimExportRequest request, DateTime fallback)
        {
            var d = request.DocumentDate ?? fallback;
            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);
        }

        public static bool HasText(string s) => !string.IsNullOrWhiteSpace(s);

        public static string Display(string s) =>
            string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

        public static string FmtDateOnly(string s)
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

            return t;
        }

        /// <summary>Teslim tarihi — saat dahil (dd.MM.yyyy HH:mm).</summary>
        public static string FmtDateTime(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "—";
            var t = s.Trim();

            if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
                || DateTimeOffset.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out dto)
                || DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dto))
                return dto.DateTime.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture);

            if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
                || DateTime.TryParse(t, TurkishNumberCulture, DateTimeStyles.None, out d)
                || DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.ToString("dd.MM.yyyy HH:mm", TurkishNumberCulture);

            return t;
        }

        /// <summary>Miktar — diğer PDF'lerle aynı: her zaman 2 ondalık (tr-TR N2).</summary>
        public static string FormatQty(double? v)
        {
            if (!v.HasValue) return "—";
            return v.Value.ToString("N2", TurkishNumberCulture);
        }

        public const int GridAciklamaMaxChars = 350;

        public static string DisplayCellText(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "—";
            var t = s.Trim();
            return t.Length <= GridAciklamaMaxChars ? t : t.Substring(0, GridAciklamaMaxChars);
        }

        /// <summary>Sipariş PDF ile aynı: <c>tanım - teknik tanım</c>.</summary>
        public static string FormatMalHizmetCinsi(string tanim, string teknikTanim, string marka = null, string model = null)
        {
            var t = (tanim ?? "").Trim();
            var tt = (teknikTanim ?? "").Trim();
            if (string.IsNullOrEmpty(t) && string.IsNullOrEmpty(tt))
                return "—";
            if (string.IsNullOrEmpty(t))
                return tt;
            if (string.IsNullOrEmpty(tt))
                return t;
            return t + " - " + tt;
        }

        /// <summary>Mal/hizmet kolonunda kod ayrı sütun değil: <c>kod - tanım - teknik</c>.</summary>
        public static string FormatMalHizmetWithKod(string kod, string tanim, string teknikTanim, string marka = null, string model = null)
        {
            var desc = FormatMalHizmetCinsi(tanim, teknikTanim);
            var k = (kod ?? "").Trim();
            if (string.IsNullOrEmpty(k))
                return desc;
            if (desc == "—")
                return k;
            return k + " - " + desc;
        }

        public static string FormatNameWithKod(string ad, string kod)
        {
            var a = (ad ?? "").Trim();
            var k = (kod ?? "").Trim();
            if (string.IsNullOrEmpty(a) && string.IsNullOrEmpty(k))
                return "";
            if (string.IsNullOrEmpty(k))
                return a;
            if (string.IsNullOrEmpty(a))
                return k;
            return a + " - " + k;
        }

        /// <summary>Depo: <c>ad - kod</c> (Depo Adı/Kodu etiketi ile uyumlu).</summary>
        public static string FormatDepoDisplay(string kod, string ad) => FormatNameWithKod(ad, kod);

        /// <summary>
        /// PdfSharp XTextFormatter ASCII tirelerde satır kırar; depo kodları (ALT-AMB-IZM-TZ) clip alanında kaybolabiliyor.
        /// </summary>
        public static string ForPdfSingleLine(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return s ?? "";
            return s.Trim().Replace("-", "\u2011");
        }

        public static string? GridCellText(object cells, params string[] columnNames)
        {
            foreach (var name in columnNames)
            {
                var text = ReadCellText(FindGridCell(cells, name));
                if (!string.IsNullOrWhiteSpace(text))
                    return text.Trim();
            }

            return null;
        }

        public static double? GridCellDouble(object cells, params string[] columnNames)
        {
            foreach (var name in columnNames)
            {
                var n = ReadCellDouble(FindGridCell(cells, name));
                if (n.HasValue)
                    return n;
            }

            return null;
        }

        public static TeslimLineItem MapGridLine(object cells)
        {
            // PDF miktarı: kaliteli miktar (kalite miktarlarının satır değeri)
            var miktar = GridCellDouble(cells, "KaliteliMiktar");
            return new TeslimLineItem
            {
                Kod = GridCellText(cells, "MalzemeKodu", "KoduTEXT", "Kodu"),
                Tanim = GridCellText(cells, "MalzemeTanim"),
                TeknikTanim = GridCellText(cells, "MalzemeTeknikTanim"),
                Marka = GridCellText(cells, "Marka"),
                Model = GridCellText(cells, "Model"),
                Miktar = miktar,
                Birim = GridCellText(cells, "Birim", "BirimText"),
                Aciklama = GridCellText(cells, "Aciklama"),
            };
        }

        public static string LoadDefaultLogoBase64()
        {
            try
            {
                var asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                var candidates = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? "", "asset", "logo.png"),
                    Path.Combine(asmDir ?? "", "asset", "logo.png"),
                    Path.Combine(asmDir ?? "", "..", "asset", "logo.png"),
                };
                foreach (var path in candidates)
                {
                    var full = Path.GetFullPath(path);
                    if (!File.Exists(full))
                        continue;
                    var bytes = File.ReadAllBytes(full);
                    if (bytes.Length == 0 || bytes.Length > 512 * 1024)
                        continue;
                    return "data:image/png;base64," + Convert.ToBase64String(bytes);
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        static object FindGridCell(object cells, string columnName)
        {
            if (cells == null || string.IsNullOrWhiteSpace(columnName))
                return null;

            if (cells is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                {
                    if (item == null) continue;
                    var nameProp = item.GetType().GetProperty("Name")
                                   ?? item.GetType().GetProperty("name");
                    var name = nameProp?.GetValue(item)?.ToString();
                    if (string.Equals(name, columnName, StringComparison.OrdinalIgnoreCase))
                        return item;
                }
            }

            return null;
        }

        static string ReadCellText(object cell)
        {
            if (cell == null) return null;
            var t = cell.GetType();
            var text = t.GetProperty("Text")?.GetValue(cell)
                       ?? t.GetProperty("text")?.GetValue(cell);
            if (text != null && !string.IsNullOrWhiteSpace(Convert.ToString(text)))
                return Convert.ToString(text);
            var value = t.GetProperty("Value")?.GetValue(cell)
                        ?? t.GetProperty("value")?.GetValue(cell);
            return value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        /// <summary>Önce Text (ekran), sonra Value — Talep/Sipariş ile aynı; "200.00" tr-TR hatasını önler.</summary>
        static double? ReadCellDouble(object cell)
        {
            if (cell == null) return null;

            var fromText = ParseGridDouble(ReadCellProperty(cell, "Text") ?? ReadCellProperty(cell, "text"));
            if (fromText.HasValue)
                return fromText;

            var t = cell.GetType();
            var value = t.GetProperty("Value")?.GetValue(cell)
                        ?? t.GetProperty("value")?.GetValue(cell);
            if (value == null) return null;
            if (value is double d) return d;
            if (value is float f) return f;
            if (value is decimal m) return (double)m;
            if (value is int i) return i;
            if (value is long l) return l;
            return ParseGridDouble(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        static string ReadCellProperty(object cell, string propName)
        {
            if (cell == null) return null;
            var p = cell.GetType().GetProperty(propName);
            var v = p?.GetValue(cell);
            return v == null ? null : Convert.ToString(v)?.Trim();
        }

        static double? ParseGridDouble(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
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

            // Convert.ToString(200.0) → "200.00" — tr-TR bunu binlik sanıp bozar; invariant kullan.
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

            if (dotCount >= 2)
            {
                if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var trMulti))
                    return trMulti;
            }

            if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var tr))
                return tr;

            if (double.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var inv))
                return inv;

            return null;
        }
    }
}
