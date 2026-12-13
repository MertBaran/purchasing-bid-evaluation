using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

using Purchasing.Api.Models;

namespace Purchasing.Api.Services
{
    /// <summary>GÖREVLENDİRİLEN PERSONEL BİLGİLERİ — tek sayfa, tüm talepler için ortak.</summary>
    public static class GorevlendirmePdfBuilder
    {
        static readonly object PdfFontResolverLock = new();

        static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;
        const double Margin = 36;
        const double FakeBoldOffset = 0.32;
        const double CellPadH = 6;
        const double CellPadV = 5;

        static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
        static readonly XPen OuterPen = new(XColors.Black, 1.1);

        static void EnsurePdfFontResolver()
        {
            if (GlobalFontSettings.FontResolver != null)
                return;
            lock (PdfFontResolverLock)
            {
                if (GlobalFontSettings.FontResolver != null)
                    return;
                GlobalFontSettings.FontResolver = new PdfFontResolver();
            }
        }

        public static byte[] ToByteArray(ExportRequest request)
        {
            using var ms = new MemoryStream();
            Write(request, ms);
            return ms.ToArray();
        }

        public static void Write(ExportRequest request, Stream stream)
        {
            EnsurePdfFontResolver();
            MukayeseExportCommon.PrepareExportLogo(request);

            var doc = new PdfDocument();
            doc.Info.Title = "GÖREVLENDİRİLEN PERSONEL BİLGİLERİ";

            var page = doc.AddPage();
            page.Size = PageSize.A4;

            using (var gfx = XGraphics.FromPdfPage(page))
                DrawPage(gfx, page, request);

            doc.Save(stream);
        }

        static void DrawPage(XGraphics gfx, PdfPage page, ExportRequest request)
        {
            var f8 = new XFont(PdfFontFamily, 8);
            var f9 = new XFont(PdfFontFamily, 10); // sabit yazı
            var fGorev = new XFont(PdfFontFamily, 10);              // "Satın Alma Görevlisi" — 1 tık büyük
            var fRolBold = new XFont(PdfFontFamily, 11, XFontStyleEx.Bold); // ad + "Asıl"/"Yedek" — 2 tık büyük
            var fTitle = new XFont(PdfFontResolver.TitleFontFamily, 11, XFontStyleEx.Bold);
            var brush = new XSolidBrush(FormText);

            double pageW = page.Width.Point;
            double pageH = page.Height.Point;
            double contentLeft = Margin;
            double contentTop = Margin;
            double contentW = pageW - 2 * Margin;

            double y = contentTop;

            // Logo
            const double LogoW = 110;
            const double LogoH = 44;
            TryDrawLogo(gfx, request.LogoBase64,
                new XRect(contentLeft + 4, y + 2, LogoW, LogoH));

            // Başlık
            DrawFakeBoldCentered(gfx, "GÖREVLENDİRİLEN PERSONEL BİLGİLERİ", fTitle, brush,
                new XRect(contentLeft, y, contentW, LogoH + 8));
            y += LogoH + 12;

            DrawHLine(gfx, contentLeft, contentW, y);
            y += 10;

            // Talep numaralarını topla
            var talepNolari = CollectTalepNolari(request);
            string numaralar = talepNolari.Count > 0
                ? string.Join(", ", talepNolari)
                : "—";

            string talepEkli = talepNolari.Count == 1 ? "talepteki" : "taleplerdeki";
            var f9Bold = new XFont(PdfFontFamily, 10, XFontStyleEx.Bold);

            // Parçalı sabit yazı: numaralar bold, "ilgili Mal/Hizmetler" altı çizili
            var segments = new List<(string text, XFont font, bool underline, bool fakeBold)>
            {
                ("İşbu dosya kapsamında ", f9, false, false),
                (numaralar, f9Bold, false, true),
                ($" numaralı {talepEkli} ", f9, false, false),
                ("ilgili Mal/Hizmetler", f9, true, false),
                (" için aşağıda bilgileri yer alan personeller görevlendirilmiştir.", f9, false, false),
            };

            double sabitH = DrawRichWrappedText(gfx, segments, brush,
                contentLeft, y, contentW) + 2 * CellPadV;
            y += sabitH + 8;

            // Numaralı liste — asıl 1 kişi; yedekler virgülle ayrılmış, 2..N devam eder
            var satirlar = new List<(string numara, string ad, string rol, string gorev)>
            {
                ("1.", request.AsilGorevli?.Trim() ?? "", "Asıl", "Satın Alma Görevlisi"),
            };
            int sira = 2;
            foreach (var yedekAd in SplitYedekGorevliler(request.YedekGorevli))
            {
                satirlar.Add(($"{sira}.", yedekAd, "Yedek", "Satın Alma Görevlisi"));
                sira++;
            }

            const double ColGap = 28;

            // Tüm ad genişliklerini önceden ölç — sabit sütun hizası için
            double maxAdW = 0;
            foreach (var (numara, ad, _, _) in satirlar)
            {
                double w = gfx.MeasureString($"{numara}  {ad}", fRolBold).Width + FakeBoldOffset;
                if (w > maxAdW) maxAdW = w;
            }

            // Rol sütununda en geniş kelime "Yedek" — onu da ölç
            double maxRolW = 0;
            foreach (var (_, _, rol, _) in satirlar)
            {
                double w = gfx.MeasureString(rol, fRolBold).Width + FakeBoldOffset;
                if (w > maxRolW) maxRolW = w;
            }

            double colRolX  = contentLeft + CellPadH + maxAdW + ColGap;
            double colGorevX = colRolX + maxRolW + ColGap;

            foreach (var (numara, ad, rol, gorev) in satirlar)
            {
                double rowH = 26;

                // "1. Mehmet YILMAZ" — bold
                DrawFakeBold(gfx, $"{numara}  {ad}", fRolBold, brush,
                    new XRect(contentLeft + CellPadH, y + CellPadV, maxAdW + ColGap, rowH));

                // "Asıl" / "Yedek" — bold, sabit x
                DrawFakeBold(gfx, rol, fRolBold, brush,
                    new XRect(colRolX, y + CellPadV, maxRolW + ColGap, rowH));

                // "Satın Alma Görevlisi" — normal, sabit x
                gfx.DrawString(gorev, fGorev, brush,
                    new XRect(colGorevX, y + CellPadV, contentW - (colGorevX - contentLeft), rowH),
                    XStringFormats.TopLeft);

                y += rowH + 4;
            }
        }

