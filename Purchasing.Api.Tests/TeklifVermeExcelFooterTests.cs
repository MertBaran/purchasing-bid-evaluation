using ClosedXML.Excel;
using Purchasing.Api.Models;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class TeklifVermeExcelFooterTests
{
    static TeklifVermeExportRequest CreateFiveLineThreeCurrencyRequest(string targetPb = "TRY") =>
        new()
        {
            BelgeNo = "TEST-FOOTER-001",
            DipToplamParaBirimi = targetPb,
            KurTarihi = "2026-06-12",
            ExchangeRates =
            [
                new TeklifVermeExchangeRate { ParaBirimi = "USD", TryKuru = 32.50 },
                new TeklifVermeExchangeRate { ParaBirimi = "EUR", TryKuru = 35.20 },
            ],
            Lines =
            [
                new TeklifVermeLineItem
                {
                    Kodu = "L1", ParaBirimi = "TRY", TalepMiktari = 10, TeklifVerilenMiktar = 10,
                    TeklifVerilenBirimFiyat = 100, KdvOrani = 20,
                },
                new TeklifVermeLineItem
                {
                    Kodu = "L2", ParaBirimi = "TRY", TalepMiktari = 5, TeklifVerilenMiktar = 5,
                    TeklifVerilenBirimFiyat = 200, KdvOrani = 20,
                },
                new TeklifVermeLineItem
                {
                    Kodu = "L3", ParaBirimi = "USD", TalepMiktari = 2, TeklifVerilenMiktar = 2,
                    TeklifVerilenBirimFiyat = 500, KdvOrani = 20,
                },
                new TeklifVermeLineItem
                {
                    Kodu = "L4", ParaBirimi = "USD", TalepMiktari = 1, TeklifVerilenMiktar = 1,
                    TeklifVerilenBirimFiyat = 300, KdvOrani = 20,
                },
                new TeklifVermeLineItem
                {
                    Kodu = "L5", ParaBirimi = "EUR", TalepMiktari = 4, TeklifVerilenMiktar = 4,
                    TeklifVerilenBirimFiyat = 250, KdvOrani = 20,
                },
            ],
        };

    static XLWorkbook BuildWorkbook(TeklifVermeExportRequest req)
    {
        var ms = new MemoryStream();
        TeklifVermeExcelBuilder.Write(ms, req);
        ms.Position = 0;
        return new XLWorkbook(ms);
    }

    static int FindFooterRow(IXLWorksheet ws, string label) =>
        ws.CellsUsed(c => c.GetString().Trim().Equals(label, StringComparison.Ordinal)).First().Address.RowNumber;

    static int FindDipToplamRow(IXLWorksheet ws) =>
        ws.CellsUsed(c => c.GetString().Trim().StartsWith("Dip Toplam Tutar", StringComparison.Ordinal)).First()
            .Address.RowNumber;

    [Fact]
    public void FiveLineThreeCurrency_DipToplamLabelShowsBaseCurrency()
    {
        using var wb = BuildWorkbook(CreateFiveLineThreeCurrencyRequest());
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);

        var dipRow = FindDipToplamRow(ws);
        Assert.Equal("Dip Toplam Tutar (TRY)", ws.Cell(dipRow, 1).GetString().Trim());
        Assert.Equal("TRY", ws.Cell(dipRow, (int)TeklifVermeExportCommon.Column.ParaBirimi).GetString().Trim());
    }

    [Fact]
    public void FiveLineThreeCurrency_BaseCurrencySubtotalHasNoEquivalentOnRight()
    {
        using var wb = BuildWorkbook(CreateFiveLineThreeCurrencyRequest());
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var tryRow = FindFooterRow(ws, "Alt Toplam (TRY)");

        Assert.True(string.IsNullOrEmpty(
            ws.Cell(tryRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol).FormulaA1));
        Assert.True(string.IsNullOrEmpty(
            ws.Cell(tryRow, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).GetString()));
    }

    [Fact]
    public void FiveLineThreeCurrency_ForeignSubtotalsShowConvertedEquivalentOnRight()
    {
        using var wb = BuildWorkbook(CreateFiveLineThreeCurrencyRequest());
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var usdRow = FindFooterRow(ws, "Alt Toplam (USD)");
        var eurRow = FindFooterRow(ws, "Alt Toplam (EUR)");

        var usdEquivalent = ws.Cell(usdRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol);
        Assert.Contains("SUMIF", usdEquivalent.FormulaA1, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(",V", usdEquivalent.FormulaA1, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("TRY", ws.Cell(usdRow, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).GetString().Trim());

        var eurEquivalent = ws.Cell(eurRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol);
        Assert.Contains("SUMIF", eurEquivalent.FormulaA1, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(",V", eurEquivalent.FormulaA1, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("TRY", ws.Cell(eurRow, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).GetString().Trim());
    }

    [Fact]
    public void FiveLineThreeCurrency_AllThreeAltSubtotalRowsExist()
    {
        using var wb = BuildWorkbook(CreateFiveLineThreeCurrencyRequest());
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);

        Assert.Equal(3, ws.CellsUsed(c => c.GetString().StartsWith("Alt Toplam (", StringComparison.Ordinal)).Count());
    }

    [Fact]
    public void SingleCurrency_ShowsDipLabelWithoutAltSubtotalsOrEquivalents()
    {
        var req = CreateFiveLineThreeCurrencyRequest();
        foreach (var line in req.Lines)
            line.ParaBirimi = "TRY";
        req.ExchangeRates = [];

        using var wb = BuildWorkbook(req);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);

        Assert.Equal("Dip Toplam Tutar (TRY)", ws.Cell(FindDipToplamRow(ws), 1).GetString().Trim());
        Assert.DoesNotContain(
            ws.CellsUsed(c => c.GetString().StartsWith("Alt Toplam (", StringComparison.Ordinal)),
            c => true);
    }

    [Fact]
    public void TargetUsd_ConvertsOnlyNonBaseSubtotals()
    {
        var req = CreateFiveLineThreeCurrencyRequest("USD");
        req.ExchangeRates =
        [
            new TeklifVermeExchangeRate { ParaBirimi = "USD", TryKuru = 32.50 },
            new TeklifVermeExchangeRate { ParaBirimi = "EUR", TryKuru = 35.20 },
        ];

        using var wb = BuildWorkbook(req);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var tryRow = FindFooterRow(ws, "Alt Toplam (TRY)");
        var usdRow = FindFooterRow(ws, "Alt Toplam (USD)");
        var eurRow = FindFooterRow(ws, "Alt Toplam (EUR)");

        Assert.Contains("SUMIF", ws.Cell(tryRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol).FormulaA1,
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal("USD", ws.Cell(tryRow, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).GetString().Trim());

        Assert.True(string.IsNullOrEmpty(
            ws.Cell(usdRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol).FormulaA1));

        Assert.Contains("SUMIF", ws.Cell(eurRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol).FormulaA1,
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal("USD", ws.Cell(eurRow, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).GetString().Trim());

        Assert.Equal("Dip Toplam Tutar (USD)", ws.Cell(FindDipToplamRow(ws), 1).GetString().Trim());
    }

    [Fact]
    public void AllLinesSameForeignCurrencyAsTarget_NoAltSubtotalRows()
    {
        var req = CreateFiveLineThreeCurrencyRequest("USD");
        foreach (var line in req.Lines)
            line.ParaBirimi = "USD";
        req.ExchangeRates =
        [
            new TeklifVermeExchangeRate { ParaBirimi = "USD", TryKuru = 32.50 },
        ];

        using var wb = BuildWorkbook(req);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);

        Assert.DoesNotContain(
            ws.CellsUsed(c => c.GetString().StartsWith("Alt Toplam (", StringComparison.Ordinal)),
            c => true);
        Assert.Equal("Dip Toplam Tutar (USD)", ws.Cell(FindDipToplamRow(ws), 1).GetString().Trim());
    }

    [Fact]
    public void LineWithoutPrice_AltSubtotalStillUsesSumIf()
    {
        var req = CreateFiveLineThreeCurrencyRequest();
        req.Lines[0].TeklifVerilenBirimFiyat = null;

        using var wb = BuildWorkbook(req);
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var tryRow = FindFooterRow(ws, "Alt Toplam (TRY)");

        Assert.Contains("SUMIF", ws.Cell(tryRow, (int)TeklifVermeExportCommon.Column.ToplamTutar).FormulaA1,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SUMIF", ws.Cell(tryRow, (int)TeklifVermeExportCommon.Column.KdvliToplam).FormulaA1,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DipToplamRow_DoesNotRepeatEquivalentColumns()
    {
        using var wb = BuildWorkbook(CreateFiveLineThreeCurrencyRequest());
        var ws = wb.Worksheet(TeklifVermeExportCommon.SheetName);
        var dipRow = FindDipToplamRow(ws);

        Assert.True(string.IsNullOrEmpty(
            ws.Cell(dipRow, (int)TeklifVermeExportCommon.FooterEquivalentAmountCol).FormulaA1));
        Assert.True(string.IsNullOrEmpty(
            ws.Cell(dipRow, (int)TeklifVermeExportCommon.FooterEquivalentPbCol).GetString()));
    }
}
