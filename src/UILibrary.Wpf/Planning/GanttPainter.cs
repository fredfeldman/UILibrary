using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Planning;

/// <summary>Draws the time side of a <see cref="UiGantt"/>, on screen and on paper.</summary>
internal sealed class GanttPainter
{
    public required PlanInk Ink { get; init; }
    public required Rect Header { get; init; }
    public required Rect Body { get; init; }
    /// <summary>The day at the left edge, counted from the first day there is. It can be in the middle of a day.</summary>
    public required double Left { get; init; }
    public required double DayWidth { get; init; }
    public required IReadOnlyList<GanttTask> Rows { get; init; }
    /// <summary>Where a row is, also one outside the body.</summary>
    public required Func<int, (double Y, double Height)> Place { get; init; }
    public int First { get; init; }
    public required int Last { get; init; }
    public DateTime? Today { get; init; }
    public Func<DateTime, bool>? IsDayOff { get; init; }
    public GanttTask? Selected { get; init; }
    /// <summary>A task that is dragged, and the days it is drawn on.</summary>
    public (GanttTask Task, DateTime Start, DateTime End)? Dragged { get; init; }

    /// <summary>What was drawn, for the mouse and for tests.</summary>
    public List<(GanttTask Task, Rect Place)> Bars { get; } = [];
    public List<(GanttTask First, GanttTask Then, Point[] Points, bool IsLate)> Links { get; } = [];
    public List<(string Text, double X, bool IsUpper)> Times { get; } = [];

    internal static double Day(DateTime date) => (date - DateTime.MinValue).TotalDays;
    private double X(DateTime date) => Body.X + (Day(date) - Left) * DayWidth;
    private (DateTime Start, DateTime End) DatesOf(GanttTask task) => Dragged is { } d && d.Task == task ? (d.Start, d.End) : (task.Start, task.End);

    private Rect BarOf(int row)
    {
        var task = Rows[row];
        var (y, height) = Place(row);
        var (start, end) = DatesOf(task);
        var tall = Math.Round(height * (task.IsGroup ? 0.28 : 0.56));
        double top = Math.Round(y + (height - tall) / 2), left = X(start), right = X(end.AddDays(1));
        if (!task.IsMilestone || task.IsGroup) return new Rect(left, top, Math.Max(right - left, 2), tall);
        var middle = (left + right) / 2;
        return new Rect(middle - tall / 2, top, tall, tall);
    }

    public void Draw(DrawingContext context)
    {
        if (Body.Width < 4 || Body.Height < 4) return;
        DateTime from = At(Left), to = At(Left + Body.Width / DayWidth).AddDays(1);
        var line = new Pen(Ink["BorderSubtle"], 1);
        context.DrawRectangle(Ink["TableHeader"], null, Header);
        context.PushClip(new RectangleGeometry(new Rect(Body.X, Header.Y, Body.Width, Body.Bottom - Header.Y)));
        var units = DrawTimes(context, from, to);
        context.PushClip(new RectangleGeometry(Body));
        for (var i = First; i <= Last; i++)
        {
            var (y, height) = Place(i);
            if (Rows[i] == Selected) context.DrawRectangle(Ink["SelectedRow"], null, new Rect(Body.X, y, Body.Width, height));
            else if (i % 2 == 1) context.DrawRectangle(Ink["RowAlternate"], null, new Rect(Body.X, y, Body.Width, height));
        }
        // Closer together the days off would be a gray haze.
        if (IsDayOff is { } off && DayWidth >= 5)
            for (var day = from; day <= to; day = day.AddDays(1))
                if (off(day)) context.DrawRectangle(Ink["Hover"], null, new Rect(Math.Round(X(day)), Body.Y, Math.Round(X(day.AddDays(1))) - Math.Round(X(day)), Body.Height));
        foreach (var unit in units) context.DrawLine(line, new Point(Math.Round(X(unit)) + 0.5, Body.Y), new Point(Math.Round(X(unit)) + 0.5, Body.Bottom));
        for (var i = First; i <= Last; i++)
        {
            var (y, height) = Place(i);
            context.DrawLine(line, new Point(Body.X, Math.Round(y + height) - 0.5), new Point(Body.Right, Math.Round(y + height) - 0.5));
        }
        if (Today is { } today && today >= from && today <= to)
        {
            var x = Math.Round(X(today) + DayWidth / 2) + 0.5;
            context.DrawLine(new Pen(Ink["AccentText"], 1) { DashStyle = new DashStyle([4, 3], 0) }, new Point(x, Body.Y), new Point(x, Body.Bottom));
        }
        FindLinks();
        foreach (var link in Links.OrderBy(l => l.IsLate))
        {
            var brush = Ink[link.IsLate ? "Danger" : "TextMuted"];
            context.DrawGeometry(null, new Pen(brush, link.IsLate ? 1.5 : 1), PlanInk.Path(false, link.Points));
            context.DrawGeometry(brush, null, PlanInk.Arrow(link.Points[^1], link.Points[^1] - link.Points[^2]));
        }
        var first = Links.Select(l => l.First).ToHashSet();
        for (var i = First; i <= Last; i++) DrawTask(context, i, !first.Contains(Rows[i]));
        context.Pop();
        context.Pop();
        var bottom = Math.Round(Header.Bottom) - 0.5;
        context.DrawLine(new Pen(Ink["Border"], 1), new Point(Header.X, bottom), new Point(Header.Right, bottom));
    }

