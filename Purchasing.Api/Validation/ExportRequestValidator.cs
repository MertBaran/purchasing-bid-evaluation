using System.Collections.Generic;
using System.Linq;
using Purchasing.Api.Models;

namespace Purchasing.Api.Validation;

/// <summary>Excel, PDF ve Word export istekleri için ortak doğrulama.</summary>
public static class ExportRequestValidator
{
    public const int MaxItems = 5000;

    public static bool TryValidate(ExportRequest? request, out string errorMessage)
    {
        errorMessage = string.Empty;
        if (request == null)
        {
            errorMessage = "Request body boş olamaz";
            return false;
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            errorMessage = "Items listesi boş olamaz";
            return false;
        }

        if (request.Items.Count > MaxItems)
        {
            errorMessage = $"En fazla {MaxItems} kalem gönderilebilir.";
            return false;
        }

        foreach (var item in request.Items)
        {
            if (!TryValidateItemAllocations(item, out var err))
            {
                errorMessage = err;
                return false;
            }
        }

        return true;
    }

    private static bool TryValidateItemAllocations(ExportItem item, out string error)
    {
        error = string.Empty;
        if (item.SupplierAllocations is not { Count: > 0 } a) return true;

        var seen = new HashSet<int>();
        foreach (var alloc in a)
        {
            if (!seen.Add(alloc.SupplierId))
            {
                error = $"Kalem {item.ItemId}: tekrarlayan supplierId.";
                return false;
            }

            var q = item.Quotes.FirstOrDefault(x => x.SupplierId == alloc.SupplierId);
            if (q == null)
            {
                error = $"Kalem {item.ItemId}: supplierId {alloc.SupplierId} için teklif yok.";
                return false;
            }

            if (alloc.AlinacakMiktar < 0 || alloc.AlinacakMiktar > q.TeklifMiktari + 1e-9)
            {
                error = $"Kalem {item.ItemId}: alınacak teklif miktarını aşıyor.";
                return false;
            }
        }

        return true;
    }
}
