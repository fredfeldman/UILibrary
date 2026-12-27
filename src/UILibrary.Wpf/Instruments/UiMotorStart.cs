using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// A start of a <see cref="MotorStartLog"/>: the current over the time, the starts before it as faint lines, and when the protection trips. Click a column, or press Page Up and Page Down, to see another start.
/// </summary>
public class UiMotorStart : UiChart
{
    public static readonly DependencyProperty LogProperty = DependencyProperty.Register(nameof(Log), typeof(MotorStartLog), typeof(UiMotorStart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiMotorStart)d).Listen((MotorStartLog?)e.OldValue, (MotorStartLog?)e.NewValue)));
    public static readonly DependencyProperty SelectedProperty = DependencyProperty.Register(nameof(Selected), typeof(MotorStart), typeof(UiMotorStart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiMotorStart)d).Refresh()));
    public static readonly DependencyProperty CompareCountProperty = DependencyProperty.Register(nameof(CompareCount), typeof(int), typeof(UiMotorStart), Meta(5), v => (int)v >= 0);

    private double? _pointer; // seconds
    private double _end = 1;
    private string _description;

    public UiMotorStart() => _description = Description;

    public MotorStartLog? Log { get => (MotorStartLog?)GetValue(LogProperty); set => SetValue(LogProperty, value); }
    /// <summary>The start to show. Null, the default, is the last one.</summary>
    public MotorStart? Selected { get => (MotorStart?)GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }
    /// <summary>How many of the starts before it are shown as faint lines. 0 for none.</summary>
    public int CompareCount { get => (int)GetValue(CompareCountProperty); set => SetValue(CompareCountProperty, value); }

    /// <summary>What is wrong with the last start, whichever is on show.</summary>
    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    internal MotorStart? Shown => Selected is { } chosen && Log?.Starts.Contains(chosen) == true ? chosen : Log?.Starts.LastOrDefault();
    internal List<(MotorStart Start, Rect Place)> Columns { get; } = [];
    internal double? Pointed => _pointer;

    protected override Size NaturalSize => new(520, 360);
    private protected override bool IsPointing => _pointer is not null;
    private protected override string? ShownUnit => "A";

    internal static string Amperes(double current) => $"{current.ToString(current < 10 ? "0.##" : current < 100 ? "0.#" : "#,0", CultureInfo.CurrentCulture)} A";
    internal static string Seconds(TimeSpan time) => time.TotalSeconds < 60 ? $"{time.TotalSeconds.ToString(time.TotalSeconds < 10 ? "0.0" : "0", CultureInfo.CurrentCulture)} s" : UiSetpointProgram.TimeText(time);
    internal static string Percent(double value) => UiTexts.Format("{0} %", value.ToString("0", CultureInfo.CurrentCulture));

    // Weak, because a log lives longer than the page that shows it.
    private void Listen(MotorStartLog? before, MotorStartLog? now)
    {
        if (before is not null) WeakEventManager<MotorStartLog, EventArgs>.RemoveHandler(before, nameof(MotorStartLog.Changed), OnChanged);
        if (now is not null) WeakEventManager<MotorStartLog, EventArgs>.AddHandler(now, nameof(MotorStartLog.Changed), OnChanged);
        _pointer = null;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        Findings = Log?.Check() ?? [];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    private static (Tone Tone, string Text) ResultOf(MotorStart start) => start.Result switch
    {
        MotorStartResult.Running => (Tone.Success, UiTexts.Get("Started")), MotorStartResult.Stopped => (Tone.Danger, UiTexts.Get("Switched off before it ran")), MotorStartResult.Stalled => (Tone.Danger, UiTexts.Get("Did not get up to speed")), _ => (Tone.Accent, UiTexts.Get("Starting")),
    };

    public override string Description => Shown is not { } shown ? UiTexts.Get("No starts yet")
        : $"{shown.Start.ToString("G", CultureInfo.CurrentCulture)}: {ResultOf(shown).Text}, {string.Join(", ", Figures(shown).Select(f => $"{f.Name} {f.Value}"))}" + string.Concat(Findings.Select(f => ". " + f.Text));

    private IEnumerable<(string Name, string Value)> Figures(MotorStart start)
    {
        yield return (UiTexts.Get("Time to start"), Seconds(start.RunUpTime));
        yield return (UiTexts.Get("Highest"), UiTexts.Fill($"{Amperes(start.Highest)}, {(start.Highest / start.RatedCurrent).ToString("0.0", CultureInfo.CurrentCulture)} × rated"));
        if (Log?.Protection is { } curve) yield return (UiTexts.Get("Of the time to trip"), Percent(start.UsedOf(curve)));
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        Columns.Clear();
        var top = DrawTitle(context, size);
        if (Log is not { } log || Shown is not { } shown)
        {
            DrawNothing(context, size, top, UiTexts.Get("No starts yet"));
            return;
        }
        var line = Text("0", SmallSize, Foreground).Height;
        var (tone, words) = ResultOf(shown);
        DrawState(context, tone, $"{shown.Start.ToString("G", CultureInfo.CurrentCulture)}, {words}", new Point(0, top), size.Width);
        top += line + 6;
        var figures = Figures(shown).ToArray();
        var cell = size.Width / figures.Length;
        if (cell >= 90)
        {
            for (var i = 0; i < figures.Length; i++)
            {
                context.DrawText(Text(figures[i].Name, SmallSize, SecondaryBrush, maxWidth: cell - 8), new Point(i * cell, top));
                context.DrawText(Text(figures[i].Value, FontSize, Foreground, bold: true, maxWidth: cell - 8), new Point(i * cell, top + line));
            }
            top += line * 2 + 10;
        }
        var bottom = size.Height;
        foreach (var finding in Findings.Take(Math.Max((int)((size.Height - top - 150) / (line + 4)), 0)).Reverse())
        {
            bottom -= line + 4;
            DrawState(context, finding.Tone, finding.Text, new Point(0, bottom + 2), size.Width);
        }
        var history = log.Starts.TakeLast(Math.Max((int)(size.Width / 14), 1)).ToArray();
        if (bottom - top > 180 && history.Length > 1)
        {
            bottom -= 58;
            DrawHistory(context, history, shown, new Rect(0, bottom + 8, size.Width, 46), line);
        }

        Brush current = SeriesBrush(0), trips = SeriesBrush(1);
        var protection = log.Protection;
        top = DrawLegend(context, size, top, protection is null ? [(UiTexts.Get("Current"), current)] : [(UiTexts.Get("Current"), current), (UiTexts.Fill($"{protection.Name} trips"), trips)]);
        var older = log.Starts.Take(log.Starts.ToList().IndexOf(shown)).Where(s => s.Result == MotorStartResult.Running).TakeLast(CompareCount).ToArray();
        _end = Math.Max(shown.Readings[^1].Seconds, older.Select(o => o.RunUpTime.TotalSeconds * 1.2).DefaultIfEmpty().Max());
        // As far as the trip, when that is not so far away that the start becomes a thin line.
        if (protection?.TimesAt(shown.Highest).Earliest is { } trip && double.IsFinite(trip)) _end = Math.Max(_end, Math.Min(trip * 1.3, _end * 2.5));
        _end = Math.Max(_end, 0.5);
        if (!DrawAxes(context, new Size(size.Width, bottom), top, 0, older.Select(o => o.Highest).Append(shown.Highest).Append(log.RatedCurrent * 1.5).Max() * 1.05)) { Plot = Rect.Empty; return; }
        DrawSeconds(context, size);
        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 0, 1)));
        if (protection is not null) DrawProtection(context, protection, trips, boxes);
        context.PushOpacity(0.3);
        foreach (var start in older) context.DrawGeometry(null, new Pen(current, 1.2) { LineJoin = PenLineJoin.Round }, Line(start));
        context.Pop();
        context.DrawGeometry(null, new Pen(current, 2) { LineJoin = PenLineJoin.Round }, Line(shown));
        for (var i = 1; i < shown.Readings.Count; i++) boxes.Add(new Rect(Place(shown.Readings[i - 1]), Place(shown.Readings[i])));
        context.Pop();
        var rated = Math.Round(Y(log.RatedCurrent)) + 0.5;
        context.DrawLine(new Pen(SecondaryBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat }, new Point(Plot.Left, rated), new Point(Plot.Right, rated));
        var name = Text(UiTexts.Fill($"Rated {Amperes(log.RatedCurrent)}"), SmallSize, Foreground, maxWidth: Plot.Width);
        var spots = new[] { rated + 2, rated - name.Height - 2 }.Where(y => y + name.Height <= Plot.Bottom).SelectMany(y => new[] { Plot.Right - name.Width - 4, Plot.Left + 4 }.Select(x => new Rect(x, y, name.Width, name.Height))).ToArray();
        if (spots.Length > 0) context.DrawText(name, spots.Where(s => !boxes.Any(s.IntersectsWith)).DefaultIfEmpty(spots[0]).First().TopLeft);
        DrawLimitLines(context);
        DrawLimitNames(context, boxes);

        if (_pointer is not { } pointer) return;
        var at = X(pointer);
        context.DrawLine(new Pen(LineBrush, 1), new Point(at, Plot.Top), new Point(at, Plot.Bottom));
        var near = shown.Readings.MinBy(r => Math.Abs(r.Seconds - pointer));
        var value = pointer > shown.Readings[^1].Seconds + _end / 50 ? double.NaN : near.Current;
        var rows = new List<(Brush?, string, string)> { (current, UiTexts.Get("Current"), double.IsFinite(value) ? Amperes(value) : "–") };
        if (protection is not null && double.IsFinite(value)) rows.Add((trips, UiTexts.Get("Trips at this current"), protection.TextAt(value)));
        DrawTip(context, new Point(at, Plot.Top), Seconds(TimeSpan.FromSeconds(pointer)), rows);
    }

    private double X(double seconds) => Plot.Left + seconds / _end * Plot.Width;
    private Point Place((double Seconds, double Current) reading) => new(Math.Clamp(X(reading.Seconds), -1e5, 1e5), Math.Clamp(Y(reading.Current), -1e5, 1e5));

    private StreamGeometry Line(MotorStart start)
    {
        var points = start.Readings.Select(r => new TrendPoint(start.Start.AddSeconds(r.Seconds), r.Current)).ToArray();
        return TrendLines.Build(points, t => X((t - start.Start).TotalSeconds), (t, v) => new Point(X((t - start.Start).TotalSeconds), Y(v)));
    }

    /// <summary>The trip curve with the time to the right, as the start is drawn: what gets into the ground above it may trip.</summary>
    private void DrawProtection(DrawingContext context, TripCurve curve, Brush brush, List<Rect> boxes)
    {
        // Curved between its points, as those are on logarithmic scales.
        double low = curve.Earliest[0].X, high = Math.Max(curve.Earliest[^1].X, Axis.Max);
        var path = Enumerable.Range(0, 121).Select(i => low * Math.Pow(high / low, i / 120.0)).Select(c => (Current: c, Time: curve.TimesAt(Math.Min(c, curve.Earliest[^1].X)).Earliest))
            .Where(p => double.IsFinite(p.Time)).Select(p => Place((p.Time, p.Current))).ToArray();
        if (path.Length < 2) return;
        context.PushOpacity(0.12);
        context.DrawGeometry(brush, null, Polygon([.. path, new(Math.Max(Plot.Right, path[0].X), Math.Min(Plot.Top, path[^1].Y)), new(Math.Max(Plot.Right, path[0].X), path[0].Y)]));
        context.Pop();
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(path[0], false, false);
            g.PolyLineTo(path[1..], true, true);
        }
        context.DrawGeometry(null, new Pen(brush, 2) { LineJoin = PenLineJoin.Round }, geometry);
        for (var i = 1; i < path.Length; i++) boxes.Add(new Rect(path[i - 1], path[i]));
    }

    private void DrawSeconds(DrawingContext context, Size size)
    {
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        var count = Math.Clamp((int)(Plot.Width / 60), 2, 10);
        var step = Scale.Step(_end, count);
        var right = double.NegativeInfinity;
        for (var i = 0; i * step <= _end * 1.0001; i++)
        {
            var text = Text($"{Scale.Text(i * step, step)} s", SmallSize, SecondaryBrush);
            var left = Math.Clamp(X(i * step) - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (left < right + 8) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
    }

    private void DrawHistory(DrawingContext context, MotorStart[] history, MotorStart shown, Rect room, double line)
    {
        var most = Math.Max(history.Max(h => h.RunUpTime.TotalSeconds), 0.1);
        context.DrawText(Text(UiTexts.Fill($"Time of the last {history.Length} starts, at most {Seconds(TimeSpan.FromSeconds(most))}"), SmallSize, SecondaryBrush, maxWidth: room.Width), room.TopLeft);
        var place = new Rect(room.X, room.Y + line + 3, room.Width, Math.Max(room.Height - line - 3, 4));
        var step = Math.Min(place.Width / history.Length, 28);
        for (var i = 0; i < history.Length; i++)
        {
            var height = Math.Max(history[i].RunUpTime.TotalSeconds / most * place.Height, 2);
            var box = new Rect(place.X + i * step + 1.5, place.Bottom - height, step - 3, height);
            var isBad = history[i].Result is MotorStartResult.Stopped or MotorStartResult.Stalled;
            // Hollow, so that the color is not the only sign.
            if (isBad) context.DrawRectangle(null, new Pen(DangerBrush, 2), new Rect(box.X + 1, box.Y + 1, Math.Max(box.Width - 2, 0), Math.Max(box.Height - 2, 0)));
            else context.DrawRectangle(AccentBrush, null, box);
            if (history[i] == shown) context.DrawRectangle(null, new Pen(Foreground, 1.5), Rect.Inflate(box, 1, 1));
            Columns.Add((history[i], new Rect(place.X + i * step, place.Y, step, place.Height)));
        }
    }

    // ---- Mouse and keys ----

    internal void Choose(Point at)
    {
        if (Columns.FirstOrDefault(c => c.Place.Contains(at)).Start is { } start) Show(start);
    }

    // The last one follows what is new.
    private void Show(MotorStart start)
    {
        ClearPointer();
        SetCurrentValue(SelectedProperty, start == Log!.Starts[^1] ? null : start);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        Choose(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.PageUp or Key.PageDown && Shown is { } shown)
        {
            var all = Log!.Starts;
            Show(all[Math.Clamp(all.ToList().IndexOf(shown) + (e.Key == Key.PageUp ? -1 : 1), 0, all.Count - 1)]);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty || at.Y > Plot.Bottom + 8) ClearPointer();
        else SetPointer(Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1) * _end);
    }

    private protected override void MovePointer(int steps)
    {
        if (!Plot.IsEmpty && Shown is not null) SetPointer(Math.Clamp((_pointer ?? 0) + steps * _end / 50, 0, _end));
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(double? seconds)
    {
        if (_pointer == seconds) return;
        _pointer = seconds;
        InvalidateVisual();
    }
}