    private static DateTime At(double day) => DateTime.MinValue.AddDays(Math.Clamp(Math.Floor(day), 0, 3_600_000));

    private void DrawTask(DrawingContext context, int row, bool hasRoomBeside)
    {
        var task = Rows[row];
        var bar = BarOf(row);
        Bars.Add((task, bar));
        if (bar.Right < Body.X - 400 || bar.X > Body.Right) return;
        var (y, height) = Place(row);
        var strong = Ink.Strong(task.Tone);
        var edge = new Pen(task == Selected ? Ink["Text"] : strong, task == Selected ? 2 : 1);
        var middle = bar.Y + bar.Height / 2;
        if (task.IsGroup)
        {
            var ink = task == Selected ? Ink["Text"] : Ink["TextSecondary"];
            context.DrawRectangle(ink, null, bar);
            var tip = Math.Min(5, bar.Width / 2);
            context.DrawGeometry(ink, null, PlanInk.Path(true, bar.BottomLeft, new(bar.X + tip, bar.Bottom), new(bar.X, bar.Bottom + 5)));
            context.DrawGeometry(ink, null, PlanInk.Path(true, bar.BottomRight, new(bar.Right - tip, bar.Bottom), new(bar.Right, bar.Bottom + 5)));
        }
        else if (task.IsMilestone)
            context.DrawGeometry(strong, edge, PlanInk.Path(true, new(bar.X + bar.Width / 2, bar.Y), new(bar.Right, middle), new(bar.X + bar.Width / 2, bar.Bottom), new(bar.X, middle)));
        else
        {
            context.DrawRoundedRectangle(Ink["Surface"], null, bar, 3, 3);
            context.PushOpacity(0.35);
            context.DrawRoundedRectangle(strong, null, bar, 3, 3);
            context.Pop();
            // The part that is done has the full color along the bottom, so that a note on the bar stays readable.
            if (task.Progress > 0)
            {
                var done = Math.Max(Math.Round(bar.Height * 0.24), 3);
                context.PushClip(new RectangleGeometry(bar, 3, 3));
                context.DrawRectangle(strong, null, new Rect(bar.X, bar.Bottom - done, bar.Width * task.Progress, done));
                context.Pop();
            }
            context.DrawRoundedRectangle(null, edge, bar, 3, 3);
        }
        if (Dragged?.Task == task)
        {
            var (start, end) = DatesOf(task);
            var dates = Ink.Text(start == end ? $"{start:d}" : $"{start:d} – {end:d}", size: 12, bold: true);
            var box = new Rect(bar.Right + 6, y + (height - dates.Height) / 2 - 1, dates.Width + 10, dates.Height + 2);
            if (box.Right > Body.Right) box.X = Math.Max(Body.X, bar.X - box.Width - 6);
            context.DrawRectangle(Ink["SurfaceRaised"], new Pen(Ink["Border"], 1), box);
            context.DrawText(dates, new Point(box.X + 5, box.Y + 1));
            return;
        }
        if (string.IsNullOrEmpty(task.Note)) return;
        var note = Ink.Text(task.Note, size: 11);
        if (!task.IsGroup && !task.IsMilestone && note.Width + 10 <= bar.Width && note.Height <= bar.Height + 2) context.DrawText(note, new Point(bar.X + 6, Math.Round(bar.Y + (bar.Height - note.Height) / 2 - 1)));
        else if (hasRoomBeside) context.DrawText(Ink.Text(task.Note, "TextSecondary", size: 11), new Point(bar.Right + 7, y + (height - note.Height) / 2));
    }

