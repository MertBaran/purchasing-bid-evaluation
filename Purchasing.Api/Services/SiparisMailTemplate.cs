using System.Globalization;
using System.Net;
using System.Text;
using Purchasing.Api.Models;

namespace Purchasing.Api.Services;

/// <summary>
/// Sipariş PDF eki ile gönderilecek HTML mail gövdesi / konu satırı.
/// Şablon: <c>Templates/SiparisMailBody.html</c>, <c>Templates/SiparisMailSubject.txt</c>
/// </summary>
public static class SiparisMailTemplate
{
    public const string DefaultSenderUnit = "Satın Alma Birimi";

    static readonly string BodyTemplate = LoadTemplate("SiparisMailBody.html");
    static readonly string SubjectTemplate = LoadTemplate("SiparisMailSubject.txt").Trim();

    public sealed class RenderOptions
    {
        public string? SenderName { get; init; }
        public string? SenderUnit { get; init; }
        public bool IncludeAciklamaBlock { get; init; } = true;
    }

    public static string RenderSubject(SiparisExportRequest request) =>
        ReplaceTokens(SubjectTemplate, BuildTokens(request, new RenderOptions()));

    public static string RenderBody(SiparisExportRequest request, RenderOptions? options = null) =>
        ReplaceTokens(BodyTemplate, BuildTokens(request, options ?? new RenderOptions()));

    static Dictionary<string, string> BuildTokens(SiparisExportRequest request, RenderOptions options)
    {
        var firmaAd = NullDash(request.Firma?.Ad);
        var yetkili = request.Firma != null
            ? SiparisExportCommon.FirmaYetkiliAdSoyad(request.Firma)
            : "—";
        var para = SiparisExportCommon.ResolveParaBirimi(request);
        var toplam = SumLines(request);

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["{{VarFirmaYetkiliAdSoyad.Value}}"] = WebUtility.HtmlEncode(yetkili),
            ["{{VarFirmaAdi.Value}}"] = WebUtility.HtmlEncode(firmaAd),
            ["{{VarSiparisNo.Value}}"] = WebUtility.HtmlEncode(NullDash(request.SiparisNo)),
            ["{{VarSiparisTarihi.Text}}"] = WebUtility.HtmlEncode(
                SiparisExportCommon.FormatDocumentDate(request, DateTime.Today)),
            ["{{VarTeslimTarihi.Text}}"] = WebUtility.HtmlEncode(
                SiparisExportCommon.FmtGridTeslim(request.TeslimTarihi)),
            ["{{VarTeklifNo.Value}}"] = WebUtility.HtmlEncode(NullDash(request.TeklifNo)),
            ["{{VarTeklifGrupNo.Value}}"] = WebUtility.HtmlEncode(NullDash(request.TeklifGrupNo)),
            ["{{VarKalemSayisi.Value}}"] = (request.Lines?.Count ?? 0).ToString(CultureInfo.InvariantCulture),
            ["{{VarGenelToplamTutar.Value}}"] = WebUtility.HtmlEncode(
                SiparisExportCommon.FormatMoney(toplam)),
            ["{{VarGenelParaBirimi.Value}}"] = WebUtility.HtmlEncode(para),
            ["{{VarGenelAciklama.Value}}"] = WebUtility.HtmlEncode(
                string.IsNullOrWhiteSpace(request.GenelAciklama) ? "—" : request.GenelAciklama.Trim()),
            ["{{VarGonderenBirim.Value}}"] = WebUtility.HtmlEncode(
                string.IsNullOrWhiteSpace(options.SenderUnit) ? DefaultSenderUnit : options.SenderUnit.Trim()),
            ["{{VarGonderenAd.Value}}"] = WebUtility.HtmlEncode(NullDash(options.SenderName)),
        };
    }

    static string ReplaceTokens(string template, IReadOnlyDictionary<string, string> tokens)
    {
        var sb = new StringBuilder(template);
        foreach (var kv in tokens)
            sb.Replace(kv.Key, kv.Value);
        return sb.ToString();
    }

    static string LoadTemplate(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Templates", fileName);
        if (!File.Exists(path))
        {
            path = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "Templates", fileName));
        }

        if (!File.Exists(path))
            throw new FileNotFoundException($"Mail şablonu bulunamadı: {fileName}", path);

        return File.ReadAllText(path, Encoding.UTF8);
    }

    static string NullDash(string? s) =>
        string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();

    static double SumLines(SiparisExportRequest request)
    {
        if (request.Lines == null || request.Lines.Count == 0)
            return 0;
        return request.Lines.Sum(l => l.SatirToplam ?? 0);
    }
}
