using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

public static class TeklifVermeExcelMetadataReader
{
    public static bool TryRead(Stream stream, out TeklifVermeExportMetadata? metadata, out string? errorMessage)
    {
        metadata = null;
        errorMessage = null;

        try
        {
            using var wb = new XLWorkbook(stream);
            metadata = ReadFromWorkbook(wb);
            if (metadata == null)
            {
                errorMessage = "Excel dosyasında CSP metadata bulunamadı.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static TeklifVermeExportMetadata? ReadFromWorkbook(XLWorkbook wb)
    {
        var props = wb.CustomProperties;
        var guid = GetProp(props, TeklifVermeExportCommon.PropExportGuid);
        var belgeNo = GetProp(props, TeklifVermeExportCommon.PropBelgeNo);
        if (string.IsNullOrWhiteSpace(guid) && string.IsNullOrWhiteSpace(belgeNo))
            return null;

        _ = int.TryParse(GetProp(props, TeklifVermeExportCommon.PropLineCount),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var lineCount);
        _ = bool.TryParse(GetProp(props, TeklifVermeExportCommon.PropAllowEditOfferedQty),
            out var allowEditQty);
        _ = int.TryParse(GetProp(props, TeklifVermeExportCommon.PropFirstDataRow),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var firstDataRow);
        _ = int.TryParse(GetProp(props, TeklifVermeExportCommon.PropLastDataRow),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var lastDataRow);

        return new TeklifVermeExportMetadata
        {
            ExportGuid = guid ?? "",
            BelgeNo = belgeNo ?? "",
            ExportUtc = GetProp(props, TeklifVermeExportCommon.PropExportUtc) ?? "",
            LineCount = lineCount,
            AllowEditOfferedQty = allowEditQty,
            FirstDataRow = firstDataRow,
            LastDataRow = lastDataRow,
        };
    }

    static string? GetProp(IXLCustomProperties props, string name)
    {
        foreach (var prop in props)
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                return prop.Value?.ToString()?.Trim();
        }

        return null;
    }
}

public static class TeklifVermeMetadataVerifier
{
    public static TeklifVermeVerifyResult Compare(
        TeklifVermeExportMetadata? fileMetadata,
        TeklifVermeExportMetadata? lastExport)
    {
        var checks = new List<TeklifVermeVerifyCheck>();

        bool hasMeta = fileMetadata != null
                       && !string.IsNullOrWhiteSpace(fileMetadata.ExportGuid);
        checks.Add(new TeklifVermeVerifyCheck
        {
            Name = "MetadataVar",
            Ok = hasMeta,
            Message = hasMeta ? null : "Dosyada CSP metadata yok (yapıştırılmış kopya olabilir).",
        });

        bool hasLast = lastExport != null;
        checks.Add(new TeklifVermeVerifyCheck
        {
            Name = "SonExportKaydi",
            Ok = hasLast,
            Message = hasLast ? null : "Sunucuda henüz export kaydı yok; önce Excel üretin.",
        });

        bool guidOk = hasMeta && hasLast
                      && string.Equals(fileMetadata!.ExportGuid, lastExport!.ExportGuid,
                          StringComparison.OrdinalIgnoreCase);
        checks.Add(new TeklifVermeVerifyCheck
        {
            Name = "ExportGuid",
            Ok = guidOk,
            Message = guidOk
                ? null
                : $"Guid uyuşmuyor (dosya: {fileMetadata?.ExportGuid ?? "—"}, son: {lastExport?.ExportGuid ?? "—"}).",
        });

        bool belgeOk = hasMeta && hasLast
                       && string.Equals(fileMetadata!.BelgeNo, lastExport!.BelgeNo,
                           StringComparison.OrdinalIgnoreCase);
        checks.Add(new TeklifVermeVerifyCheck
        {
            Name = "BelgeNo",
            Ok = belgeOk,
            Message = belgeOk
                ? null
                : $"Belge no uyuşmuyor (dosya: {fileMetadata?.BelgeNo ?? "—"}, son: {lastExport?.BelgeNo ?? "—"}).",
        });

        bool lineOk = hasMeta && hasLast && fileMetadata!.LineCount == lastExport!.LineCount;
        checks.Add(new TeklifVermeVerifyCheck
        {
            Name = "LineCount",
            Ok = lineOk,
            Message = lineOk
                ? null
                : $"Satır sayısı uyuşmuyor (dosya: {fileMetadata?.LineCount}, son: {lastExport?.LineCount}).",
        });

        bool match = checks.All(c => c.Ok);
        return new TeklifVermeVerifyResult
        {
            Match = match,
            Summary = match ? "UYUŞUYOR" : "UYUŞMUYOR",
            FileMetadata = fileMetadata,
            LastExportMetadata = lastExport,
            Checks = checks,
        };
    }
}