    private void FindLinks()
    {
        var places = new Dictionary<GanttTask, int>();
        for (var i = 0; i < Rows.Count; i++) places[Rows[i]] = i;
        for (var i = 0; i < Rows.Count; i++)
            foreach (var first in Rows[i].After)
            {
                // Within a closed group there is nothing to draw to.
                if (!places.TryGetValue(first, out var from) || Math.Max(i, from) < First || Math.Min(i, from) > Last || i == from) continue;
                Rect a = BarOf(from), b = BarOf(i);
                Links.Add((first, Rows[i], Route(a, b, Rows[i].IsMilestone, from < i ? Place(from).Y + Place(from).Height : Place(from).Y), Rows[i].StartsBeforeEndOf(first)));
            }
    }

    private static Point[] Route(Rect a, Rect b, bool isMilestone, double between)
    {
        double y1 = a.Y + a.Height / 2, y2 = b.Y + b.Height / 2, down = isMilestone ? b.X + b.Width / 2 : b.X + Math.Min(7, b.Width / 2);
        // Down onto the start of the bar when that is further to the right, else back between the rows and in from the left.
        if (down >= a.Right + 2) return [new(a.Right, y1), new(down, y1), new(down, y2 > y1 ? b.Y : b.Bottom)];
        return [new(a.Right, y1), new(a.Right + 7, y1), new(a.Right + 7, between), new(b.X - 11, between), new(b.X - 11, y2), new(b.X, y2)];
    }

    /// <summary>Two lines of times, as fine as there is room for. Gives the days that the lines in the body stand on.</summary>
    private List<DateTime> DrawTimes(DrawingContext context, DateTime from, DateTime to)
    {
        var culture = CultureInfo.CurrentCulture;
        var month = new DateTime(from.Year, from.Month, 1);
        List<DateTime> upper = [], lower = [];
        string upperFormat = culture.DateTimeFormat.YearMonthPattern, lowerFormat = "%d";
        if (DayWidth >= 6)
        {
            for (var day = month; day <= to; day = day.AddMonths(1)) upper.Add(day);
            var first = DayWidth >= 20 ? from : from.AddDays(-(((int)from.DayOfWeek - (int)culture.DateTimeFormat.FirstDayOfWeek + 7) % 7));
            for (var day = first; day <= to; day = day.AddDays(DayWidth >= 20 ? 1 : 7)) lower.Add(day);
        }
        else
        {
            // A year is no place for names of months any more when it is this small.
            var step = DayWidth * 30 >= 34 ? 1 : DayWidth * 90 >= 34 ? 3 : 12;
            for (var day = new DateTime(from.Year, 1, 1); day <= to; day = day.AddYears(1)) upper.Add(day);
            if (step < 12) for (var day = new DateTime(from.Year, 1, 1); day <= to; day = day.AddMonths(step)) lower.Add(day);
            (upperFormat, lowerFormat) = ("yyyy", "MMM");
        }
        var half = Header.Height / 2;
        var pen = new Pen(Ink["Border"], 1);
        foreach (var (days, format, isUpper) in new[] { (upper, upperFormat, true), (lower, lowerFormat, false) })
            for (var i = 0; i < days.Count; i++)
            {
                double left = X(days[i]), right = i + 1 < days.Count ? X(days[i + 1]) : Body.Right + 200;
                if (right <= Body.X || left >= Body.Right) continue;
                var x = Math.Round(left) + 0.5;
                context.DrawLine(pen, new Point(x, Header.Y + (isUpper ? 0 : half)), new Point(x, isUpper && lower.Count > 0 ? Header.Y + half : Header.Bottom));
                var text = Ink.Text(days[i].ToString(format, culture), isUpper ? "TextSecondary" : IsDayOff?.Invoke(days[i]) == true && DayWidth >= 20 ? "TextMuted" : "TextSecondary", isUpper, 11);
                // The name of a month stays in view as long as a part of the month does.
                var at = isUpper ? Math.Min(Math.Max(left, Body.X) + 5, right - text.Width - 5) : DayWidth >= 20 ? left + (DayWidth - text.Width) / 2 : left + 4;
                if (!isUpper && at + text.Width > right || isUpper && right - left < text.Width + 6) continue;
                Times.Add((text.Text, at, isUpper));
                context.DrawText(text, new Point(at, Header.Y + (isUpper ? 0 : half) + (half - text.Height) / 2));
            }
        return lower.Count > 0 ? lower : upper;
    }
}
