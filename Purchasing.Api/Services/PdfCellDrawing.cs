using System.Collections.Generic;
using System.Text;
using PdfSharp.Drawing;

namespace Purchasing.Api.Services;

/// <summary>PdfSharp tablo hücresi çizimi — XTextFormatter koordinat/hizalama sorunlarını önler.</summary>
internal static class PdfCellDrawing
{
    public static void DrawTableHeaderCell(
        XGraphics g, string text, double x, double y, double wCol, double hCell, XFont font, XBrush brush)
    {
        const double padH = 3;
        double innerW = Math.Max(4, wCol - 2 * padH);
        var lines = WrapLines(g, text, font, innerW);
        if (lines.Count > 2)
            lines = lines.GetRange(0, 2);

        double lineH = font.Size * 1.22;
        const int slotLines = 2;
        double slotH = slotLines * lineH;
        double contentH = lines.Count * lineH;
        double startY = y + (hCell - slotH) / 2 + (slotH - contentH) / 2;
        var clip = new XRect(x + padH, y + 1, innerW, hCell - 2);
        var gs = g.Save();
        try
        {
            g.IntersectClip(clip);
            for (int i = 0; i < lines.Count; i++)
            {
                var lineRect = new XRect(x + padH, startY + i * lineH, innerW, lineH);
                g.DrawString(lines[i], font, brush, lineRect, XStringFormats.Center);
            }
        }
        finally
        {
            g.Restore(gs);
        }
    }

    public static void DrawTableHeaderCellLeft(
        XGraphics g, string text, double x, double y, double wCol, double hCell, XFont font, XBrush brush)
    {
        const double padH = 3;
        double innerW = Math.Max(4, wCol - 2 * padH);
        var lines = WrapLines(g, text, font, innerW);
        if (lines.Count > 2)
            lines = lines.GetRange(0, 2);

        double lineH = font.Size * 1.22;
        const int slotLines = 2;
        double slotH = slotLines * lineH;
        double contentH = lines.Count * lineH;
        double startY = y + (hCell - slotH) / 2 + (slotH - contentH) / 2;
        var clip = new XRect(x + padH, y + 1, innerW, hCell - 2);
        var gs = g.Save();
        try
        {
            g.IntersectClip(clip);
            for (int i = 0; i < lines.Count; i++)
            {
                var lineRect = new XRect(x + padH, startY + i * lineH, innerW, lineH);
                g.DrawString(lines[i], font, brush, lineRect, XStringFormats.TopLeft);
            }
        }
        finally
        {
            g.Restore(gs);
        }
    }

    public static double MeasureDateTimeStackHeight(XFont font) => font.Size * 1.22 * 2;

    /// <summary>Tarih üstte, saat altta — hücre içinde yatay/dikey ortalı.</summary>
    public static void DrawCellCenterDateTimeStack(
        XGraphics g, string dateLine, string timeLine, XFont font, XBrush brush, XRect cell)
    {
        double lineH = font.Size * 1.22;
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(dateLine) || dateLine == "—")
        {
            DrawCellCenterClipped(g, "—", font, brush, cell);
            return;
        }

        lines.Add(dateLine);
        if (!string.IsNullOrWhiteSpace(timeLine))
            lines.Add(timeLine);

        double contentH = lines.Count * lineH;
        double startY = cell.Y;
        var gs = g.Save();
        try
        {
            g.IntersectClip(cell);
            for (int i = 0; i < lines.Count; i++)
            {
                var lineRect = new XRect(cell.X, startY + i * lineH, cell.Width, lineH);
                g.DrawString(lines[i], font, brush, lineRect, XStringFormats.Center);
            }
        }
        finally
        {
            g.Restore(gs);
        }
    }

    static void DrawCellCenterClipped(XGraphics g, string? text, XFont font, XBrush brush, XRect cellRect)
    {
        text ??= "";
        if (string.IsNullOrEmpty(text)) return;
        var size = g.MeasureString(text, font);
        double textH = Math.Max(size.Height, font.Size * 1.05);
        double y = cellRect.Y + Math.Max(0, (cellRect.Height - textH) / 2);
        var layout = new XRect(cellRect.X, y, cellRect.Width, textH);
        var gs = g.Save();
        try
        {
            g.IntersectClip(cellRect);
            g.DrawString(text, font, brush, layout, XStringFormats.Center);
        }
        finally
        {
            g.Restore(gs);
        }
    }

    public static void DrawCellLeftWrapped(XGraphics g, string? text, XFont font, XBrush brush, XRect cell)
    {
        text = string.IsNullOrWhiteSpace(text) ? "—" : text.Trim();
        var lines = WrapLines(g, text, font, Math.Max(4, cell.Width));
        double lineH = font.Size * 1.28;
        var gs = g.Save();
        try
        {
            g.IntersectClip(cell);
            double y = cell.Y;
            foreach (var line in lines)
            {
                if (y + lineH > cell.Y + cell.Height + 0.5)
                    break;
                g.DrawString(line, font, brush, new XRect(cell.X, y, cell.Width, lineH), XStringFormats.TopLeft);
                y += lineH;
            }
        }
        finally
        {
            g.Restore(gs);
        }
    }

    public static double MeasureWrappedHeight(XGraphics g, string? text, XFont font, double maxWidth, double maxHeight)
    {
        text = string.IsNullOrWhiteSpace(text) ? "—" : text.Trim();
        int lines = WrapLines(g, text, font, Math.Max(4, maxWidth)).Count;
        double lineH = font.Size * 1.28;
        return Math.Min(lines * lineH, maxHeight);
    }

    public static List<string> WrapLines(XGraphics g, string text, XFont font, double maxWidth)
    {
        if (string.IsNullOrEmpty(text))
            return new List<string> { "" };

        if (g.MeasureString(text, font).Width <= maxWidth)
            return new List<string> { text };

        var result = new List<string>();
        var words = text.Split(' ');
        var line = new StringBuilder();
        foreach (var word in words)
        {
            if (line.Length == 0)
            {
                line.Append(word);
                continue;
            }

            var test = line + " " + word;
            if (g.MeasureString(test, font).Width > maxWidth)
            {
                result.Add(line.ToString());
                line.Clear().Append(word);
            }
            else
            {
                line.Clear().Append(test);
            }
        }

        if (line.Length > 0)
            result.Add(line.ToString());

        return result.Count > 0 ? result : new List<string> { text };
    }
}
