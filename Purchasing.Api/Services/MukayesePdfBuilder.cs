using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Purchasing.Api.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Drawing.Layout;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace Purchasing.Api.Services
{

    /// <summary>Piyasa Fiyat Araştırma Formu — ANA ŞABLON_6046 / orn-degerlendirme-fiyat-arastirma.pdf.</summary>
    public static class MukayesePdfBuilder
    {
        static readonly object PdfFontResolverLock = new();

        static string PdfFontFamily => PdfFontResolver.ResolvedFontFamily;
        const double Margin = 40;
        const double FooterReserve = 28;
        const double LogoWidth = 130;
        const double LogoHeight = 55;
        const double ParagraphIndent = 28;
        const double TableRowMinHeight = 16;
        const double TableHeaderCellPadV = 1;
        const double TableCellPadH = 3;
        const double TableCellPadV = 2;
        const double TableHeaderMinHeight = 10;
        const double TableHeaderMaxHeight = 16;
        const double FakeBoldOffset = 0.32;

        static readonly XColor MutedColor = XColor.FromArgb(255, 80, 80, 80);
        static readonly XColor FormText = XColor.FromArgb(255, 26, 26, 26);
        static readonly XPen TableRulePen = new(XColor.FromArgb(255, 190, 190, 190), 0.35);
        static readonly XBrush TableHeaderFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
        static readonly XBrush TableRowAltFill = new XSolidBrush(XColor.FromArgb(255, 241, 240, 220));
        static readonly XBrush TableRowFill = new XSolidBrush(XColors.White);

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

        public static void Write(ExportRequest request, Stream stream)
        {
            EnsurePdfFontResolver();
            MukayeseExportCommon.PrepareExportLogo(request);

            var doc = new PdfDocument();
            doc.Info.Title = FiyatArastirmaPdfConstants.DocumentTitle;

            var ctx = new PdfContext(doc, request);
            ctx.DrawDocument();
            ctx.DisposeGfx();
            AppendFooters(doc);
            doc.Save(stream, false);
        }

        static bool UsePerSupplierCopies(ExportRequest request, int selectedCount) =>
            request.EconomicOfferPerSupplierCopy == true && selectedCount > 1;

        public static (
            bool FontResolverOk,
            string? FontResolverDetail,
            bool PdfWriteOk,
            long? StreamLengthBytes,
            string? PdfError) RunDiagnostics(ExportRequest request)
        {
            try
            {
                EnsurePdfFontResolver();
            }
            catch (Exception ex)
            {
                return (false, ex.Message, false, null, null);
            }

            var resolverName = GlobalFontSettings.FontResolver?.GetType().Name ?? "null";
            try
            {
                using var ms = new MemoryStream();
                Write(request, ms);
                return (true, resolverName, true, ms.Length, null);
            }
            catch (Exception ex)
            {
                return (true, resolverName, false, null, ex.Message);
            }
        }

        static void AppendFooters(PdfDocument doc)
        {
            int total = doc.PageCount;
            var font = new XFont(PdfFontFamily, 7);
            var brush = new XSolidBrush(MutedColor);
            for (int i = 0; i < total; i++)
            {
                var page = doc.Pages[i];
                using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                double w = page.Width.Point;
                double h = page.Height.Point;
                gfx.DrawString($"Sayfa {i + 1} / {total}", font, brush,
                    new XRect(Margin, h - Margin - 10, w - 2 * Margin, 10), XStringFormats.BottomCenter);
            }
        }

        static double MeasureWrappedHeight(string text, XFont font, double width, double maxHeight,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            if (string.IsNullOrEmpty(text))
                return Math.Max(font.Size * 1.2, 10);
            using var d = new PdfDocument();
            d.AddPage();
            using var gfx = XGraphics.FromPdfPage(d.Pages[0]);
            var tf = new XTextFormatter(gfx) { Alignment = alignment };
            var rect = new XRect(0, 0, Math.Max(8, width), maxHeight);
            tf.DrawString(text, font, XBrushes.Black, rect, XStringFormats.TopLeft);
            double h = tf.LayoutRectangle.Height;
            if (h <= 0 || double.IsNaN(h) || h >= maxHeight * 0.9)
                h = font.Size * 1.35 * Math.Max(1, Math.Ceiling(text.Length / Math.Max(8, width / (font.Size * 0.5))));
            return Math.Clamp(h + 2, font.Size * 1.1, maxHeight);
        }

        static void DrawWrapped(XGraphics g, string? text, XFont font, XBrush brush, XRect rect,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            var tf = new XTextFormatter(g) { Alignment = alignment };
            tf.DrawString(text ?? "", font, brush, rect, XStringFormats.TopLeft);
        }

        /// <summary>Belge başlığı — diğer PDF çıktılarıyla aynı sahte kalın efekti.</summary>
        static void DrawDocumentTitle(XGraphics g, string text, XFont font, XBrush brush, XRect rect)
        {
            const double d = 0.5;
            DrawWrapped(g, text, font, brush,
                new XRect(rect.X + d, rect.Y, rect.Width, rect.Height), XParagraphAlignment.Center);
            DrawWrapped(g, text, font, brush,
                new XRect(rect.X + d * 0.5, rect.Y + 0.12, rect.Width, rect.Height), XParagraphAlignment.Center);
            DrawWrapped(g, text, font, brush,
                new XRect(rect.X, rect.Y + 0.08, rect.Width, rect.Height), XParagraphAlignment.Center);
            DrawWrapped(g, text, font, brush, rect, XParagraphAlignment.Center);
        }

        static void DrawTextWrappedClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment = XParagraphAlignment.Left)
        {
            text ??= "";
            var gs = g.Save();
            try
            {
                g.IntersectClip(clipRect);
                var tf = new XTextFormatter(g) { Alignment = alignment };
                tf.DrawString(text, font, brush, clipRect, XStringFormats.TopLeft);
            }
            finally
            {
                g.Restore(gs);
            }
        }

        static void DrawTextWrappedClippedVCentered(XGraphics g, string? text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            text ??= "";
            if (string.IsNullOrEmpty(text)) return;

            double textH = MeasureWrappedHeight(text, font, clipRect.Width, clipRect.Height, alignment);
            textH = Math.Min(textH, clipRect.Height);
            double yOffset = Math.Max(0, (clipRect.Height - textH) / 2);
            var layoutRect = new XRect(clipRect.X, clipRect.Y + yOffset, clipRect.Width, textH);
            DrawTextWrappedClipped(g, text, font, brush, layoutRect, alignment);
        }

        static void DrawFakeBoldWrappedClippedVCentered(XGraphics g, string text, XFont font, XBrush brush, XRect clipRect,
            XParagraphAlignment alignment)
        {
            DrawTextWrappedClippedVCentered(g, text, font, brush, clipRect, alignment);
            DrawTextWrappedClippedVCentered(g, text, font, brush,
                new XRect(clipRect.X + FakeBoldOffset, clipRect.Y, clipRect.Width, clipRect.Height), alignment);
        }

        static void DrawColumnVerticals(XGraphics g, double left, double top, double bottom, double[] colWidths)
        {
            double x = left;
            g.DrawLine(TableRulePen, x, top, x, bottom);
            foreach (var w in colWidths)
            {
                x += w;
                g.DrawLine(TableRulePen, x, top, x, bottom);
            }
        }

        static double MeasureTableHeaderRowHeight(string[] headers, double[] colWidths, XFont font,
            XParagraphAlignment[] alignments)
        {
            double h = TableHeaderMinHeight;
            for (int i = 0; i < headers.Length; i++)
            {
                double innerW = Math.Max(8, colWidths[i] - 2 * TableCellPadH);
                double textH = MeasureWrappedHeight(headers[i], font, innerW, 18, alignments[i]);
                h = Math.Max(h, textH + 2 * TableHeaderCellPadV);
            }

            return Math.Min(TableHeaderMaxHeight, Math.Ceiling(h));
        }

        static void DrawTableHeaderCell(XGraphics g, string text, double x, double y, double wCol, double hCell, XFont font,
            XParagraphAlignment alignment)
        {
            var clipRect = new XRect(
                x + TableCellPadH,
                y + TableHeaderCellPadV,
                wCol - 2 * TableCellPadH,
                hCell - 2 * TableHeaderCellPadV);
            DrawFakeBoldWrappedClippedVCentered(g, text, font, new XSolidBrush(FormText), clipRect, alignment);
        }

        static bool TryDrawLogo(XGraphics g, string? logoBase64, XRect bounds)
        {
            if (string.IsNullOrWhiteSpace(logoBase64))
                return false;

            var b64 = logoBase64.Trim();
            if (b64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var idx = b64.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                    b64 = b64[(idx + 7)..].Trim();
            }

            try
            {
                var bytes = Convert.FromBase64String(b64);
                if (bytes.Length > 512 * 1024)
                    return false;
                using var ms = new MemoryStream(bytes);
                using var img = XImage.FromStream(ms);
                double iw = img.PixelWidth * 72.0 / Math.Max(img.HorizontalResolution, 96);
                double ih = img.PixelHeight * 72.0 / Math.Max(img.VerticalResolution, 96);
                if (iw <= 0 || ih <= 0)
                    return false;
                double s = Math.Min(bounds.Width / iw, bounds.Height / ih);
                double dw = iw * s;
                double dh = ih * s;
                var r = new XRect(bounds.X, bounds.Y + (bounds.Height - dh) / 2, dw, dh);
                g.DrawImage(img, r);
                return true;
            }
            catch
            {
                return false;
            }
        }

        sealed class PdfContext
        {
            readonly PdfDocument _doc;
            readonly ExportRequest _req;
            readonly string _headerLine;
            readonly string _evaluationDate;
            readonly List<MukayeseExportCommon.FiyatArastirmaSupplierRow> _allSuppliers;
            readonly List<MukayeseExportCommon.FiyatArastirmaSupplierRow> _selectedAll;
            List<MukayeseExportCommon.FiyatArastirmaSupplierRow> _selectedSuppliers;
            PdfPage? _page;
            XGraphics? _gfx;
            double _y;
            bool _omitContinuationHeaderOnce;

            readonly XFont _f8;
            readonly XFont _f8Bold;
            readonly XFont _f9;
            readonly XFont _f14Bold;

            public PdfContext(PdfDocument doc, ExportRequest req)
            {
                _doc = doc;
                _req = req;
                _headerLine = MukayeseExportCommon.FormatDocumentHeaderValuesLine(req);
                _evaluationDate = MukayeseExportCommon.FormatDocumentHeaderDate(req.DocumentDate);
                _allSuppliers = MukayeseExportCommon.EnumerateAllSupplierTotals(req);
                _selectedAll = MukayeseExportCommon.EnumerateSelectedSupplierTotals(req);
                _selectedSuppliers = _selectedAll;
                _f8 = new XFont(PdfFontFamily, 8);
                _f8Bold = new XFont(PdfFontFamily, 8, XFontStyleEx.Bold);
                _f9 = new XFont(PdfFontFamily, 9);
                _f14Bold = new XFont(PdfFontResolver.TitleFontFamily, 14, XFontStyleEx.Bold);
            }

            double ContentWidth => _page!.Width.Point - 2 * Margin;
            double MaxY => _page!.Height.Point - Margin - FooterReserve;

            public void DisposeGfx() => _gfx?.Dispose();

            void NewPage()
            {
                _gfx?.Dispose();
                _page = _doc.AddPage();
                _page.Size = PageSize.A4;
                _gfx = XGraphics.FromPdfPage(_page);
                _y = Margin;
                bool omit = _omitContinuationHeaderOnce;
                _omitContinuationHeaderOnce = false;
                if (_doc.PageCount > 1 && !omit)
                    DrawTopHeader();
            }

            void DrawTopHeader()
            {
                if (_gfx == null) return;
                double h = MeasureWrappedHeight(_headerLine, _f9, ContentWidth, 24, XParagraphAlignment.Right);
                DrawWrapped(_gfx, _headerLine, _f9, new XSolidBrush(MutedColor),
                    new XRect(Margin, _y, ContentWidth, h), XParagraphAlignment.Right);
                _y += h + 8;
            }

            void EnsureSpace(double h)
            {
                if (_y + h <= MaxY) return;
                    NewPage();
            }

            public void DrawDocument()
            {
                if (UsePerSupplierCopies(_req, _selectedAll.Count))
                {
                    for (int i = 0; i < _selectedAll.Count; i++)
                    {
                        _selectedSuppliers = new List<MukayeseExportCommon.FiyatArastirmaSupplierRow>
                        {
                            _selectedAll[i],
                        };
                        DrawSingleForm(isAdditionalFormCopy: i > 0);
                    }

                    return;
                }

                _selectedSuppliers = _selectedAll;
                DrawSingleForm(isAdditionalFormCopy: false);
            }

            void DrawSingleForm(bool isAdditionalFormCopy)
            {
                if (isAdditionalFormCopy)
                    _omitContinuationHeaderOnce = true;
                NewPage();
                DrawFirstPageHeader();
                DrawIntro();
                DrawQuoteTable();
                DrawEvaluationParagraph();
                DrawEconomicSection();
                DrawSignatureBlock();
                DrawAttachmentsFooter();
            }

            void DrawFirstPageHeader()
            {
                if (_gfx == null) return;
                double top = _y;
                TryDrawLogo(_gfx, _req.LogoBase64, new XRect(Margin, top, LogoWidth, LogoHeight));

                double metaW = ContentWidth - LogoWidth - 12;
                double headerH = MeasureWrappedHeight(_headerLine, _f9, metaW, 24, XParagraphAlignment.Right);
                DrawWrapped(_gfx, _headerLine, _f9, new XSolidBrush(MutedColor),
                    new XRect(Margin + LogoWidth + 12, top, metaW, headerH), XParagraphAlignment.Right);

                double titleY = top + LogoHeight + 8;
                double titleH = MeasureWrappedHeight(FiyatArastirmaPdfConstants.DocumentTitle, _f14Bold, ContentWidth, 40,
                    XParagraphAlignment.Center);
                DrawDocumentTitle(_gfx, FiyatArastirmaPdfConstants.DocumentTitle, _f14Bold, new XSolidBrush(FormText),
                    new XRect(Margin, titleY, ContentWidth, titleH));
                _y = titleY + titleH + 14;
            }

            void DrawIntro()
            {
                double h = MeasureWrappedHeight(FiyatArastirmaPdfConstants.IntroParagraph, _f8, ContentWidth - ParagraphIndent, 48);
                EnsureSpace(h + 10);
                DrawWrapped(_gfx!, FiyatArastirmaPdfConstants.IntroParagraph, _f8, new XSolidBrush(FormText),
                    new XRect(Margin + ParagraphIndent, _y, ContentWidth - ParagraphIndent, h));
                _y += h + 12;
            }

            void DrawQuoteTable()
            {
                double colSira = ContentWidth * 0.10;
                double colAmount = ContentWidth * 0.22;
                double colBidder = ContentWidth - colSira - colAmount;
                double[] cw = { colSira, colBidder, colAmount };
                string[] headers =
                {
                FiyatArastirmaPdfConstants.ColSira,
                FiyatArastirmaPdfConstants.ColBidder,
                FiyatArastirmaPdfConstants.ColAmount,
            };
                var aligns = new[]
                {
                XParagraphAlignment.Center,
                XParagraphAlignment.Left,
                XParagraphAlignment.Center,
            };

                double headerH = MeasureTableHeaderRowHeight(headers, cw, _f8Bold, aligns);
                EnsureSpace(headerH + TableRowMinHeight * Math.Max(1, _allSuppliers.Count));
                double x0 = Margin;
                double tableTop = _y;

                _gfx!.DrawRectangle(TableHeaderFill, x0, tableTop, ContentWidth, headerH);
                _gfx.DrawLine(TableRulePen, x0, tableTop, x0 + ContentWidth, tableTop);
                double hx = x0;
                for (int i = 0; i < headers.Length; i++)
                {
                    DrawTableHeaderCell(_gfx, headers[i], hx, tableTop, cw[i], headerH, _f8Bold, aligns[i]);
                    hx += cw[i];
                }

                _gfx.DrawLine(TableRulePen, x0, tableTop + headerH, x0 + ContentWidth, tableTop + headerH);
                _y = tableTop + headerH;

                for (int i = 0; i < _allSuppliers.Count; i++)
                {
                    var supplier = _allSuppliers[i];
                    string bidder = supplier.SupplierDisplay ?? "";
                    string amount = MukayeseExportCommon.FormatAmountWithCurrency(_req, supplier.TotalAmount);
                    double rowH = Math.Max(TableRowMinHeight,
                        Math.Max(
                            MeasureWrappedHeight(bidder, _f8, cw[1] - 2 * TableCellPadH, 48),
                            MeasureWrappedHeight(amount, _f8, cw[2] - 2 * TableCellPadH, 24)) + 2 * TableCellPadV);
                    EnsureSpace(rowH);
                    double rowY = _y;
                    var rowBrush = i % 2 == 1 ? TableRowAltFill : TableRowFill;
                    _gfx.DrawRectangle(rowBrush, x0, rowY, ContentWidth, rowH);
                    DrawBodyCell((i + 1).ToString(), _f8, x0, rowY, cw[0], rowH, XParagraphAlignment.Center);
                    DrawBodyCell(bidder, _f8, x0 + cw[0], rowY, cw[1], rowH, XParagraphAlignment.Left);
                    DrawBodyCell(amount, _f8, x0 + cw[0] + cw[1], rowY, cw[2], rowH, XParagraphAlignment.Center);
                    _gfx.DrawLine(TableRulePen, x0, rowY + rowH, x0 + ContentWidth, rowY + rowH);
                    _y += rowH;
                }

                DrawColumnVerticals(_gfx, x0, tableTop, _y, cw);
                _y += 14;
            }

            void DrawEvaluationParagraph()
            {
                bool multi = _selectedSuppliers.Count > 1;
                string text = multi
                    ? FiyatArastirmaPdfConstants.EvaluationParagraphPlural
                    : FiyatArastirmaPdfConstants.EvaluationParagraphSingular;
                double h = MeasureWrappedHeight(text, _f8, ContentWidth - ParagraphIndent, 72);
                EnsureSpace(h + 12);
                DrawWrapped(_gfx!, text, _f8, new XSolidBrush(FormText),
                    new XRect(Margin + ParagraphIndent, _y, ContentWidth - ParagraphIndent, h));
                _y += h + 14;
            }

            void DrawEconomicSection()
            {
                bool multi = _selectedSuppliers.Count > 1;
                string title = multi
                    ? FiyatArastirmaPdfConstants.EconomicOfferTitlePlural
                    : FiyatArastirmaPdfConstants.EconomicOfferTitleSingular;
                DrawEconomicTable(multi, title);
            }

            void DrawEconomicTable(bool multi, string title)
            {
                const double labelRatio = 0.30;
                const double colonRatio = 0.03;
                double labelW = ContentWidth * labelRatio;
                double colonW = ContentWidth * colonRatio;
                double valueAreaW = ContentWidth - labelW - colonW;
                int valueCols = multi ? Math.Max(1, _selectedSuppliers.Count) : 1;
                double valueColW = valueAreaW / valueCols;

                var rows = BuildEconomicRows(multi, valueCols);
                double x0 = Margin;
                double tableTop = _y;

                double headerH = MeasureTableHeaderRowHeight(
                    new[] { title },
                    new[] { ContentWidth },
                    _f8Bold,
                    new[] { XParagraphAlignment.Left });
                EnsureSpace(headerH + TableRowMinHeight * rows.Count);

                _gfx!.DrawRectangle(TableHeaderFill, x0, tableTop, ContentWidth, headerH);
                _gfx.DrawLine(TableRulePen, x0, tableTop, x0 + ContentWidth, tableTop);
                DrawTableHeaderCell(_gfx, title, x0, tableTop, ContentWidth, headerH, _f8Bold, XParagraphAlignment.Left);
                _gfx.DrawLine(TableRulePen, x0, tableTop + headerH, x0 + ContentWidth, tableTop + headerH);
                _y = tableTop + headerH;

                double valueSplitBottom = tableTop + headerH;
                for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
                {
                    var row = rows[rowIndex];
                    double rowH = Math.Max(TableRowMinHeight, row.Values.Max(v =>
                        MeasureWrappedHeight(v, _f8,
                            row.MergeValues ? valueAreaW - 2 * TableCellPadH : valueColW - 2 * TableCellPadH, 48)) + 2 * TableCellPadV);
                    EnsureSpace(rowH);

                double rowY = _y;
                    _gfx.DrawRectangle(TableRowFill, x0, rowY, ContentWidth, rowH);
                    DrawBodyCell(row.Label, _f8Bold, x0, rowY, labelW, rowH, XParagraphAlignment.Left);
                    DrawBodyCell(":", _f8, x0 + labelW, rowY, colonW, rowH, XParagraphAlignment.Center);

                    if (row.MergeValues)
                    {
                        DrawBodyCell(row.Values[0], _f8, x0 + labelW + colonW, rowY, valueAreaW, rowH,
                            XParagraphAlignment.Left);
                    }
                    else
                    {
                        for (int i = 0; i < valueCols; i++)
                        {
                            string val = i < row.Values.Length ? row.Values[i] : "";
                            DrawBodyCell(val, _f8, x0 + labelW + colonW + i * valueColW, rowY, valueColW, rowH,
                                multi ? XParagraphAlignment.Center : XParagraphAlignment.Left);
                        }
                    }

                    _gfx.DrawLine(TableRulePen, x0, rowY + rowH, x0 + ContentWidth, rowY + rowH);
                    _y += rowH;
                    if (!row.MergeValues)
                        valueSplitBottom = _y;
                }

                // Etiket / iki nokta / dış çerçeve dikeyleri tam yükseklik
                DrawColumnVerticals(_gfx, x0, tableTop, _y, new[] { labelW, colonW, valueAreaW });
                // Firma kolon çentikleri yalnızca birleşik olmayan satırlara kadar
                if (valueCols > 1)
                {
                    double vx = x0 + labelW + colonW;
                    for (int i = 0; i < valueCols - 1; i++)
                    {
                        vx += valueColW;
                        _gfx.DrawLine(TableRulePen, vx, tableTop, vx, valueSplitBottom);
                    }
                }
                _y += 14;
            }

            sealed class EconomicRow
            {
                public string Label { get; init; } = "";
                public string[] Values { get; init; } = Array.Empty<string>();
                public bool MergeValues { get; init; }
            }

            List<EconomicRow> BuildEconomicRows(bool multi, int valueCols)
            {
                if (_selectedSuppliers.Count == 0)
                {
                    return new List<EconomicRow>
                    {
                        new EconomicRow { Label = FiyatArastirmaPdfConstants.ContractorLabel, Values = new[] { "—" } },
                        new EconomicRow { Label = FiyatArastirmaPdfConstants.OfferAmountLabel, Values = new[] { "—" } },
                        new EconomicRow
                        {
                            Label = FiyatArastirmaPdfConstants.EvaluationDateLabel,
                            Values = new[] { _evaluationDate },
                            MergeValues = multi,
                        },
                    };
                }

                if (!multi)
                {
                    var s = _selectedSuppliers[0];
                    return new List<EconomicRow>
                    {
                        new EconomicRow { Label = FiyatArastirmaPdfConstants.ContractorLabel, Values = new[] { s.SupplierDisplay } },
                        new EconomicRow
                        {
                            Label = FiyatArastirmaPdfConstants.OfferAmountLabel,
                            Values = new[] { MukayeseExportCommon.FormatAmountWithCurrency(_req, s.TotalAmount) },
                        },
                        new EconomicRow
                        {
                            Label = FiyatArastirmaPdfConstants.EvaluationDateLabel,
                            Values = new[] { _evaluationDate },
                        },
                    };
                }

                return new List<EconomicRow>
                {
                    new EconomicRow
                    {
                        Label = FiyatArastirmaPdfConstants.ContractorLabel,
                        Values = _selectedSuppliers.Select(s => s.SupplierDisplay).ToArray(),
                    },
                    new EconomicRow
                    {
                        Label = FiyatArastirmaPdfConstants.OfferAmountLabel,
                        Values = _selectedSuppliers
                            .Select(s => MukayeseExportCommon.FormatAmountWithCurrency(_req, s.TotalAmount))
                            .ToArray(),
                    },
                    new EconomicRow
                    {
                        Label = FiyatArastirmaPdfConstants.EvaluationDateLabel,
                        Values = new[] { _evaluationDate },
                        MergeValues = true,
                    },
                };
            }

            static double[] BuildEconomicColumnWidths(double labelW, double colonW, double valueAreaW, double valueColW,
                int valueCols, bool mergeValues)
            {
                if (mergeValues)
                    return new[] { labelW, colonW, valueAreaW };
                var widths = new double[2 + valueCols];
                widths[0] = labelW;
                widths[1] = colonW;
                for (int i = 0; i < valueCols; i++)
                    widths[2 + i] = valueColW;
                return widths;
            }

            void DrawSignatureBlock()
            {
                EnsureSpace(66);
                _y += 20;
                double half = ContentWidth / 2;
                string poName = FirstNonEmpty(_req.AlimGorevlisiAdSoyad, _req.AsilGorevli);
                string gmName = _req.GenelMudurAdi?.Trim() ?? "";
                var brush = new XSolidBrush(FormText);

                if (!string.IsNullOrEmpty(poName))
                {
                    _gfx!.DrawString(poName, _f8Bold, brush,
                        new XRect(Margin, _y, half - 8, 14), XStringFormats.TopCenter);
                }

                if (!string.IsNullOrEmpty(gmName))
                {
                    _gfx!.DrawString(gmName, _f8Bold, brush,
                        new XRect(Margin + half + 8, _y, half - 16, 14), XStringFormats.TopCenter);
                }

                _y += 16;
                _gfx!.DrawString(FiyatArastirmaPdfConstants.PurchasingOfficerTitle, _f8, brush,
                    new XRect(Margin, _y, half - 8, 14), XStringFormats.TopCenter);
                _gfx.DrawString(FiyatArastirmaPdfConstants.GeneralManagerTitle, _f8, brush,
                    new XRect(Margin + half + 8, _y, half - 16, 14), XStringFormats.TopCenter);
                _y += 28;
            }

            void DrawAttachmentsFooter()
            {
                const double blockH = 34;
                double bottomY = _page!.Height.Point - Margin - FooterReserve - blockH;
                var brush = new XSolidBrush(FormText);

                _gfx!.DrawString(FiyatArastirmaPdfConstants.AttachmentsTitle, _f8, brush,
                    new XRect(Margin, bottomY, ContentWidth, 12), XStringFormats.TopLeft);

                double ek1Y = bottomY + 14;
                _gfx.DrawString(FiyatArastirmaPdfConstants.AttachmentEk1, _f8, brush,
                    new XRect(Margin, ek1Y, ContentWidth * 0.18, 12), XStringFormats.TopLeft);
                _gfx.DrawString(
                    FiyatArastirmaPdfConstants.BuildAttachmentDescription(_allSuppliers.Count),
                    _f8,
                    brush,
                    new XRect(Margin, ek1Y, ContentWidth, 12),
                    XStringFormats.TopRight);
            }

            static string FirstNonEmpty(params string?[] values)
            {
                foreach (var v in values)
                {
                    if (!string.IsNullOrWhiteSpace(v))
                        return v.Trim();
                }

                return "";
            }

            void DrawBodyCell(string? text, XFont font, double x, double y, double w, double h,
                XParagraphAlignment alignment)
            {
                var cell = new XRect(
                    x + TableCellPadH,
                    y + TableCellPadV,
                    w - 2 * TableCellPadH,
                    h - 2 * TableCellPadV);
                DrawTextWrappedClippedVCentered(_gfx!, text, font, new XSolidBrush(FormText), cell, alignment);
            }
        }
    }
}