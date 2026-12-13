using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

public static class TeklifVermeExcelContentValidator
{
    const double QtyTolerance = 0.0001;

    public static TeklifVermeContentValidationResult Validate(XLWorkbook wb, TeklifVermeExportMetadata metadata)
    {
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var firstRow = metadata.FirstDataRow > 0
            ? metadata.FirstDataRow
            : ResolveFirstDataRow(ws);
        var lastRow = metadata.LastDataRow > 0
            ? metadata.LastDataRow
            : firstRow + Math.Max(0, metadata.LineCount - 1);

        var issues = new List<TeklifVermeContentIssue>();
        if (lastRow >= firstRow)
        {
            for (int r = firstRow; r <= lastRow; r++)
            {
                var kodu = ws.Cell(r, (int)TeklifVermeExportCommon.Column.Kodu).GetString().Trim();

                if (metadata.AllowEditOfferedQty
                    && TryGetQty(ws, r, TeklifVermeExportCommon.Column.TalepMiktari, out var talep)
                    && TryGetQty(ws, r, TeklifVermeExportCommon.Column.TeklifVerilenMiktar, out var teklif)
                    && !NearlyEqual(talep, teklif))
                {
                    issues.Add(new TeklifVermeContentIssue
                    {
                        Row = r,
                        Kodu = kodu,
                        Code = "MiktarFarki",
                        Message =
                            $"Satır {r} ({FormatKodu(kodu)}): Teklif verilen miktar ({FormatQty(teklif)}), talep miktarından ({FormatQty(talep)}) farklı.",
                    });
                }

                if (TryGetDateTime(ws, r, TeklifVermeExportCommon.Column.IstenenTeslimTarihi, out var istenen)
                    && TryGetDateTime(ws, r, TeklifVermeExportCommon.Column.TeslimTarihi, out var teslim)
                    && teslim > istenen)
                {
                    issues.Add(new TeklifVermeContentIssue
                    {
                        Row = r,
                        Kodu = kodu,
                        Code = "GecTeslim",
                        Message =
                            $"Satır {r} ({FormatKodu(kodu)}): Teslim tarihi ({FormatDate(teslim)}), istenen teslim tarihinden ({FormatDate(istenen)}) ileri.",
                    });
                }
            }
        }

        return new TeklifVermeContentValidationResult
        {
            Ok = issues.Count == 0,
            Summary = BuildSummary(issues),
            UserMessage = BuildUserMessage(issues),
            Issues = issues,
        };
    }

    public static string BuildSummary(IReadOnlyList<TeklifVermeContentIssue> issues)
    {
        if (issues.Count == 0)
            return "İş kuralı uyarısı yok.";

        return issues.Count == 1
            ? "1 satırda iş kuralı uyarısı var."
            : $"{issues.Count} satırda iş kuralı uyarısı var.";
    }

    public static string BuildUserMessage(IReadOnlyList<TeklifVermeContentIssue> issues)
    {
        if (issues.Count == 0)
            return string.Empty;

        var sb = new StringBuilder();
        foreach (var issue in issues)
        {
            sb.Append("• ");
            sb.AppendLine(issue.Message);
        }

        sb.AppendLine();
        sb.Append("Kaydetmeye devam etmek istiyor musunuz?");
        return sb.ToString();
    }

    static int ResolveFirstDataRow(IXLWorksheet ws)
    {
        foreach (var cell in ws.CellsUsed(c =>
                     c.GetString().Trim().Equals("Tipi", StringComparison.OrdinalIgnoreCase)))
        {
            return cell.Address.RowNumber + 1;
        }

        return 9;
    }

    static bool TryGetQty(IXLWorksheet ws, int row, TeklifVermeExportCommon.Column col, out double value)
    {
        value = 0;
        var cell = ws.Cell(row, (int)col);
        if (cell.IsEmpty())
            return false;

        if (cell.TryGetValue(out double d))
        {
            value = d;
            return true;
        }

        var s = cell.GetString().Trim();
        return double.TryParse(s, NumberStyles.Any, TeklifVermeExportCommon.TurkishNumberCulture, out value)
               || double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }

    static bool TryGetDateTime(IXLWorksheet ws, int row, TeklifVermeExportCommon.Column col, out DateTime value)
    {
        value = default;
        var cell = ws.Cell(row, (int)col);
        if (cell.IsEmpty())
            return false;

        if (cell.TryGetValue(out DateTime dt))
        {
            value = dt;
            return true;
        }

        if (cell.TryGetValue(out double serial) && serial > 0)
        {
            try
            {
                value = DateTime.FromOADate(serial);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        var s = cell.GetString().Trim();
        return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out value)
               || DateTime.TryParse(s, TeklifVermeExportCommon.TurkishNumberCulture, DateTimeStyles.None, out value);
    }

    static bool NearlyEqual(double a, double b) => Math.Abs(a - b) <= QtyTolerance;

    static string FormatKodu(string kodu) => string.IsNullOrWhiteSpace(kodu) ? "—" : kodu;

    static string FormatQty(double v) => v.ToString("0.##", TeklifVermeExportCommon.TurkishNumberCulture);

    static string FormatDate(DateTime dt) =>
        dt.ToString(TeklifVermeExportCommon.DateTimeCellFormat, TeklifVermeExportCommon.TurkishNumberCulture);
}
