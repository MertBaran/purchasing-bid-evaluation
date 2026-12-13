using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Fonts;

namespace Purchasing.Api.Services;

/// <summary>
/// PdfSharp için sistemden TTF yükler (Arial / DejaVu / Liberation). Linux CSP’de font yolu yoksa
/// ortam değişkeni: PDFSHARP_FONT_TTF=/path/to/font.ttf (opsiyonel PDFSHARP_FONT_TTF_BOLD)
/// </summary>
public sealed class PdfFontResolver : IFontResolver
{
    public const string AmericanTypewriterFamily = "American Typewriter";
    public const string FallbackFontFamily = "Arial";

    /// <summary>
    /// Ana belge başlıkları için aile adı. Yalnızca bu aile gerçek bold yüze eşlenir; gövde metinleri
    /// düz yüzde kalıp kalınlığı DrawFakeBold* yardımcılarından alır.
    /// </summary>
    public const string TitleFontFamily = "PdfTitle";

    /// <summary>
    /// Son oluşturulan resolver'ın kullandığı XFont aile adı (American Typewriter veya Arial).
    /// </summary>
    public static string ResolvedFontFamily { get; private set; } = FallbackFontFamily;

    const string RegularKey = "PdfFont#";
    const string BoldKey = "PdfFont#b";
    const string ItalicKey = "PdfFont#i";
    const string BoldItalicKey = "PdfFont#bi";

    readonly byte[] _regular;
    readonly byte[] _bold;
    readonly byte[] _italic;
    readonly byte[] _boldItalic;

    public PdfFontResolver()
    {
        var paths = ResolveFontPaths();
        if (paths.Regular == null)
        {
            throw new InvalidOperationException(
                "PDF için TrueType fontu bulunamıyor. Sunucuya DejaVu veya Liberation yükleyin veya " +
                "PDFSHARP_FONT_TTF ortam değişkeni ile .ttf dosyası yolunu verin.");
        }

        _regular = File.ReadAllBytes(paths.Regular);
        _bold = LoadOrFallback(paths.Bold, _regular);
        _italic = LoadOrFallback(paths.Italic, _regular);
        _boldItalic = LoadOrFallback(paths.BoldItalic, _bold);
        ResolvedFontFamily = paths.FamilyName;
    }

    /// <summary>
    /// Gömülü American Typewriter dosyası mevcut mu?
    /// </summary>
    public static bool IsAmericanTypewriterAvailable()
    {
        foreach (var path in AmericanTypewriterCandidates())
        {
            if (File.Exists(path))
                return true;
        }

        return false;
    }

    public static string FontFamilyForRegularPath(string? regularPath) =>
        regularPath != null &&
        Path.GetFileName(regularPath).StartsWith("AmericanTypewriter", StringComparison.OrdinalIgnoreCase)
            ? AmericanTypewriterFamily
            : FallbackFontFamily;

    static byte[] LoadOrFallback(string? path, byte[] fallback) =>
        path != null ? File.ReadAllBytes(path) : fallback;

    sealed record FontPaths(
        string? Regular,
        string? Bold,
        string? Italic,
        string? BoldItalic,
        string FamilyName = FallbackFontFamily);

    static FontPaths ResolveFontPaths()
    {
        var envRegular = Environment.GetEnvironmentVariable("PDFSHARP_FONT_TTF")?.Trim();
        var envBold = Environment.GetEnvironmentVariable("PDFSHARP_FONT_TTF_BOLD")?.Trim();
        if (!string.IsNullOrEmpty(envRegular) && File.Exists(envRegular))
        {
            var bold = !string.IsNullOrEmpty(envBold) && File.Exists(envBold)
                ? envBold
                : TryDeriveBoldPath(envRegular);
            return new FontPaths(envRegular, bold, null, null, FontFamilyForRegularPath(envRegular));
        }

        var american = TryAmericanTypewriterPaths();
        if (american != null)
            return american;

        foreach (var (regular, bold) in KnownFontPairs)
        {
            if (!File.Exists(regular))
                continue;
            return new FontPaths(
                regular,
                File.Exists(bold) ? bold : TryDeriveBoldPath(regular),
                null,
                null,
                FallbackFontFamily);
        }

        return new FontPaths(null, null, null, null);
    }

    static FontPaths? TryAmericanTypewriterPaths()
    {
        foreach (var regular in AmericanTypewriterCandidates())
        {
            if (!File.Exists(regular))
                continue;

            var dir = Path.GetDirectoryName(regular);
            if (string.IsNullOrEmpty(dir))
                continue;

            // PdfSharp bazı TTC'den çıkarılmış bold varyantlarını yükleyemez; düz font bold için de kullanılır.
            return new FontPaths(regular, null, null, null, AmericanTypewriterFamily);
        }

        return null;
    }

    static IEnumerable<string> AmericanTypewriterCandidates()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        yield return Path.Combine(baseDir, "asset", "fonts", "AmericanTypewriter.ttf");

        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 6 && dir.Parent != null; i++, dir = dir.Parent)
        {
            yield return Path.Combine(dir.FullName, "asset", "fonts", "AmericanTypewriter.ttf");
            yield return Path.Combine(dir.FullName, "BC_SatinAlma_Talep", "asset", "fonts", "AmericanTypewriter.ttf");
        }
    }

    static readonly (string Regular, string Bold)[] KnownFontPairs =
    {
        ("/System/Library/Fonts/Supplemental/Arial.ttf", "/System/Library/Fonts/Supplemental/Arial Bold.ttf"),
        ("/Library/Fonts/Arial.ttf", "/Library/Fonts/Arial Bold.ttf"),
        ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"),
        ("/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
            "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf"),
        (@"C:\Windows\Fonts\arial.ttf", @"C:\Windows\Fonts\arialbd.ttf"),
    };

    static string? TryDeriveBoldPath(string regularPath)
    {
        var dir = Path.GetDirectoryName(regularPath);
        if (string.IsNullOrEmpty(dir))
            return null;

        var file = Path.GetFileName(regularPath);
        var ext = Path.GetExtension(regularPath);
        var name = Path.GetFileNameWithoutExtension(regularPath);
        var candidates = new[]
        {
            Path.Combine(dir, $"{name}-Bold{ext}"),
            Path.Combine(dir, $"{name} Bold{ext}"),
            Path.Combine(dir, file.Replace("Regular", "Bold", StringComparison.OrdinalIgnoreCase)),
            Path.Combine(dir, "Arial Bold.ttf"),
            Path.Combine(dir, "arialbd.ttf"),
            Path.Combine(dir, "DejaVuSans-Bold.ttf"),
            Path.Combine(dir, "LiberationSans-Bold.ttf"),
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        if (isBold && isItalic)
            return new FontResolverInfo(BoldItalicKey);
        if (isBold)
            return new FontResolverInfo(BoldKey);
        if (isItalic)
            return new FontResolverInfo(ItalicKey);
        return new FontResolverInfo(RegularKey);
    }

    public byte[] GetFont(string faceName) =>
        faceName switch
        {
            BoldItalicKey => _boldItalic,
            BoldKey => _bold,
            ItalicKey => _italic,
            _ => _regular,
        };
}
