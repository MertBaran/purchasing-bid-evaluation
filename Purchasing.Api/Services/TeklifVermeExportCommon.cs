using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClosedXML.Excel;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

public static class TeklifVermeExportCommon
{
    public const string SheetName = "Teklif Formu";
    public const string SheetProtectionPassword = "Demo-Sheet";

    public const string PropExportGuid = "CSP_TeklifExportGuid";
    public const string PropBelgeNo = "CSP_BelgeNo";
    public const string PropExportUtc = "CSP_ExportUtc";
    public const string PropLineCount = "CSP_LineCount";
    public const string PropAllowEditOfferedQty = "CSP_AllowEditOfferedQty";
    public const string PropFirstDataRow = "CSP_FirstDataRow";
    public const string PropLastDataRow = "CSP_LastDataRow";

    public static readonly CultureInfo TurkishNumberCulture = CultureInfo.GetCultureInfo("tr-TR");
    public static readonly XLColor EditableFill = XLColor.FromArgb(255, 253, 231);
    public static readonly XLColor HeaderFill = XLColor.FromArgb(248, 250, 252);
    public static readonly XLColor BorderGray = XLColor.FromArgb(203, 213, 225);

    public enum Column
    {
        Tipi = 1,
        Kodu,
        Tanim,
        TeknikTanim,
        AnaGrubu,
        AltGrubu,
        Marka,
        Model,
        TalepMiktari,
        TeklifVerilenMiktar,
        Birim,
        TeklifVerilenBirimFiyat,
        ParaBirimi,
        KdvOrani,
        IskontoYuzde,
        ToplamTutar,
        KdvliToplam,
        IstenenTeslimTarihi,
        TeslimTarihi,
        Aciklama,
        TeklifAciklama,
    }

    public const int ColumnCount = 21;

    /// <summary>Alt toplam satırında hedef PB karşılığı tutar / PB etiketi.</summary>
    public const Column FooterEquivalentAmountCol = Column.IstenenTeslimTarihi;
    public const Column FooterEquivalentPbCol = Column.TeslimTarihi;

    /// <summary>Gizli kolonlar — kur tablosu ve hedef PB'ye çevrilmiş satır tutarları.</summary>
    public const int HiddenColumnConverted = 22;
    public const int HiddenColumnConvertedKdvli = 23;
    public const int HiddenColumnRatePb = 24;
    public const int HiddenColumnRateTry = 25;
    public const int HiddenColumnTargetPb = 26;
    public const int HiddenColumnLast = HiddenColumnTargetPb;
    public const int RateTableFirstRow = 2;
    public const int RateTableMaxRows = 12;

    public static readonly StringComparer CurrencyComparer = StringComparer.OrdinalIgnoreCase;

    public static readonly (Column Col, string Header)[] TableHeaders =
    {
        (Column.Tipi, "Tipi"),
        (Column.Kodu, "Kodu"),
        (Column.Tanim, "Tanım"),
        (Column.TeknikTanim, "Teknik Tanım"),
        (Column.AnaGrubu, "Ana Grubu"),
        (Column.AltGrubu, "Alt Grubu"),
        (Column.Marka, "Marka"),
        (Column.Model, "Model"),
        (Column.TalepMiktari, "Talep Miktarı"),
        (Column.TeklifVerilenMiktar, "Teklif Verilen Miktar"),
        (Column.Birim, "Birimi"),
        (Column.TeklifVerilenBirimFiyat, "Teklif Verilen Birim Fiyat"),
        (Column.ParaBirimi, "Para Birimi"),
        (Column.KdvOrani, "KDV Oranı (%)"),
        // (Column.IskontoYuzde, "İskonto (%)"),
        (Column.ToplamTutar, "Toplam Tutar"),
        (Column.KdvliToplam, "KDV'li Toplam"),
        (Column.IstenenTeslimTarihi, "İstenen Teslim Tarihi"),
        (Column.TeslimTarihi, "Teslim Tarihi"),
        (Column.Aciklama, "Açıklama"),
        (Column.TeklifAciklama, "Teklif Açıklama"),
    };

