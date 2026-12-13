using Purchasing.Api.Models;
using Purchasing.Api.Services;

namespace Purchasing.Api.Validation;

public static class TeklifVermeExportRequestValidator
{
    public const int MaxLines = 5000;

    public static bool TryValidate(TeklifVermeExportRequest? request, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (request == null)
        {
            errorMessage = "Request body boş olamaz.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.BelgeNo))
        {
            errorMessage = "belgeNo zorunludur.";
            return false;
        }

        if (request.Lines == null || request.Lines.Count == 0)
        {
            errorMessage = "En az bir kalem (lines) gerekli.";
            return false;
        }

        if (request.Lines.Count > MaxLines)
        {
            errorMessage = $"En fazla {MaxLines} kalem gönderilebilir.";
            return false;
        }

        if (!TeklifVermeExportCommon.TryValidateExchangeRates(request, out errorMessage))
            return false;

        return true;
    }
}
