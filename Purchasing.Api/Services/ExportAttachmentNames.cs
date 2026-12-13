using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>Export dosya adları — belge no içinde tarih olduğu için ayrı datePart yok; guid metadata ile aynı olmalı.</summary>
public static class ExportAttachmentNames
{
    /// <summary>API indirme: <c>Mukayese_{teklifGrupNo}_{guid}.ext</c></summary>
    public static string Build(ExportRequest request, string extension) =>
        Build(request, extension, Guid.NewGuid().ToString("N"));

    /// <summary>API indirme — export oturumu guid'i ile.</summary>
    public static string Build(ExportRequest request, string extension, string exportGuid)
    {
        var grup = SanitizeFileSegment(request.TeklifGrupNo);
        var guid = NormalizeGuidN(exportGuid);
        var ext = extension.TrimStart('.');
        return $"Mukayese_{grup}_{guid}.{ext}";
    }

    /// <summary>DM / flow: <c>Mukayese_{X|P|W}_{teklifGrupNo}_{guid}.ext</c></summary>
    public static string BuildMukayeseFlowFileName(
        string formatCode,
        string teklifGrupNo,
        string exportGuid,
        string extension)
    {
        var grup = SanitizeFileSegment(teklifGrupNo);
        var guid = NormalizeGuidN(exportGuid);
        var ext = extension.TrimStart('.');
        var code = SanitizeFileSegment(formatCode);
        return $"Mukayese_{code}_{grup}_{guid}.{ext}";
    }

    /// <summary>Teklif verme Excel: <c>Teklif_{belgeNo}_{guid}.xlsx</c> — guid = metadata.ExportGuid.</summary>
    public static string BuildTeklifVerme(TeklifVermeExportRequest request, string exportGuid, string extension)
    {
        var seg = SanitizeFileSegment(request.BelgeNo);
        var guid = NormalizeGuidN(exportGuid);
        var ext = extension.TrimStart('.');
        return $"Teklif_{seg}_{guid}.{ext}";
    }

    public static string BuildTeklifIsteme(TeklifVermeExportRequest request, string exportGuid)
    {
        var seg = SanitizeFileSegment(request.BelgeNo);
        var guid = NormalizeGuidN(exportGuid);
        return $"{seg}_{guid}.pdf";
    }

    /// <summary>Sipariş PDF: <c>Siparis_{siparisNo}.pdf</c></summary>
    public static string BuildSiparis(SiparisExportRequest request, string extension)
    {
        var seg = SanitizeFileSegment(request.SiparisNo);
        var ext = extension.TrimStart('.');
        return $"Siparis_{seg}.{ext}";
    }

    /// <summary>Talep PDF: <c>SatinalmaTalebi_{talepNo}.pdf</c></summary>
    public static string BuildTalep(TalepExportRequest request, string extension)
    {
        var seg = SanitizeFileSegment(request.TalepNo);
        var ext = extension.TrimStart('.');
        return $"SatinalmaTalebi_{seg}.{ext}";
    }

    /// <summary>ONAY BELGESİ PDF: <c>OnayBelgesi_{teklifGrupNo}_{guid}.pdf</c></summary>
    public static string BuildOnay(ExportRequest request, string extension) =>
        BuildOnay(request, extension, Guid.NewGuid().ToString("N"));

    public static string BuildOnay(ExportRequest request, string extension, string exportGuid)
    {
        var grup = SanitizeFileSegment(request.TeklifGrupNo);
        var guid = NormalizeGuidN(exportGuid);
        var ext = extension.TrimStart('.');
        return $"OnayBelgesi_{grup}_{guid}.{ext}";
    }

    public static string NormalizeGuidN(string exportGuid)
    {
        if (Guid.TryParse(exportGuid.Trim(), out var g))
            return g.ToString("N");
        return SanitizeFileSegment(exportGuid);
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
}
