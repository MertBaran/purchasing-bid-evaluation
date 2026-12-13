using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class TeklifVermePdfGenerationTests
{
  static TeklifVermeExportRequest SampleRequest() => new()
  {
    BelgeNo = "TKF-2026-001",
    BelgeTarihi = "2026-07-30",
    TeklifGecerlilikTarihi = "2026-08-15T17:30:00",
    FirmaAdi = "Örnek Tedarik A.Ş.",
    FirmaYetkilisi = "Ali Veli",
    KikBend = "22(d)",
    Lines =
    [
      new TeklifVermeLineItem
      {
        Tipi = "Hizmet Alımı",
        Tanim = "Danışmanlık",
        Birim = "Adet",
        TalepMiktari = 2,
      },
    ],
  };

  [Fact]
  public void TeklifVermePdfBuilder_ProducesValidPdfBytes()
  {
    var req = SampleRequest();
    var bytes = TeklifVermePdfBuilder.ToByteArray(req);

    Assert.NotNull(bytes);
    Assert.True(bytes.Length > 500);
    Assert.Equal(0x25, bytes[0]); // %
    Assert.Equal(0x50, bytes[1]); // P
    Assert.Equal(0x44, bytes[2]); // D
    Assert.Equal(0x46, bytes[3]); // F
  }

  [Fact]
  public void TeklifVermePdfConstants_HasElevenConditionClauses()
  {
    Assert.Equal(11, TeklifVermePdfConstants.ConditionClauses.Length);
    Assert.Contains("22(d)", TeklifVermePdfConstants.BuildKikIntroParagraph("22(d)"));
  }

  [Fact]
  public void ResolveFooterBelgeNo_PrefersDocTeklifVermeNoText()
  {
    var req = SampleRequest();
    req.DocTeklifVermeNoText = "TKFV.12062026.0083";

    Assert.Equal("TKFV.12062026.0083", TeklifVermeExportCommon.ResolveFooterBelgeNo(req));
  }

  [Fact]
  public void ResolveFooterBelgeNo_FallsBackToBelgeNo()
  {
    var req = SampleRequest();
    req.DocTeklifVermeNoText = null;

    Assert.Equal("TKF-2026-001", TeklifVermeExportCommon.ResolveFooterBelgeNo(req));
  }

  [Fact]
  public void FormatTeklifGecerlilikTarihi_UtcIso_UsesTurkeyWallClock()
  {
    Assert.Equal(
      "15/08/2026 17:30",
      TeklifVermeExportCommon.FormatTeklifGecerlilikTarihi("2026-08-15T14:30:00Z"));
    Assert.Equal(
      "15/08/2026 17:30",
      TeklifVermeExportCommon.FormatTeklifGecerlilikTarihi("2026-08-15T17:30:00"));
  }

  [Fact]
  public void FormatMalHizmetCinsi_UsesTanimAndTeknikTanimOnly()
  {
    Assert.Equal(
      "Çalışma Masası - Ahşap, 160x80 cm çalışma masası",
      TeklifVermeExportCommon.FormatMalHizmetCinsi(
        "Çalışma Masası",
        "Ahşap, 160x80 cm çalışma masası"));
    Assert.Equal("Kalem", TeklifVermeExportCommon.FormatMalHizmetCinsi("Kalem", null));
  }

  [Fact]
  public void FormatMoney_DipToplam_UsesTurkishCommaDecimal()
  {
    Assert.Equal("649.866,00", TeklifVermeExportCommon.FormatMoney(649866));
  }

  [Fact]
  public void TurkishMoneyWords_WholeTryAmount_UsesCurrencyNameOnly()
  {
    Assert.Equal(
      "ALTIYÜZKIRKDOKUZBİNSEKİZYÜZALTMIŞALTI TÜRK LİRASI",
      TurkishMoneyWords.Format(649866m, "TRY"));
    Assert.Equal("BİN TÜRK LİRASI", TurkishMoneyWords.Format(1000m, "TRY"));
  }

  [Fact]
  public void TurkishMoneyWords_FractionalTryAmount_AppendsKurusWords()
  {
    Assert.Equal(
      "ALTIYÜZKIRKDOKUZBİNSEKİZYÜZALTMIŞALTI TÜRK LİRASI YİRMİBEŞ KURUŞ",
      TurkishMoneyWords.Format(649866.25m, "TRY"));
    Assert.Equal(
      "ALTMIŞALTI TÜRK LİRASI ALTMIŞALTI KURUŞ",
      TurkishMoneyWords.Format(66.66m, "TRY"));
  }

  [Theory]
  [InlineData("USD", "AMERİKAN DOLARI", "SENT")]
  [InlineData("EUR", "AVRO", "CENT")]
  [InlineData("GBP", "İNGİLİZ STERLİNİ", "PENİ")]
  [InlineData("CHF", "İSVİÇRE FRANGI", "CENTİM")]
  [InlineData("JPY", "JAPON YENİ", "SEN")]
  [InlineData("SAR", "SUUDİ ARABİSTAN RİYALİ", "HALALA")]
  [InlineData("NOK", "NORVEÇ KRONU", "ÖRE")]
  [InlineData("DKK", "DANİMARKA KRONU", "ÖRE")]
  [InlineData("SEK", "İSVEÇ KRONU", "ÖRE")]
  [InlineData("AUD", "AVUSTURALYA DOLARI", "SENT")]
  [InlineData("CAD", "KANADA DOLARI", "SENT")]
  [InlineData("KWD", "KUVEYT DİNARI", "FİLS")]
  [InlineData("RON", "RUMEN LEYİ", "BANI")]
  [InlineData("RUB", "RUS RUBLESİ", "KOPİYKA")]
  [InlineData("IRR", "İRAN RİYALİ", "DİNAR")]
  [InlineData("CNY", "ÇİN YUANI", "FEN")]
  [InlineData("PKR", "PAKİSTAN RUPİSİ", "PAYSA")]
  [InlineData("QAR", "KATAR RİYALİ", "DIRHEM")]
  [InlineData("KRW", "GÜNEY KORE WONU", "JEON")]
  [InlineData("AZN", "AZERBAYCAN MANATI", "KOPİK")]
  [InlineData("AED", "BİRLEŞİK ARAP EMİRLİKLERİ DİRHEMİ", "FİLS")]
  [InlineData("KZT", "KAZAKİSTAN TENGESİ", "TİYN")]
  [InlineData("BGN", "BULGAR LEVASI", "STOTİNKA")]
  [InlineData("UAH", "UKRAYNA GRIVNASI", "KOPİYKA")]
  [InlineData("XDR", "ÖZEL ÇEKME HAKKI", "CENT")]
  public void TurkishMoneyWords_SupportedCurrencies_UseExpectedNames(
    string code,
    string mainUnit,
    string fractionUnit)
  {
    Assert.Equal($"BİR {mainUnit}", TurkishMoneyWords.Format(1m, code));
    Assert.Equal(
      $"BİR {mainUnit} BİR {fractionUnit}",
      TurkishMoneyWords.Format(1.01m, code));
  }
}
