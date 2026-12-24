using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>Draws a <see cref="ComponentDetail"/> on as many pages as it needs. The screen and the printed page share it.</summary>
public sealed class DetailDrawing
{
    private const double Margin = TitleStrip.Margin, Top = Margin + 74, BlockHeight = TitleStrip.Height, BodyWidth = 460, BoxWidth = 58, WireRow = 38, SpareRow = 21, GroupRow = 24, WireLength = 190;

    private sealed record Row(DetailTerminal? Terminal, string Group, bool IsLeft, double Y, double Height);

    private readonly ProjectIndex _index;
    private readonly ComponentDetail _detail;
    private readonly int _number;
    private readonly List<List<Row>> _pages = [];

    public DetailDrawing(ProjectIndex index, Component component)
    {
        (_index, _detail) = (index, new ComponentDetail(index, component));
        _number = index.Details.ToList().IndexOf(component) + 1;
        PageSize = TitleStrip.PageSizeOf(index.Project);

        static double HeightOf(DetailTerminal t) => t.Wires.Count == 0 ? SpareRow : t.Wires.Count * WireRow;
        var (left, right) = (_detail.Left.Select(HeightOf).ToList(), _detail.Right.Select(HeightOf).ToList());
        // Both sides of a terminal block belong together, so they stay level.
        if (component.Definition.Kind == DeviceKind.TerminalBlock && left.Count == right.Count)
            left = right = [.. left.Zip(right, Math.Max)];
        Lay(_detail.Left, left, true);
        Lay(_detail.Right, right, false);
    }

    /// <summary>In units of 1/96 inch, at true size.</summary>
    public Size PageSize { get; }
    public int PageCount => _pages.Count;
    private double Bottom => PageSize.Height - Margin - BlockHeight - 16;
    private double BodyLeft => (PageSize.Width - BodyWidth) / 2;

    private void Lay(IReadOnlyList<DetailTerminal> terminals, List<double> heights, bool isLeft)
    {
        var (page, y, group) = (0, Top + 12, "");
        for (var i = 0; i < terminals.Count; i++)
        {
            var next = terminals[i].Terminal.Group ?? "";
            var needs = heights[i] + (next != group && next != "" ? GroupRow : 0);
            if (y + needs > Bottom - 12 && y > Top + 12) (page, y, group) = (page + 1, Top + 12, "");
            while (_pages.Count <= page) _pages.Add([]);
            if (next != group && next != "")
            {
                _pages[page].Add(new Row(null, next, isLeft, y, GroupRow));
                y += GroupRow;
            }
            group = next;
            _pages[page].Add(new Row(terminals[i], next, isLeft, y, heights[i]));
            y += heights[i];
        }
        if (_pages.Count == 0) _pages.Add([]);
    }

    /// <summary>Where the other ends of the wires stand on a page.</summary>
    public IEnumerable<(Rect Area, Placement Target)> Targets(int page) =>
        from row in _pages[page]
        where row.Terminal is not null
        from w in row.Terminal!.Wires.Select((wire, n) => (wire, n))
        where w.wire.Target is not null
        select (TargetArea(row, w.n), w.wire.Target!);

    private Rect TargetArea(Row row, int wire)
    {
        var width = BodyLeft - WireLength - Margin - 24;
        return new Rect(row.IsLeft ? Margin + 8 : BodyLeft + BodyWidth + WireLength + 16, row.Y + wire * WireRow + 1, width, WireRow - 2);
    }

