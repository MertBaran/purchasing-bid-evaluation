using Purchasing.Api.Services;
using Xunit;

namespace Purchasing.Api.Tests;

public sealed class PdfFontResolverTests
{
    [Theory]
    [InlineData("/fonts/AmericanTypewriter.ttf", "American Typewriter")]
    [InlineData("/fonts/americanTypewriter.ttf", "American Typewriter")]
    [InlineData("/fonts/Arial.ttf", "Arial")]
    [InlineData(null, "Arial")]
    public void FontFamilyForRegularPath_MapsByFileName(string? path, string expected)
    {
        Assert.Equal(expected, PdfFontResolver.FontFamilyForRegularPath(path));
    }

    [Fact]
    public void PdfFontResolver_UsesAmericanTypewriterOrArialFallback()
    {
        _ = new PdfFontResolver();

        if (PdfFontResolver.IsAmericanTypewriterAvailable())
            Assert.Equal(PdfFontResolver.AmericanTypewriterFamily, PdfFontResolver.ResolvedFontFamily);
        else
            Assert.Equal(PdfFontResolver.FallbackFontFamily, PdfFontResolver.ResolvedFontFamily);
    }
}
