using System.Text;

namespace Purchasing.Api.Examples;

internal static class SampleText
{
    const string Seed = "Açıklama deneme metni — teslimat ve fatura satır notu. ";

    public static string OfLength(int length)
    {
        if (length <= 0) return "";
        var sb = new StringBuilder(length + Seed.Length);
        while (sb.Length < length)
            sb.Append(Seed);
        return sb.ToString(0, length);
    }
}
