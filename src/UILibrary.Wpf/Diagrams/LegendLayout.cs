using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

internal enum LegendItemKind { Heading, Note, Detail, Symbol, WireColor }

/// <summary>One line of the legend.</summary>
/// <param name="Text">The name, or the circuits of a wire color.</param>
/// <param name="Area">Where it goes, in diagram units.</param>
internal sealed record LegendItem(LegendItemKind Kind, string Text, string Value = "", DeviceDefinition? Definition = null, Rect Area = default);

/// <summary>
/// Works out what a <see cref="ProjectLegend"/> says and where each line goes. The checks use it as well as the drawing,
/// so its font is fixed instead of taken from the theme.
/// </summary>
internal sealed class LegendLayout
{
    public const double Padding = 8, IconWidth = 42, NameWidth = 72, TextSize = 9;
    private const double ColumnWidth = 210, NarrowestColumn = 100, Spacing = 3;

    private static readonly Typeface Normal = new("Segoe UI");
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly ConditionalWeakTable<DiagramState, LegendLayout> Known = new();

    /// <summary>Empty when there is no legend, or no room for any of it.</summary>
    public Rect Box { get; private init; } = Rect.Empty;
    public IReadOnlyList<LegendItem> Items { get; private init; } = [];
    /// <summary>Lines that did not fit.</summary>
    public IReadOnlyList<LegendItem> Omitted { get; private init; } = [];
    public int Columns { get; private init; }

    public static LegendLayout Of(DiagramState state) => Known.GetValue(state, LayOut);

    /// <summary>What the legend says, in order, without regard to room.</summary>
    public static List<LegendItem> Contents(DiagramState state)
    {
        var items = new List<LegendItem>();
        if (state.Legend is not { } legend) return items;
        if (legend.ShowDetails && legend.Details.Count > 0)
        {
            items.Add(new(LegendItemKind.Heading, UiTexts.Get("Project details")));
            items.AddRange(legend.Details.Select(d => new LegendItem(LegendItemKind.Detail, d.Name, d.Value)));
        }
        if (legend.ShowSymbols && state.Devices.Count > 0)
        {
            items.Add(new(LegendItemKind.Heading, UiTexts.Get("Symbols used")));
            items.AddRange(state.Devices.Select(d => d.Definition).DistinctBy(d => d.Id)
                .Select(d => new LegendItem(LegendItemKind.Symbol, d.Name, Definition: d)));
        }
        var circuits = state.Wires.Where(w => !w.IsPipe && state.FindTerminal(w.From)?.Signal != SignalType.ExpansionBus)
            .Select(w => (Color: state.ColorOf(w), w.Circuit)).ToHashSet();
        if (legend.ShowWireColors && circuits.Count > 0)
        {
            items.Add(new(LegendItemKind.Heading, UiTexts.Get("Wire colors used")));
            if (state.ColorProfile.IsExample) items.Add(new(LegendItemKind.Note, UiTexts.Get("Example colors, not from a standard.")));
            foreach (var color in WireColors.All)
                if (CircuitTypes.All.Where(c => circuits.Contains((color.Code, c.Type))).Select(c => c.Name).ToList() is { Count: > 0 } names)
                    items.Add(new(LegendItemKind.WireColor, string.Join(", ", names), color.Code));
        }
        var pipes = state.Wires.Where(w => w.IsPipe).Select(w => (Color: state.ColorOf(w), Service: w.Service!.Value)).ToHashSet();
        if (legend.ShowWireColors && pipes.Count > 0)
        {
            items.Add(new(LegendItemKind.Heading, UiTexts.Get("Pipe colors used")));
            foreach (var service in PipeServices.All)
                foreach (var pipe in pipes.Where(p => p.Service == service.Service).OrderBy(p => p.Color, StringComparer.Ordinal))
                    items.Add(new(LegendItemKind.WireColor, service.Name, pipe.Color));
        }
        return items;
    }

    public static string MoreText(int count) => UiTexts.Fill($"+ {count} more that do not fit");

