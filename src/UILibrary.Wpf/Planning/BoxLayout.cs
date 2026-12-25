using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Planning;

/// <summary>Where the boxes and lines of a chart go.</summary>
internal sealed class BoxLayout
{
    public sealed record Placed(ChartBox Box, Rect Place, FormattedText Text, FormattedText? Detail);
    public sealed record Line(ChartBox From, ChartBox To, Point[] Points, bool HasArrow, string? Text = null, Point TextAt = default, bool IsTextLeft = false);

    public List<Placed> Boxes { get; } = [];
    public List<Line> Lines { get; } = [];
    public Size Size { get; private set; }

    public const double Smallest = 90, TextWidth = 150, Pad = 12;

    /// <summary>The texts of a box, and the room that they take.</summary>
    public static (FormattedText Text, FormattedText? Detail, Size Size) Measure(PlanInk ink, ChartBox box, double width = TextWidth)
    {
        var text = ink.Text(box.Text, bold: true, width: width, lines: 4);
        var detail = string.IsNullOrEmpty(box.Detail) ? null : ink.Text(box.Detail, "TextSecondary", size: 11.5, width: width, lines: 3);
        foreach (var part in new[] { text, detail }) if (part is not null) part.TextAlignment = TextAlignment.Center;
        // With its alignment a text takes the whole width that it was given, so that becomes what the longest line needs.
        var wide = Math.Ceiling(Math.Max(text.Width, detail?.Width ?? 0)) + 1;
        text.MaxTextWidth = wide;
        if (detail is not null) detail.MaxTextWidth = wide;
        return (text, detail, new Size(wide, text.Height + (detail is null ? 0 : detail.Height + 2)));
    }

    /// <summary>Moves everything so that it starts at zero, and takes its size.</summary>
    public BoxLayout Close()
    {
        if (Boxes.Count == 0) return this;
        var all = Rect.Empty;
        foreach (var box in Boxes) all.Union(box.Place);
        foreach (var line in Lines)
        {
            foreach (var point in line.Points) all.Union(point);
            if (line.Text is not null) all.Union(new Rect(line.TextAt.X - (line.IsTextLeft ? 40 : 0), line.TextAt.Y, 40, 14));
        }
        var by = new Vector(1 - Math.Floor(all.X), 1 - Math.Floor(all.Y));
        for (var i = 0; i < Boxes.Count; i++) Boxes[i] = Boxes[i] with { Place = Rect.Offset(Boxes[i].Place, by) };
        for (var i = 0; i < Lines.Count; i++) Lines[i] = Lines[i] with { Points = [.. Lines[i].Points.Select(p => p + by)], TextAt = Lines[i].TextAt + by };
        Size = new Size(Math.Ceiling(all.Width) + 2, Math.Ceiling(all.Height) + 2);
        return this;
    }

    /// <summary>
    /// Puts things in a row as near as possible to where each wants to be, in their order and with the given distances between their middles.
    /// Neighbors that would get too close share the way that is missing, so the squares of all distances stay the smallest.
    /// </summary>
    internal static double[] Spread(IReadOnlyList<double> wanted, IReadOnlyList<double> weights, IReadOnlyList<double> distances)
    {
        var offsets = new double[wanted.Count];
        for (var i = 1; i < offsets.Length; i++) offsets[i] = offsets[i - 1] + distances[i - 1];
        var groups = new List<(double Sum, double Weight, int Count)>();
        for (var i = 0; i < wanted.Count; i++)
        {
            groups.Add(((wanted[i] - offsets[i]) * weights[i], weights[i], 1));
            while (groups.Count > 1 && groups[^2].Sum / groups[^2].Weight > groups[^1].Sum / groups[^1].Weight)
            {
                var last = groups[^1];
                groups.RemoveAt(groups.Count - 1);
                groups[^1] = (groups[^1].Sum + last.Sum, groups[^1].Weight + last.Weight, groups[^1].Count + last.Count);
            }
        }
        var places = new double[wanted.Count];
        var at = 0;
        foreach (var (sum, weight, count) in groups)
            for (var i = 0; i < count; i++, at++) places[at] = sum / weight + offsets[at];
        return places;
    }
}
