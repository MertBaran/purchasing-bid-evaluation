using System;
using System.Collections.Generic;
using System.Text;

namespace Purchasing.Api.Services;

/// <summary>Para tutarını PDF şablonundaki gibi büyük harf Türkçe yazıya çevirir.</summary>
public static class TurkishMoneyWords
{
    readonly record struct CurrencyWords(string MainUnit, string FractionUnit);

    static readonly string[] Ones = new[] { "", "BİR", "İKİ", "ÜÇ", "DÖRT", "BEŞ", "ALTI", "YEDİ", "SEKİZ", "DOKUZ" };
    static readonly string[] Tens = new[] { "", "ON", "YİRMİ", "OTUZ", "KIRK", "ELLİ", "ALTMIŞ", "YETMİŞ", "SEKSEN", "DOKSAN" };
    static readonly string[] Scales = new[] { "", "BİN", "MİLYON", "MİLYAR", "TRİLYON" };

    static readonly Dictionary<string, CurrencyWords> Currencies =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["TRY"] = new("TÜRK LİRASI", "KURUŞ"),
            ["TL"] = new("TÜRK LİRASI", "KURUŞ"),
            ["USD"] = new("AMERİKAN DOLARI", "SENT"),
            ["EUR"] = new("AVRO", "CENT"),
            ["GBP"] = new("İNGİLİZ STERLİNİ", "PENİ"),
            ["CHF"] = new("İSVİÇRE FRANGI", "CENTİM"),
            ["JPY"] = new("JAPON YENİ", "SEN"),
            ["SAR"] = new("SUUDİ ARABİSTAN RİYALİ", "HALALA"),
            ["NOK"] = new("NORVEÇ KRONU", "ÖRE"),
            ["DKK"] = new("DANİMARKA KRONU", "ÖRE"),
            ["SEK"] = new("İSVEÇ KRONU", "ÖRE"),
            ["AUD"] = new("AVUSTURALYA DOLARI", "SENT"),
            ["CAD"] = new("KANADA DOLARI", "SENT"),
            ["KWD"] = new("KUVEYT DİNARI", "FİLS"),
            ["RON"] = new("RUMEN LEYİ", "BANI"),
            ["RUB"] = new("RUS RUBLESİ", "KOPİYKA"),
            ["IRR"] = new("İRAN RİYALİ", "DİNAR"),
            ["CNY"] = new("ÇİN YUANI", "FEN"),
            ["PKR"] = new("PAKİSTAN RUPİSİ", "PAYSA"),
            ["QAR"] = new("KATAR RİYALİ", "DIRHEM"),
            ["KRW"] = new("GÜNEY KORE WONU", "JEON"),
            ["AZN"] = new("AZERBAYCAN MANATI", "KOPİK"),
            ["AED"] = new("BİRLEŞİK ARAP EMİRLİKLERİ DİRHEMİ", "FİLS"),
            ["KZT"] = new("KAZAKİSTAN TENGESİ", "TİYN"),
            ["BGN"] = new("BULGAR LEVASI", "STOTİNKA"),
            ["UAH"] = new("UKRAYNA GRIVNASI", "KOPİYKA"),
            ["XDR"] = new("ÖZEL ÇEKME HAKKI", "CENT"),
        };

    public static string Format(decimal amount) => Format(amount, "TRY");

    public static string Format(double amount) => Format((decimal)amount);

    public static string Format(double amount, string? currencyCode) => Format((decimal)amount, currencyCode);

    public static string Format(decimal amount, string? currencyCode)
    {
        amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var currency = ResolveCurrency(currencyCode);

        var main = (long)Math.Floor(Math.Abs(amount));
        var fraction = (int)Math.Round((Math.Abs(amount) - main) * 100, MidpointRounding.AwayFromZero);
        if (fraction >= 100)
        {
            main++;
            fraction = 0;
        }

        var mainWords = ConvertNumber(main);
        if (amount < 0)
            mainWords = "EKSİ" + mainWords;

        if (fraction <= 0)
            return $"{mainWords} {currency.MainUnit}";

        var fractionWords = ConvertChunk(fraction);
        return $"{mainWords} {currency.MainUnit} {fractionWords} {currency.FractionUnit}";
    }

    static CurrencyWords ResolveCurrency(string? currencyCode)
    {
        var code = (currencyCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(code))
            code = "TRY";

        if (Currencies.TryGetValue(code, out var words))
            return words;

        return new CurrencyWords(code, "CENT");
    }

    static string ConvertNumber(long n)
    {
        if (n == 0)
            return "SIFIR";

        var parts = new List<string>();
        int scaleIndex = 0;
        while (n > 0)
        {
            int chunk = (int)(n % 1000);
            if (chunk > 0)
            {
                var chunkWords = ConvertChunk(chunk);
                var scale = Scales[scaleIndex];
                if (string.IsNullOrEmpty(scale))
                    parts.Insert(0, chunkWords);
                else if (scaleIndex == 1 && chunk == 1)
                    parts.Insert(0, "BİN");
                else
                    parts.Insert(0, chunkWords + scale);
            }

            n /= 1000;
            scaleIndex++;
        }

        return string.Concat(parts);
    }

    static string ConvertChunk(int n)
    {
        if (n <= 0)
            return "";

        int hundreds = n / 100;
        int tens = (n % 100) / 10;
        int ones = n % 10;
        var sb = new StringBuilder();

        if (hundreds > 0)
        {
            if (hundreds == 1)
                sb.Append("YÜZ");
            else
                sb.Append(Ones[hundreds]).Append("YÜZ");
        }

        if (tens > 0)
            sb.Append(Tens[tens]);
        if (ones > 0)
            sb.Append(Ones[ones]);

        return sb.ToString();
    }
}
