using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Planning;

/// <summary>Draws a whole plan for paper: the tasks shown with their dates, and all days in the width of the page.</summary>
internal static class GanttPages
{
    private const double RowHeight = 24, HeaderHeight = 36, DateWidth = 74;

    /// <summary>One drawing for each page.</summary>
    public static IReadOnlyList<(DrawingGroup Drawing, Size Size)> Make(UiGantt gantt, Size page)
    {
        var table = gantt.Table;
        var rows = table.Items.OfType<GanttTask>().ToList();
        if (rows.Count == 0) throw new InvalidOperationException("There are no tasks to print.");
        var ink = PlanInk.Paper();
        var names = Math.Min(rows.Max(r => ink.Text(r.Name, size: 11, bold: r.IsGroup).Width + Indent(r)) + 14, page.Width * 0.3);
        var left = names + 2 * DateWidth;
        double from = rows.Min(r => GanttPainter.Day(r.Start)), to = rows.Max(r => GanttPainter.Day(r.End)) + 1;
        var days = Math.Max(to - from, 7) + 2;
        // Notes stand to the right of the bars, so the last ones need some room.
        var notes = rows.Where(r => !string.IsNullOrEmpty(r.Note)).Select(r => ink.Text(r.Note!, size: 11).Width + 12).DefaultIfEmpty(0).Max();
        var width = Math.Min((page.Width - left - Math.Min(notes, page.Width * 0.15)) / days, 40);
        var perPage = Math.Max(1, (int)((page.Height - HeaderHeight - 4) / RowHeight));

        return [.. rows.Chunk(perPage).Select((part, n) =>
        {
            var first = n * perPage;
            var size = new Size(page.Width, HeaderHeight + part.Length * RowHeight + 1);
            var drawing = new DrawingGroup();
            using (var context = drawing.Open())
            {
                context.DrawRectangle(ink["Surface"], null, new Rect(size));
                var header = new Rect(left, 0, page.Width - left, HeaderHeight);
                (double Y, double Height) Place(int row) => (HeaderHeight + (row - first) * RowHeight, RowHeight);
                new GanttPainter
                {
                    Ink = ink, Header = header, Body = new Rect(left, HeaderHeight, page.Width - left, part.Length * RowHeight), Left = from - 1, DayWidth = width,
                    Rows = rows, Place = Place, First = first, Last = first + part.Length - 1, Today = null, IsDayOff = gantt.IsDayOff,
                }.Draw(context);
                context.DrawRectangle(ink["TableHeader"], null, new Rect(0, 0, left, HeaderHeight));
                Row(context, 0, HeaderHeight, true, UiTexts.Get("Task"), UiTexts.Get("Start"), UiTexts.Get("End"), 0);
                for (var i = 0; i < part.Length; i++)
                {
                    var (y, height) = Place(first + i);
                    if ((first + i) % 2 == 1) context.DrawRectangle(ink["RowAlternate"], null, new Rect(0, y, left, height));
                    string Day(DateTime day) => day.ToString("d", CultureInfo.CurrentCulture);
                    Row(context, y, height, part[i].IsGroup, part[i].Name, Day(part[i].Start), Day(part[i].End), Indent(part[i]));
                }
            }
            drawing.Freeze();
            return (drawing, size);
        })];

        double Indent(GanttTask task) => 14 * table.LevelOf(task);

        void Row(DrawingContext context, double y, double height, bool bold, string name, string start, string end, double indent)
        {
            foreach (var (text, x, room) in new[] { (name, 6 + indent, names - 8 - indent), (start, names + 4, DateWidth - 6), (end, names + DateWidth + 4, DateWidth - 6) })
            {
                var made = ink.Text(text, size: 11, bold: bold, width: Math.Max(room, 10));
                context.DrawText(made, new Point(x, y + (height - made.Height) / 2));
            }
            var line = new Pen(ink[y == 0 ? "Border" : "BorderSubtle"], 1);
            context.DrawLine(line, new Point(0, y + height - 0.5), new Point(left, y + height - 0.5));
            context.DrawLine(line, new Point(left - 0.5, y), new Point(left - 0.5, y + height));
        }
    }
}