    public void Draw(DrawingContext context, DrawingPalette palette, int page)
    {
        FormattedText Text(string text, double size, Brush brush, double width, bool bold = false, TextAlignment align = TextAlignment.Left) =>
            new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(palette.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, brush, 1.25)
            { MaxTextWidth = Math.Max(10, width), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = align };
        void Middle(FormattedText text, double x, double y) => context.DrawText(text, new Point(x, y - text.Height / 2));

        var (thin, line) = (new Pen(palette.Muted, 0.7), new Pen(palette.Line, 1.4));
        var component = _detail.Component;
        var wired = _detail.Terminals.Count(t => t.Wires.Count > 0);
        TitleStrip.Draw(context, palette, PageSize, _index.Project, $"{component.Tag}   {ProjectLists.DescriptionOf(_index, component)}",
            $"Connections in detail: {wired} of {_detail.Terminals.Count()} terminals wired. Drawn at {string.Join(", ", component.Places.Select(p => p.Position).Distinct())}",
            $"D{_number}  {component.Tag} connections", page + 1, PageCount);

        var rows = _pages[page];
        var end = rows.Select(r => r.Y + r.Height).DefaultIfEmpty(Top + 40).Max() + 12;
        context.DrawRoundedRectangle(palette.Fill, line, new Rect(BodyLeft, Top, BodyWidth, end - Top), 6, 6);
        foreach (var row in rows)
        {
            var edge = row.IsLeft ? BodyLeft : BodyLeft + BodyWidth;
            var align = row.IsLeft ? TextAlignment.Left : TextAlignment.Right;
            const double half = BodyWidth / 2 - 14;
            if (row.Terminal is not { } terminal)
            {
                context.DrawText(Text(row.Group, 11.5, palette.Text, half, bold: true, align), new Point(row.IsLeft ? edge + 10 : edge - 10 - half, row.Y + 6));
                continue;
            }
            var isWired = terminal.Wires.Count > 0;
            var y = row.Y + (isWired ? WireRow : SpareRow) / 2;
            var box = new Rect(row.IsLeft ? edge : edge - BoxWidth, y - (isWired ? 12 : 9), BoxWidth, isWired ? 24 : 18);
            context.DrawRectangle(palette.Plate, isWired ? line : thin, box);
            var isBus = terminal.Terminal.Signal == SignalType.ExpansionBus;
            var brush = isWired ? palette.Text : palette.Muted;
            Middle(Text(isBus ? "BUS" : terminal.Terminal.Id, isWired ? 13 : 11, brush, BoxWidth - 4, isWired, TextAlignment.Center), box.X + 2, y);
            var label = isBus ? "Modules" : terminal.Terminal.Label == terminal.Terminal.Id ? "" : terminal.Terminal.Label;
            const double labelRoom = BodyWidth / 2 - BoxWidth - 18;
            Middle(Text(label, isWired ? 12.5 : 11, brush, labelRoom, false, align), row.IsLeft ? edge + BoxWidth + 8 : edge - BoxWidth - 8 - labelRoom, y);

            var away = row.IsLeft ? -1 : 1;
            if (!isWired)
            {
                if (terminal.Comment != "") Side(Text(terminal.Comment, 11, palette.Muted, 400, false, row.IsLeft ? TextAlignment.Right : TextAlignment.Left), 400, y);
                continue;
            }
            void Side(FormattedText text, double width, double middle) => Middle(text, row.IsLeft ? edge - 12 - width : edge + 12, middle);

            if (terminal.Wires.Count > 1)
                context.DrawLine(line, new Point(edge + away * 12, y), new Point(edge + away * 12, y + (terminal.Wires.Count - 1) * WireRow));
            for (var n = 0; n < terminal.Wires.Count; n++)
            {
                var wire = terminal.Wires[n];
                var at = y + n * WireRow;
                context.DrawLine(line, new Point(edge + (n == 0 ? 0 : away * 12), at), new Point(edge + away * (WireLength - 4), at));
                context.DrawEllipse(palette.Plate, line, new Point(edge + away * WireLength, at), 4, 4);
                var above = Text(wire.Text, 11.5, palette.Text, WireLength - 34, false, TextAlignment.Center);
                context.DrawText(above, new Point(row.IsLeft ? edge - WireLength + 14 : edge + 20, at - above.Height - 1));
                var area = TargetArea(row, n);
                var side = row.IsLeft ? TextAlignment.Right : TextAlignment.Left;
                context.DrawText(Text(wire.To, 13, palette.Accent, area.Width, bold: true, side), new Point(area.X, at - 17));
                context.DrawText(Text(n == 0 && terminal.Comment != "" ? $"{wire.ToWhat}   {terminal.Comment}" : wire.ToWhat, 11, palette.Muted, area.Width, false, side), new Point(area.X, at + 1));
            }
        }
    }
}