    public static IEnumerable<Column> EditableTableColumns(bool allowEditOfferedQty)
    {
        if (allowEditOfferedQty)
            yield return Column.TeklifVerilenMiktar;
        yield return Column.TeklifVerilenBirimFiyat;
        yield return Column.KdvOrani;
        // yield return Column.IskontoYuzde;
        yield return Column.TeslimTarihi;
        yield return Column.TeklifAciklama;
    }

    public static TeklifVermeExportMetadata CreateMetadata(TeklifVermeExportRequest request) =>
        new()
        {
            ExportGuid = Guid.NewGuid().ToString("N"),
            BelgeNo = (request.BelgeNo ?? "").Trim(),
            ExportUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            LineCount = request.Lines?.Count ?? 0,
            AllowEditOfferedQty = request.AllowEditOfferedQty,
        };

    public static string FormatOlusturmaTarihi(string? belgeTarihi)
    {
        if (string.IsNullOrWhiteSpace(belgeTarihi))
            return "";

        var s = belgeTarihi.Trim();
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
            || DateTime.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out d))
            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);

        return s;
    }

    public static string FormatTeklifGecerlilikTarihi(string? raw)
    {
        if (TryParseFormDateTimeToTurkeyWallClock(raw, out var dt))
            return dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        return Display(raw);
    }

    public static string ResolveFooterBelgeNo(TeklifVermeExportRequest request)
    {
        var docText = Display(request.DocTeklifVermeNoText);
        if (!string.IsNullOrEmpty(docText))
            return docText;
        return Display(request.BelgeNo);
    }

    public static string BuildPdfFileName(TeklifVermeExportRequest request)
    {
        var no = SanitizePdfFileSegment(request.BelgeNo);
        var docText = SanitizePdfFileSegment(request.DocTeklifVermeNoText);
        if (!string.IsNullOrEmpty(docText))
            return $"KaseliFiyatTeklif_{no}_{docText}.pdf";
        return $"KaseliFiyatTeklif_{no}.pdf";
    }

    public static string SanitizePdfFileSegment(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return "Teklif";
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s.Trim())
        {
            if (ch < 32 || ch is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*')
                continue;
            sb.Append(char.IsWhiteSpace(ch) ? '_' : ch);
        }

        var r = sb.ToString();
        return r.Length == 0 ? "Teklif" : r.Length > 80 ? r[..80] : r;
    }

    public const string DateTimeCellFormat = "dd.mm.yyyy hh:mm";
    public const string MaxDateFormula = "DATE(2100,12,31)";
    public const string MinDateFormula = "DATE(2000,1,1)";

    /// <summary>CSP grid / form tarih-saat → Excel'de Türkiye duvar saati (UTC ISO +3 saat kaymasını düzeltir).</summary>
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

    /// <summary>Grid hücresinden tarih-saat — önce <c>Value</c> (UTC olabilir), sonra <c>Text</c>.</summary>
    public static DateTime? ParseGridDateTime(object? cells, string columnName)
    {
        var cell = FindGridCell(cells, columnName);
        if (cell == null)
            return null;

        if (TryReadCellDateTime(cell, out var fromCell))
            return ToTurkeyWallClock(fromCell);

        var text = ReadCellText(cell);
        return TryParseFormDateTimeToTurkeyWallClock(text, out var fromText) ? fromText : null;
    }

    public static string? GridCellDateTimeText(object? cells, string columnName)
    {
        var dt = ParseGridDateTime(cells, columnName);
        if (!dt.HasValue)
            return GridCellText(cells, columnName);

        return dt.Value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
    }

    static bool TryReadCellDateTime(object? cell, out DateTime value)
    {
        value = default;
        if (cell == null)
            return false;

        if (cell is DateTime dt)
        {
            value = dt;
            return true;
        }

        if (cell is IDictionary<string, object> map &&
            TryDictionaryValue(map, "Value", out var raw))
        {
            if (raw is DateTime dtVal)
            {
                value = dtVal;
                return true;
            }

            if (raw is string s && TryParseFormDateTimeToTurkeyWallClock(s, out var parsed))
            {
                value = parsed;
                return true;
            }
        }

        dynamic c = cell;
        try
        {
            if (c.Value is DateTime dv)
            {
                value = dv;
                return true;
            }
        }
        catch
        {
            // Value okunamadı
        }

        return false;
    }

    public const double KurNoteRowHeight = 15;
    public const int GenelAciklamaRowCount = 3;

    public static void ApplyDecimalValidation(IXLRange range, string inputTitle, string inputMessage)
    {
        if (range.RangeAddress.NumberOfCells == 0)
            return;

        var dv = range.CreateDataValidation();
        dv.Decimal.Between(0, 999999999999.99);
        dv.IgnoreBlanks = true;
        dv.ShowInputMessage = true;
        dv.InputTitle = inputTitle;
        dv.InputMessage = inputMessage;
        dv.ShowErrorMessage = true;
        dv.ErrorTitle = "Geçersiz değer";
        dv.ErrorMessage = "Yalnızca sayısal değer girin.";
        dv.ErrorStyle = XLErrorStyle.Stop;
    }

    public static void ApplyPercentValidation(IXLRange range, string inputTitle, string inputMessage)
    {
        if (range.RangeAddress.NumberOfCells == 0)
            return;

        var dv = range.CreateDataValidation();
        dv.Decimal.Between(0, 100);
        dv.IgnoreBlanks = true;
        dv.ShowInputMessage = true;
        dv.InputTitle = inputTitle;
        dv.InputMessage = inputMessage;
        dv.ShowErrorMessage = true;
        dv.ErrorTitle = "Geçersiz değer";
        dv.ErrorMessage = "Yalnızca 0–100 arası sayı girin.";
        dv.ErrorStyle = XLErrorStyle.Stop;
    }

    public static void ApplyDateTimeValidation(IXLRange range)
    {
        if (range.RangeAddress.NumberOfCells == 0)
            return;

        range.Style.NumberFormat.Format = DateTimeCellFormat;

        var dv = range.CreateDataValidation();
        dv.Date.Between(new DateTime(2000, 1, 1), new DateTime(2100, 12, 31));
        dv.IgnoreBlanks = true;
        dv.ShowInputMessage = true;
        dv.InputTitle = "Teslim Tarihi";
        dv.InputMessage = "gg.aa.yyyy ss:dd formatında tarih ve saat girin.";
        dv.ShowErrorMessage = true;
        dv.ErrorTitle = "Geçersiz tarih";
        dv.ErrorMessage = "Geçerli bir tarih/saat girin (ör. 25.06.2026 14:30).";
        dv.ErrorStyle = XLErrorStyle.Stop;
    }

    public static void HideInactiveColumns(IXLWorksheet ws)
    {
        ws.Column((int)Column.IskontoYuzde).Hide();
    }

    public static void LockContentRange(IXLWorksheet ws, int lastRow)
    {
        if (lastRow < 1)
            return;

        ws.Range(1, 1, lastRow, HiddenColumnLast).Style.Protection.SetLocked(true);
    }

    public static void FinalizeEditableCells(
        IXLWorksheet ws,
        IXLRange teklifiSunanRange,
        IXLRange genelAciklamaRange,
        int firstDataRow,
        int lastDataRow,
        bool allowEditQty)
    {
        MarkEditable(teklifiSunanRange);
        MarkEditable(genelAciklamaRange);

        if (lastDataRow < firstDataRow)
            return;

        for (int r = firstDataRow; r <= lastDataRow; r++)
        {
            foreach (var col in EditableTableColumns(allowEditQty))
                MarkEditable(ws.Cell(r, (int)col));
        }
    }

    public static void ApplyStrictSheetProtection(IXLWorksheet ws, XLWorkbook wb)
    {
        ws.Protect(
            SheetProtectionPassword,
            XLProtectionAlgorithm.Algorithm.SHA512,
            XLSheetProtectionElements.SelectLockedCells | XLSheetProtectionElements.SelectUnlockedCells);

        // AllowedElements = izin verilenler. Structure listede yok → sayfa ekleme/silme kapalı.
        wb.Protect(
            SheetProtectionPassword,
            XLProtectionAlgorithm.Algorithm.SHA512,
            XLWorkbookProtectionElements.Windows);
    }

    public static void ApplyEditableValidations(IXLWorksheet ws, int firstDataRow, int lastDataRow, bool allowEditQty)
    {
        if (lastDataRow < firstDataRow)
            return;

        var qtyRange = ws.Range(firstDataRow, (int)Column.TeklifVerilenMiktar, lastDataRow,
            (int)Column.TeklifVerilenMiktar);
        ApplyDecimalValidation(qtyRange, "Teklif Verilen Miktar", "Yalnızca sayı girin (ör. 15 veya 15,5).");

        var priceRange = ws.Range(firstDataRow, (int)Column.TeklifVerilenBirimFiyat, lastDataRow,
            (int)Column.TeklifVerilenBirimFiyat);
        ApplyDecimalValidation(priceRange, "Birim Fiyat", "Yalnızca sayı girin (ör. 1250 veya 1250,50).");

        var kdvRange = ws.Range(firstDataRow, (int)Column.KdvOrani, lastDataRow, (int)Column.KdvOrani);
        ApplyPercentValidation(kdvRange, "KDV Oranı (%)", "0 ile 100 arasında sayı girin (ör. 20 veya 20,5).");

        // var iskontoRange = ws.Range(firstDataRow, (int)Column.IskontoYuzde, lastDataRow, (int)Column.IskontoYuzde);
        // ApplyPercentValidation(iskontoRange, "İskonto (%)", "0 ile 100 arasında sayı girin (ör. 10 veya 10,5).");

        var teslimRange = ws.Range(firstDataRow, (int)Column.TeslimTarihi, lastDataRow, (int)Column.TeslimTarihi);
        ApplyDateTimeValidation(teslimRange);
    }

    public static void FinalizeFooterRowHeights(IXLWorksheet ws, int firstRow, int lastRow)
    {
        if (lastRow < firstRow)
            return;

        for (int r = firstRow; r <= lastRow; r++)
        {
            if (IsKurNoteRow(ws, r))
            {
                ws.Row(r).Height = KurNoteRowHeight;
                continue;
            }

            ws.Row(r).AdjustToContents();
            var minHeight = EstimateWrappedRowHeight(ws, r);
            if (ws.Row(r).Height < minHeight)
                ws.Row(r).Height = minHeight;
        }
    }

    static double EstimateWrappedRowHeight(IXLWorksheet ws, int row)
    {
        const double defaultMin = 22;
        double maxNeeded = defaultMin;

        foreach (var cell in ws.Row(row).CellsUsed())
        {
            if (!cell.Style.Alignment.WrapText || cell.IsEmpty())
                continue;

            var text = cell.GetString();
            if (string.IsNullOrEmpty(text))
                continue;

            var colWidth = ws.Column(cell.Address.ColumnNumber).Width;
            if (colWidth <= 0)
                colWidth = 8.43;

            var fontSize = cell.Style.Font.FontSize > 0 ? cell.Style.Font.FontSize : 9;
            if (cell.Style.Font.Bold)
                fontSize += 0.75;

            var charsPerLine = Math.Max(1, (int)Math.Floor(colWidth * 1.05));
            var lines = Math.Max(1, (int)Math.Ceiling((double)text.Length / charsPerLine));
            var lineHeight = fontSize * 1.45 + 2;
            maxNeeded = Math.Max(maxNeeded, lines * lineHeight + 4);
        }

        return maxNeeded;
    }

    static bool IsKurNoteRow(IXLWorksheet ws, int row)
    {
        var text = ws.Cell(row, 1).GetString();
        return text.Contains("Döviz kuru satış", StringComparison.OrdinalIgnoreCase);
    }

    public static void StyleFooterCell(IXLCell cell, bool center = false, bool bold = false, bool money = false)
    {
        StyleBodyCell(cell, center);
        if (bold)
            cell.Style.Font.Bold = true;
        cell.Style.Alignment.WrapText = true;
        if (money)
            cell.Style.NumberFormat.Format = "#,##0.00";
    }

    public static string Display(object? value) =>
        value switch
        {
            null => "",
            string s => s.Trim(),
            double d => d.ToString("0.##", TurkishNumberCulture),
            _ => Convert.ToString(value, TurkishNumberCulture)?.Trim() ?? "",
        };

    public static string FormatQty(double? v) =>
        v.HasValue ? v.Value.ToString("0.##", TurkishNumberCulture) : "";

    public static string FormatMoney(double? v) =>
        v.HasValue ? v.Value.ToString("N2", TurkishNumberCulture) : "";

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

    public static string FormatMalHizmetCinsi(TeklifVermeLineItem line) =>
        FormatMalHizmetCinsi(line.Tanim, line.TeknikTanim);

    public static void SetQtyCell(IXLCell cell, double? v)
    {
        if (!v.HasValue)
        {
            cell.Clear();
            return;
        }

        cell.Value = v.Value;
        cell.Style.NumberFormat.Format = "General";
    }

    public static void SetMoneyCell(IXLCell cell, double? v)
    {
        if (!v.HasValue)
        {
            cell.Clear();
            return;
        }

        cell.Value = v.Value;
        cell.Style.NumberFormat.Format = "#,##0.00";
    }

    public static void StyleHeaderCell(IXLCell cell)
    {
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontSize = 9;
        cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        cell.Style.Fill.BackgroundColor = HeaderFill;
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.WrapText = true;
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = BorderGray;
    }

    public static void StyleBodyCell(IXLCell cell, bool center = false)
    {
        cell.Style.Font.FontSize = 9;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        cell.Style.Alignment.WrapText = true;
        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.OutsideBorderColor = BorderGray;
        cell.Style.Alignment.Horizontal = center
            ? XLAlignmentHorizontalValues.Center
            : XLAlignmentHorizontalValues.Left;
    }

    public static void MarkEditable(IXLCell cell)
    {
        cell.Style.Protection.SetLocked(false);
        cell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        cell.Style.Fill.BackgroundColor = EditableFill;
    }

    public static void MarkEditable(IXLRange range)
    {
        range.Style.Protection.SetLocked(false);
        range.Style.Fill.PatternType = XLFillPatternValues.Solid;
        range.Style.Fill.BackgroundColor = EditableFill;
    }

    public static string NormalizeCurrency(string? code, string fallback = "TRY")
    {
        var s = (code ?? "").Trim().ToUpperInvariant();
        if (s is "" or "TL")
            return "TRY";
        return string.IsNullOrEmpty(s) ? fallback : s;
    }

    public static string ResolveTargetCurrency(TeklifVermeExportRequest request) =>
        NormalizeCurrency(request.DipToplamParaBirimi);

    public static IReadOnlyList<string> GetLineCurrencies(TeklifVermeExportRequest request)
    {
        var target = ResolveTargetCurrency(request);
        var set = new HashSet<string>(CurrencyComparer);
        foreach (var line in request.Lines)
        {
            var pb = NormalizeCurrency(line.ParaBirimi, target);
            set.Add(pb);
        }

        return set.OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    public static Dictionary<string, double> BuildTryKuruMap(TeklifVermeExportRequest request)
    {
        var map = new Dictionary<string, double>(CurrencyComparer) { ["TRY"] = 1d };

        var exchangeRates = request.ExchangeRates ?? new List<TeklifVermeExchangeRate>();
        foreach (var rate in exchangeRates)
        {
            var pb = NormalizeCurrency(rate.ParaBirimi);
            if (pb == "TRY")
            {
                map["TRY"] = 1d;
                continue;
            }

            if (rate.TryKuru > 0)
                map[pb] = rate.TryKuru;
        }

        return map;
    }

    public static bool NeedsCurrencyConversion(TeklifVermeExportRequest request)
    {
        var target = ResolveTargetCurrency(request);
        var lineCurrencies = GetLineCurrencies(request);
        return lineCurrencies.Count > 1 || lineCurrencies.Any(pb => !CurrencyComparer.Equals(pb, target));
    }

    public static string? FormatKurNote(TeklifVermeExportRequest request)
    {
        if (!NeedsCurrencyConversion(request))
            return null;

        var map = BuildTryKuruMap(request);
        var parts = map
            .Where(kv => !CurrencyComparer.Equals(kv.Key, "TRY") && kv.Value > 0)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{kv.Key} {kv.Value.ToString("N2", TurkishNumberCulture)}")
            .ToList();

        if (parts.Count == 0)
            return null;

        var seg = string.Join(" ", parts);
        var date = FormatKurTarihi(request.KurTarihi);
        return string.IsNullOrEmpty(date)
            ? $"Döviz kuru satış: {seg}."
            : $"Döviz kuru satış: {seg} ({date} tarihli).";
    }

    public static string FormatKurTarihi(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        var s = raw.Trim();
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
            || DateTime.TryParse(s, TurkishNumberCulture, DateTimeStyles.None, out d))
            return d.ToString("dd.MM.yyyy", TurkishNumberCulture);

        return s;
    }

    public static bool TryValidateExchangeRates(TeklifVermeExportRequest request, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (!NeedsCurrencyConversion(request))
            return true;

        var map = BuildTryKuruMap(request);
        var target = ResolveTargetCurrency(request);

        if (!map.ContainsKey(target) || map[target] <= 0)
        {
            errorMessage = $"dipToplamParaBirimi ({target}) için geçerli kur gerekli (exchangeRates).";
            return false;
        }

        foreach (var pb in GetLineCurrencies(request))
        {
            if (!map.ContainsKey(pb) || map[pb] <= 0)
            {
                errorMessage = $"Satır para birimi {pb} için kur bulunamadı; exchangeRates içinde tryKuru gönderin.";
                return false;
            }
        }

        return true;
    }

    /// <summary>CSP grid: <c>row.Cells</c> → Name ile bul → Text / Value.</summary>
    public static string? GridCellText(object? cells, string columnName) =>
        ReadCellText(FindGridCell(cells, columnName));

    public static double? GridCellDouble(object? cells, string columnName) =>
        ReadCellDouble(FindGridCell(cells, columnName));

    public static double? ParseGridDouble(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return null;

        s = s.Trim();
        if (double.TryParse(s, NumberStyles.Any, TurkishNumberCulture, out var tr))
            return tr;

        if (double.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var inv))
            return inv;

        return null;
    }

    static object? FindGridCell(object? cells, string columnName)
    {
        if (cells == null || string.IsNullOrEmpty(columnName))
            return null;

        if (cells is IEnumerable enumerable && cells is not string)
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
        try { return c.GetCell(columnName); } catch { /* ignore */ }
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

        return ParseGridDouble(ReadCellProperty(cell, "Text"))
               ?? ParseGridDouble(ReadCellProperty(cell, "Value"));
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
}
