using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>The frame, heading and title block of the pages that are not wiring diagrams.</summary>
public static class TitleStrip
{
    /// <summary>From the edge of the paper to the frame, and the height of the title block.</summary>
    public const double Margin = 38, Height = 44;

    /// <summary>A3 or ANSI B, landscape, in units of 1/96 inch.</summary>
    public static Size PageSizeOf(WiringProject project)
    {
        var paper = PaperSizes.Find(project.Convention == DrawingConvention.Iec ? "A3" : "ANSI B")!;
        return new Size(paper.HeightInMillimeters / 25.4 * 96, paper.WidthInMillimeters / 25.4 * 96);
    }

    /// <param name="sheet">Number and title of the sheet, for <see cref="WiringProject.TitleBlock"/>.</param>
    public static void Draw(DrawingContext context, DrawingPalette palette, Size page, WiringProject project, string heading, string about, string sheet, int number, int count)
    {
        FormattedText Text(string text, double size, Brush brush, double width, bool bold = false) => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(palette.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, brush, 1.25)
            { MaxTextWidth = Math.Max(10, width), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        var (line, thin) = (new Pen(palette.Line, 1), new Pen(palette.Muted, 0.7));
        context.DrawRectangle(palette.Plate, null, new Rect(page));
        context.DrawRectangle(null, line, new Rect(Margin, Margin, page.Width - 2 * Margin, page.Height - 2 * Margin));
        var room = page.Width - 2 * Margin - 32;
        context.DrawText(Text(heading, 20, palette.Text, room, bold: true), new Point(Margin + 16, Margin + 10));
        context.DrawText(Text(about, 12, palette.Muted, room), new Point(Margin + 16, Margin + 40));

        LegendDetail[] cells = [.. project.TitleBlock(sheet), new("Page", $"{number} of {count}")];
        var wide = (page.Width - 2 * Margin) / cells.Length;
        var top = page.Height - Margin - Height;
        context.DrawLine(line, new Point(Margin, top), new Point(page.Width - Margin, top));
        for (var i = 0; i < cells.Length; i++)
        {
            var x = Margin + i * wide;
            if (i > 0) context.DrawLine(thin, new Point(x, top), new Point(x, top + Height));
            context.DrawText(Text(cells[i].Name, 9.5, palette.Muted, wide - 16), new Point(x + 8, top + 5));
            context.DrawText(Text(cells[i].Value, 12, palette.Text, wide - 16), new Point(x + 8, top + 20));
        }
    }
}