    public static FormattedText Text(string text, double width, Brush? brush, bool bold = false) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold ? Bold : Normal, TextSize, brush, 1)
        {
            MaxTextWidth = Math.Max(1, width),
        };

    private static LegendLayout LayOut(DiagramState state)
    {
        if (state.Sheet is not { } sheet || state.Legend is not { } legend || Contents(state) is not { Count: > 0 } items) return new();
        var frame = sheet.Frame;
        var width = Math.Min(ColumnWidth, frame.Width - 2 * Padding);
        var room = frame.Height - 2 * Padding;
        if (width < NarrowestColumn) return new() { Omitted = items };

        var heights = items.ConvertAll(i => HeightOf(i, width));
        var most = Math.Max(1, (int)((frame.Width - Padding) / (width + Padding)));
        var total = heights.Sum();
        // One column when it fits, otherwise as few as possible, and those as short as possible.
        for (var columns = 1; columns <= most; columns++)
        {
            if (total > columns * room || Flow(items, heights, columns, room, 0).Count < items.Count) continue;
            var height = Math.Max(total / columns, heights.Max());
            List<LegendItem> placed;
            while ((placed = Flow(items, heights, columns, height, 0)).Count < items.Count) height = Math.Min(room, height + 2);
            return Finish(placed, []);
        }

        // Too much for the sheet: say so in the last line.
        var note = HeightOf(new(LegendItemKind.Note, MoreText(items.Count)), width);
        var some = Flow(items, heights, most, room, note);
        var rest = items.Skip(some.Count).ToList();
        if (some.Count == 0 && note > room) return new() { Omitted = items };
        some.Add(new(LegendItemKind.Note, MoreText(rest.Count), Area: new Rect((most - 1) * (width + Padding), room - note, width, note)));
        return Finish(some, rest);

        LegendLayout Finish(List<LegendItem> placed, List<LegendItem> omitted)
        {
            var size = new Size(placed.Max(i => i.Area.Right) + 2 * Padding, placed.Max(i => i.Area.Bottom) + 2 * Padding);
            var corner = new Point(
                legend.Corner is SheetCorner.TopLeft or SheetCorner.BottomLeft ? frame.Left : frame.Right - size.Width,
                legend.Corner is SheetCorner.TopLeft or SheetCorner.TopRight ? frame.Top : frame.Bottom - size.Height);
            var origin = (Vector)corner + new Vector(Padding, Padding);
            return new()
            {
                Box = new Rect(corner, size), Omitted = omitted, Columns = placed.Select(i => i.Area.X).Distinct().Count(),
                Items = [.. placed.Select(i => i with { Area = Rect.Offset(i.Area, origin) })],
            };
        }

        // Fills columns from the top. Returns the items up to the first that has no room.
        List<LegendItem> Flow(List<LegendItem> all, List<double> tall, int columns, double height, double reserved)
        {
            var placed = new List<LegendItem>();
            var (column, y) = (0, 0.0);
            for (var i = 0; i < all.Count; i++)
            {
                // A heading, and a note under it, stay with the line that follows.
                var need = tall[i];
                for (var next = i; next + 1 < all.Count && all[next].Kind is LegendItemKind.Heading or LegendItemKind.Note; next++) need += tall[next + 1];
                if (y > 0 && y + need > Limit()) (column, y) = (column + 1, 0);
                if (column >= columns || y + need > Limit()) break;
                placed.Add(all[i] with { Area = new Rect(column * (width + Padding), y, width, tall[i]) });
                y += tall[i];
            }
            return placed;

            double Limit() => (column == columns - 1 ? height - reserved : height) + 0.001;
        }
    }

    private static double HeightOf(LegendItem item, double width) => Spacing * 2 + item.Kind switch
    {
        LegendItemKind.Heading => Text(item.Text, width, null, bold: true).Height + 2,
        LegendItemKind.Note => Text(item.Text, width, null).Height,
        LegendItemKind.Detail => Math.Max(Text(item.Text, NameWidth - 4, null).Height, Text(item.Value, width - NameWidth, null).Height),
        LegendItemKind.Symbol => Math.Max(20, Text(item.Text, width - IconWidth, null).Height),
        _ => Text(item.Text, width - IconWidth, null).Height,
    };
}
