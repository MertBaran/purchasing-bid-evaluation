using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class PdfMergeHelperTests
{
    [Fact]
    public void Merge_CombinesPageCountsFromMultiplePdfs()
    {
        var first = CreateSamplePdf(pageCount: 1);
        var second = CreateSamplePdf(pageCount: 2);

        var merged = PdfMergeHelper.Merge(new[] { first, second });

        AssertPdfHeader(merged);
        Assert.Equal(3, CountPages(merged));
    }

    static byte[] CreateSamplePdf(int pageCount)
    {
        using var ms = new MemoryStream();
        var doc = new PdfDocument();
        for (int i = 0; i < pageCount; i++)
        {
            var page = doc.AddPage();
            using var gfx = XGraphics.FromPdfPage(page);
            gfx.DrawString($"Page {i + 1}", new XFont("Arial", 12), XBrushes.Black, 40, 40);
        }

        doc.Save(ms, false);
        return ms.ToArray();
    }

    static int CountPages(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        using var doc = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        return doc.PageCount;
    }

    static void AssertPdfHeader(byte[] bytes)
    {
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 100);
        Assert.Equal(0x25, bytes[0]);
        Assert.Equal(0x50, bytes[1]);
        Assert.Equal(0x44, bytes[2]);
        Assert.Equal(0x46, bytes[3]);
    }
}
