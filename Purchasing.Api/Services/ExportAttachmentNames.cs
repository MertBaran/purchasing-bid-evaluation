using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>PDF/XLSX indirme dosya adı: Mukayese_{teklifGrupNo}_{yyyyMMdd}.ext</summary>
public static class ExportAttachmentNames
{
    public static string Build(ExportRequest request, string extension)
    {
        var grup = SanitizeFileSegment(request.TeklifGrupNo);
        var datePart = ResolveDatePart(request.DocumentDate);
        return $"Mukayese_{grup}_{datePart}.{extension}";
    }

    /// <summary>Sipariş PDF: <c>Siparis_{siparisNo}_{yyyyMMdd}.pdf</c></summary>
    public static string BuildSiparis(SiparisExportRequest request, string extension)
    {
        var seg = SanitizeFileSegment(request.SiparisNo);
        var datePart = request.DocumentDate.HasValue
            ? request.DocumentDate.Value.ToString("yyyyMMdd")
            : DateTime.Now.ToString("yyyyMMdd");
        return $"Siparis_{seg}_{datePart}.{extension}";
    }

    static string SanitizeFileSegment(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "Grup";
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s.Trim())
        {
            if (ch < 32 || ch is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*')
                continue;
            sb.Append(char.IsWhiteSpace(ch) ? '_' : ch);
        }

        var r = sb.ToString();
        if (r.Length == 0) return "Grup";
        return r.Length > 80 ? r[..80] : r;
    }

    static string ResolveDatePart(string? documentDateIso)
    {
        if (!string.IsNullOrWhiteSpace(documentDateIso) &&
            DateTime.TryParse(documentDateIso.Trim(), System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var d))
        {
            return d.ToString("yyyyMMdd");
        }

        return DateTime.Now.ToString("yyyyMMdd");
    }
}