        static IEnumerable<string> SplitYedekGorevliler(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                yield break;
            foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var ad = part.Trim();
                if (!string.IsNullOrEmpty(ad))
                    yield return ad;
            }
        }

        static List<string> CollectTalepNolari(ExportRequest request)
        {
            var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in request.Items)
            {
                if (item.RequestNumbersList != null)
                {
                    foreach (var no in item.RequestNumbersList)
                        if (!string.IsNullOrWhiteSpace(no))
                            set.Add(no.Trim());
                }
                else if (!string.IsNullOrWhiteSpace(item.RequestNumbers))
                {
                    foreach (var part in item.RequestNumbers.Split(',', ';'))
                    {
                        var t = part.Trim();
                        if (!string.IsNullOrEmpty(t))
                            set.Add(t);
                    }
                }
            }
            return set.ToList();
        }

        /// <summary>
        /// Segment bazlı satır kaydırmalı metin çizer. Dönen değer kullanılan yükseklik.
        /// </summary>
        static double DrawRichWrappedText(
            XGraphics g,
            List<(string text, XFont font, bool underline, bool fakeBold)> segments,
            XBrush brush,
            double left,
            double top,
            double maxWidth)
        {
            // Kelimelere ayır (boşlukları koru)
            var tokens = new List<(string text, XFont font, bool underline, bool fakeBold)>();
            foreach (var seg in segments)
            {
                if (string.IsNullOrEmpty(seg.text)) continue;
                int i = 0;
                while (i < seg.text.Length)
                {
                    int j = i;
                    if (char.IsWhiteSpace(seg.text[j]))
                    {
                        while (j < seg.text.Length && char.IsWhiteSpace(seg.text[j])) j++;
                    }
                    else
                    {
                        while (j < seg.text.Length && !char.IsWhiteSpace(seg.text[j])) j++;
                    }
                    tokens.Add((seg.text[i..j], seg.font, seg.underline, seg.fakeBold));
                    i = j;
                }
            }

            double lineH = segments.Count > 0
                ? segments.Max(s => s.font.GetHeight()) + 2
                : 12;
            double x = left;
            double y = top;

            foreach (var tok in tokens)
            {
                double w = g.MeasureString(tok.text, tok.font).Width
                           + (tok.fakeBold ? FakeBoldOffset : 0);

                // Satır başındaki boşlukları atla; satır ortasında taşarsa yeni satıra geç
                bool isSpace = tok.text.Length > 0 && char.IsWhiteSpace(tok.text[0]);
                if (x > left && x + w > left + maxWidth)
                {
                    x = left;
                    y += lineH;
                    if (isSpace) continue; // yeni satırda baştaki boşluğu yazma
                }
                else if (x <= left && isSpace)
                {
                    continue;
                }

                var rect = new XRect(x, y, w + 2, lineH);
                if (tok.fakeBold)
                    DrawFakeBold(g, tok.text, tok.font, brush, rect);
                else
                    g.DrawString(tok.text, tok.font, brush, rect, XStringFormats.TopLeft);

                if (tok.underline)
                {
                    double underlineY = y + tok.font.GetHeight() - 1;
                    g.DrawLine(new XPen(FormText, 0.7), x, underlineY, x + w, underlineY);
                }

                x += w;
            }

            return (y - top) + lineH;
        }

        static void DrawFakeBoldCentered(XGraphics g, string text, XFont font, XBrush brush, XRect rect)
        {
            foreach (var (dx, dy) in new[] { (FakeBoldOffset, 0.0), (0.0, 0.12), (FakeBoldOffset * 0.5, 0.08) })
            {
                g.DrawString(text, font, brush,
                    new XRect(rect.X + dx, rect.Y + dy, rect.Width, rect.Height),
                    XStringFormats.Center);
            }
            g.DrawString(text, font, brush, rect, XStringFormats.Center);
        }

        static void DrawFakeBold(XGraphics g, string text, XFont font, XBrush brush, XRect rect)
        {
            foreach (var (dx, dy) in new[] { (FakeBoldOffset, 0.0), (0.0, 0.12), (FakeBoldOffset * 0.5, 0.08) })
            {
                g.DrawString(text, font, brush,
                    new XRect(rect.X + dx, rect.Y + dy, rect.Width, rect.Height),
                    XStringFormats.TopLeft);
            }
            g.DrawString(text, font, brush, rect, XStringFormats.TopLeft);
        }

        static void DrawHLine(XGraphics g, double x, double w, double y) =>
            g.DrawLine(new XPen(XColors.Black, 0.55), x, y, x + w, y);

        static bool TryDrawLogo(XGraphics g, string? logoBase64, XRect bounds)
        {
            if (string.IsNullOrWhiteSpace(logoBase64))
                return false;
            var b64 = logoBase64.Trim();
            if (b64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var idx = b64.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) b64 = b64[(idx + 7)..].Trim();
            }
            try
            {
                var bytes = Convert.FromBase64String(b64);
                if (bytes.Length > 512 * 1024) return false;
                using var ms = new MemoryStream(bytes);
                using var img = XImage.FromStream(ms);
                double iw = img.PixelWidth * 72.0 / Math.Max(img.HorizontalResolution, 96);
                double ih = img.PixelHeight * 72.0 / Math.Max(img.VerticalResolution, 96);
                if (iw <= 0 || ih <= 0) return false;
                double s = Math.Min(bounds.Width / iw, bounds.Height / ih);
                double dw = iw * s, dh = ih * s;
                g.DrawImage(img,
                    bounds.X + (bounds.Width - dw) / 2,
                    bounds.Y + (bounds.Height - dh) / 2,
                    dw, dh);
                return true;
            }
            catch { return false; }
        }
    }
}
