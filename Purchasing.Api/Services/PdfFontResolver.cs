using System;
using System.IO;
using PdfSharp.Fonts;

namespace Purchasing.Api.Services;

/// <summary>
/// PdfSharp için sistemden TTF yükler (Arial / DejaVu / Liberation). Linux CSP’de font yolu yoksa
/// ortam değişkeni: PDFSHARP_FONT_TTF=/path/to/font.ttf
/// </summary>
public sealed class PdfFontResolver : IFontResolver
{
    readonly byte[] _regular;
    readonly string _key = "PdfFont";

    public PdfFontResolver()
    {
        var path = ResolveFontPath();
        if (path == null)
        {
            throw new InvalidOperationException(
                "PDF için TrueType fontu bulunamıyor. Sunucuya DejaVu veya Liberation yükleyin veya " +
                "PDFSHARP_FONT_TTF ortam değişkeni ile .ttf dosyası yolunu verin.");
        }

        _regular = File.ReadAllBytes(path);
    }

    static string? ResolveFontPath()
    {
        var env = Environment.GetEnvironmentVariable("PDFSHARP_FONT_TTF");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env.Trim()))
            return env.Trim();

        foreach (var p in new[]
                 {
                     "/System/Library/Fonts/Supplemental/Arial.ttf",
                     "/Library/Fonts/Arial.ttf",
                     "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
                     "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
                     @"C:\Windows\Fonts\arial.ttf",
                 })
        {
            if (File.Exists(p))
                return p;
        }

        return null;
    }

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
        new(_key);

    public byte[] GetFont(string faceName) => _regular;
}
