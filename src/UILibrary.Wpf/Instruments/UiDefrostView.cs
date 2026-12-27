using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// One defrost of a <see cref="DefrostLog"/> over time, with the ones before it as faint lines, and how long each of the last ones took. Click a column, or press Page Up and Page Down, to see another one.
/// </summary>
public class UiDefrostView : UiChart
{
    public static readonly DependencyProperty LogProperty = DependencyProperty.Register(nameof(Log), typeof(DefrostLog), typeof(UiDefrostView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiDefrostView)d).Listen((DefrostLog?)e.OldValue, (DefrostLog?)e.NewValue)));
    public static readonly DependencyProperty SelectedProperty = DependencyProperty.Register(nameof(Selected), typeof(Defrost), typeof(UiDefrostView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiDefrostView)d).Refresh()));
    public static readonly DependencyProperty CompareCountProperty = DependencyProperty.Register(nameof(CompareCount), typeof(int), typeof(UiDefrostView),
        new FrameworkPropertyMetadata(5, FrameworkPropertyMetadataOptions.AffectsRender), v => (int)v >= 0);
    public static readonly DependencyProperty UnitsProperty = DependencyProperty.Register(nameof(Units), typeof(ChartUnits), typeof(UiDefrostView),
        new FrameworkPropertyMetadata(ChartUnits.Metric, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiDefrostView)d).Refresh()));

    private TimeSpan? _pointer;
    private (TimeSpan From, TimeSpan To) _time;
    private string _description;

    public UiDefrostView() => _description = Description;

    public DefrostLog? Log { get => (DefrostLog?)GetValue(LogProperty); set => SetValue(LogProperty, value); }
    /// <summary>The defrost to show. Null, the default, is the last one.</summary>
    public Defrost? Selected { get => (Defrost?)GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }
    /// <summary>How many of the defrosts before it are shown as faint lines. 0 for none.</summary>
    public int CompareCount { get => (int)GetValue(CompareCountProperty); set => SetValue(CompareCountProperty, value); }
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }

    /// <summary>What is wrong with the last defrosts, whichever is on show.</summary>
    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    /// <summary>The defrost on show.</summary>
    internal Defrost? Shown => Selected is { } chosen && Log?.Defrosts.Contains(chosen) == true ? chosen : Log?.Defrosts.LastOrDefault();
    internal List<(Defrost Defrost, Rect Place)> Columns { get; } = [];
    internal TimeSpan? Pointed => _pointer;

    protected override Size NaturalSize => new(560, 360);
    private protected override bool IsPointing => _pointer is not null;
    private UnitTexts Texts => UnitTexts.Of(Units);
    private protected override string? ShownUnit => Texts.Degree;
    private double Degree(double celsius) => celsius * Texts.DegreeFactor + Texts.DegreeOffset;
    private string Degrees(double celsius) => double.IsFinite(celsius) ? Texts.DegreeText(celsius) : UiTexts.Get("No signal");

    // Weak, because a log lives longer than the page that shows it.
    private void Listen(DefrostLog? before, DefrostLog? now)
    {
        if (before is not null) WeakEventManager<DefrostLog, EventArgs>.RemoveHandler(before, nameof(DefrostLog.Changed), OnChanged);
        if (now is not null) WeakEventManager<DefrostLog, EventArgs>.AddHandler(now, nameof(DefrostLog.Changed), OnChanged);
        _pointer = null;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        Findings = Log?.Check(Units) ?? [];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    internal static string PhaseText(DefrostPhase phase) => phase switch
    {
        DefrostPhase.PumpDown => UiTexts.Get("Pump down"), DefrostPhase.Heating => UiTexts.Get("Heating"), DefrostPhase.Dripping => UiTexts.Get("Dripping"), DefrostPhase.FanDelay => UiTexts.Get("Fan delay"), _ => UiTexts.Get("Cooling"),
    };

    private static (Tone Tone, string Text) EndOf(Defrost defrost) => defrost.End switch
    {
        DefrostEnd.Temperature => (Tone.Success, UiTexts.Get("Ended by temperature")), DefrostEnd.Time => (Tone.Warning, UiTexts.Get("Ended by time")), DefrostEnd.Stopped => (Tone.Neutral, UiTexts.Get("Stopped early")),
        _ => defrost.Finish is null ? (Tone.Accent, PhaseText(defrost.Readings[^1].Phase)) : (Tone.Neutral, UiTexts.Get("Seen only in part")),
    };

    public override string Description => Shown is not { } shown ? UiTexts.Get("No defrosts yet")
        : $"{shown.Start.ToString("g", CultureInfo.CurrentCulture)}: {EndOf(shown).Text}, {string.Join(", ", Figures(shown).Select(f => $"{f.Name} {f.Value}"))}" + string.Concat(Findings.Select(f => ". " + f.Text));

    private IEnumerable<(string Name, string Value)> Figures(Defrost d)
    {
        yield return (UiTexts.Get("Heating"), UiSetpointProgram.TimeText(d.HeatingTime));
        yield return (UiTexts.Get("Cooler up to"), Degrees(d.CoilHighest));
        yield return (UiTexts.Get("Room up to"), Degrees(d.RoomHighest));
        if (d.RoomBackAfter is { } back) yield return (UiTexts.Get("Room cold again after"), UiSetpointProgram.TimeText(back));
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        Columns.Clear();
        var top = DrawTitle(context, size);
        if (Log is not { } log || Shown is not { } shown)
        {
            DrawNothing(context, size, top, UiTexts.Get("No defrosts yet"));
            return;
        }
        var line = Text("0", SmallSize, Foreground).Height;
        var (tone, words) = EndOf(shown);
        DrawState(context, tone, $"{shown.Start.ToString("g", CultureInfo.CurrentCulture)}, {words}", new Point(0, top), size.Width);
        top += line + 6;
        var figures = Figures(shown).ToArray();
        var cell = size.Width / Math.Max(figures.Length, 1);
        if (cell >= 80)
        {
            for (var i = 0; i < figures.Length; i++)
            {
                context.DrawText(Text(figures[i].Name, SmallSize, SecondaryBrush, maxWidth: cell - 8), new Point(i * cell, top));
                context.DrawText(Text(figures[i].Value, FontSize, Foreground, bold: true, maxWidth: cell - 8), new Point(i * cell, top + line));
            }
            top += line * 2 + 12;
        }

        // Findings at the lower edge, and the columns of the last defrosts above them.
        var bottom = size.Height;
        foreach (var finding in Findings.Take(Math.Max((int)((size.Height - top - 160) / (line + 4)), 0)).Reverse())
        {
            bottom -= line + 4;
            DrawState(context, finding.Tone, finding.Text, new Point(0, bottom + 2), size.Width);
        }
        var history = log.Defrosts.TakeLast(Math.Max((int)(size.Width / 14), 1)).ToArray();
        if (bottom - top > 190 && history.Length > 1)
        {
            bottom -= 58;
            DrawHistory(context, log, history, shown, new Rect(0, bottom + 8, size.Width, 46), line);
        }

        Brush coil = SeriesBrush(0), room = SeriesBrush(1);
        top = DrawLegend(context, size, top, [(UiTexts.Get("Cooler"), coil), (UiTexts.Get("Room"), room)]);
        var values = shown.Readings.SelectMany(r => new[] { r.Coil, r.Room }).Append(log.EndTemperature).Append(log.RoomMaximum).Where(double.IsFinite).Select(Degree).ToArray();
        if (!DrawAxes(context, new Size(size.Width, bottom), top, values.Min(), values.Max())) { Plot = Rect.Empty; return; }
        _time = (shown.Readings[0].Time - shown.Start, shown.Readings[^1].Time - shown.Start);
        if (_time.To - _time.From < TimeSpan.FromMinutes(5)) _time.To = _time.From + TimeSpan.FromMinutes(5);
        var boxes = new List<Rect>();
        // Below the lines of the limits, when those are at the top.
        var names = Plot.Top + 2;
        foreach (var y in new[] { log.EndTemperature, log.RoomMaximum }.Where(double.IsFinite).Select(v => Y(Degree(v))).Order())
            if (y > names - 2 && y < names + line + 1) names = y + 3;
        DrawPhases(context, shown, names, line, boxes);
        DrawTimes(context, size);
        Limit(log.EndTemperature);
        Limit(log.RoomMaximum);

        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 0, 1)));
        // Those before it start at the same place.
        var index = log.Defrosts.ToList().IndexOf(shown);
        context.PushOpacity(0.3);
        foreach (var older in log.Defrosts.Take(index).Where(d => !d.IsPartial).TakeLast(CompareCount)) Line(older, r => r.Coil, coil, 1.2, null);
        context.Pop();
        Line(shown, r => r.Room, room, 2, boxes);
        Line(shown, r => r.Coil, coil, 2, boxes);
        context.Pop();
        DrawLimitLines(context);
        Name(log.EndTemperature, UiTexts.Get("End of heating"));
        Name(log.RoomMaximum, UiTexts.Get("Room limit"));
        DrawLimitNames(context, boxes);

        if (_pointer is not { } pointer || shown.Readings.MinBy(r => (r.Time - shown.Start - pointer).Duration()) is var near && !double.IsFinite(near.Coil) && !double.IsFinite(near.Room)) return;
        var at = X(near.Time - shown.Start);
        context.DrawLine(new Pen(LineBrush, 1), new Point(at, Plot.Top), new Point(at, Plot.Bottom));
        DrawTip(context, new Point(at, Plot.Top), $"{PhaseText(near.Phase)}, {near.Time.ToString("T", CultureInfo.CurrentCulture)}", [(coil, UiTexts.Get("Cooler"), Degrees(near.Coil)), (room, UiTexts.Get("Room"), Degrees(near.Room))]);

        void Line(Defrost defrost, Func<DefrostReading, double> read, Brush brush, double width, List<Rect>? into)
        {
            var points = defrost.Readings.Select(r => new TrendPoint(r.Time, Degree(read(r)))).ToArray();
            context.DrawGeometry(null, new Pen(brush, width) { LineJoin = PenLineJoin.Round }, TrendLines.Build(points, t => X(t - defrost.Start), (t, v) => new Point(X(t - defrost.Start), Y(v))));
            if (into is null) return;
            for (var i = 1; i < points.Length; i++)
                if (double.IsFinite(points[i - 1].Value) && double.IsFinite(points[i].Value)) into.Add(new Rect(new Point(X(points[i - 1].Time - defrost.Start), Y(points[i - 1].Value)), new Point(X(points[i].Time - defrost.Start), Y(points[i].Value))));
        }

        void Limit(double value)
        {
            if (!double.IsFinite(value) || Degree(value) < Axis.Min || Degree(value) > Axis.Max) return;
            var y = Math.Round(Y(Degree(value))) + 0.5;
            context.DrawLine(new Pen(SecondaryBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat }, new Point(Plot.Left, y), new Point(Plot.Right, y));
        }

        void Name(double value, string name)
        {
            if (!double.IsFinite(value) || Degree(value) < Axis.Min || Degree(value) > Axis.Max) return;
            var text = Text($"{name} {Degrees(value)}", SmallSize, Foreground, maxWidth: Plot.Width);
            var y = Y(Degree(value));
            var spots = new[] { y - text.Height - 2, y + 2 }.Where(t => t >= Plot.Top && t + text.Height <= Plot.Bottom).DefaultIfEmpty(y + 2)
                .SelectMany(t => new[] { Plot.Right - text.Width - 4, Plot.Left + 4, Plot.Left + (Plot.Width - text.Width) / 2 }.Select(left => new Rect(left, t, text.Width, text.Height))).ToArray();
            var spot = spots.Where(s => !boxes.Any(s.IntersectsWith)).DefaultIfEmpty(spots[0]).First();
            boxes.Add(spot);
            context.DrawText(text, spot.TopLeft);
        }
    }

    private double X(TimeSpan at) => Plot.Left + (at - _time.From) / (_time.To - _time.From) * Plot.Width;

    /// <summary>A ground for every second phase, and the names at the top.</summary>
    private void DrawPhases(DrawingContext context, Defrost shown, double top, double line, List<Rect> boxes)
    {
        foreach (var (phase, from, to) in shown.Phases)
        {
            if (phase == DefrostPhase.Cooling) continue;
            double left = X(from), width = Math.Max(X(to) - left, 0);
            if (phase is DefrostPhase.Heating or DefrostPhase.FanDelay)
            {
                context.PushOpacity(phase == DefrostPhase.Heating ? 0.14 : 0.3);
                context.DrawRectangle(phase == DefrostPhase.Heating ? WarningBrush : TrackBrush, null, new Rect(left, Plot.Top, width, Plot.Height));
                context.Pop();
            }
            context.DrawLine(new Pen(LineBrush, 1), new Point(Math.Round(left) + 0.5, Plot.Top), new Point(Math.Round(left) + 0.5, Plot.Bottom));
            var text = Text(PhaseText(phase), SmallSize, SecondaryBrush);
            if (text.Width + 6 > width) continue;
            context.DrawText(text, new Point(left + 4, top));
            boxes.Add(new Rect(left + 4, top, text.Width, line));
        }
        if (shown.Finish is { } finish) context.DrawLine(new Pen(LineBrush, 1), new Point(Math.Round(X(finish - shown.Start)) + 0.5, Plot.Top), new Point(Math.Round(X(finish - shown.Start)) + 0.5, Plot.Bottom));
    }

    private void DrawTimes(DrawingContext context, Size size)
    {
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        var step = TrendLines.Step(_time.To - _time.From, Math.Max((int)(Plot.Width / 60), 2));
        var right = double.NegativeInfinity;
        for (var at = step * Math.Ceiling(_time.From / step); at <= _time.To; at += step)
        {
            var minutes = Math.Round(at.TotalMinutes, 2);
            var text = Text(UiTexts.Format("{0} min", minutes.ToString("0.##", CultureInfo.CurrentCulture)), SmallSize, SecondaryBrush);
            var left = Math.Clamp(X(at) - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (left < right + 8) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
    }

    /// <summary>A column for the heating time of each defrost, against the longest time.</summary>
    private void DrawHistory(DrawingContext context, DefrostLog log, Defrost[] history, Defrost shown, Rect room, double line)
    {
        context.DrawText(Text(UiTexts.Fill($"Heating time of the last {history.Length}, at most {UiSetpointProgram.TimeText(log.LongestHeating)}"), SmallSize, SecondaryBrush, maxWidth: room.Width), room.TopLeft);
        var place = new Rect(room.X, room.Y + line + 3, room.Width, Math.Max(room.Height - line - 3, 4));
        var step = Math.Min(place.Width / history.Length, 28);
        context.DrawLine(new Pen(SecondaryBrush, 1) { DashStyle = new DashStyle([4, 2.7], 0) }, new Point(place.X, Math.Round(place.Y) + 0.5), new Point(place.X + step * history.Length, Math.Round(place.Y) + 0.5));
        for (var i = 0; i < history.Length; i++)
        {
            var height = Math.Max(Math.Clamp(history[i].HeatingTime / log.LongestHeating, 0, 1) * place.Height, 2);
            var box = new Rect(place.X + i * step + 1.5, place.Bottom - height, step - 3, height);
            // One that ended by time reaches the line, so its color is not the only sign.
            context.DrawRectangle(history[i].End == DefrostEnd.Time ? WarningBrush : history[i].End == DefrostEnd.Temperature ? AccentBrush : SecondaryBrush, null, box);
            if (history[i] == shown) context.DrawRectangle(null, new Pen(Foreground, 1.5), Rect.Inflate(box, 1, 1));
            Columns.Add((history[i], new Rect(place.X + i * step, place.Y, step, place.Height)));
        }
    }

    // ---- Mouse and keys ----

    internal void Choose(Point at)
    {
        if (Columns.FirstOrDefault(c => c.Place.Contains(at)).Defrost is { } defrost) Show(defrost);
    }

    // The last one follows what is new.
    private void Show(Defrost defrost)
    {
        ClearPointer();
        SetCurrentValue(SelectedProperty, defrost == Log!.Defrosts[^1] ? null : defrost);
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
            var all = Log!.Defrosts;
            Show(all[Math.Clamp(all.ToList().IndexOf(shown) + (e.Key == Key.PageUp ? -1 : 1), 0, all.Count - 1)]);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty || at.Y > Plot.Bottom + 8) ClearPointer();
        else SetPointer(_time.From + (_time.To - _time.From) * Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (Plot.IsEmpty || Shown is null) return;
        var next = (_pointer ?? TimeSpan.Zero) + (_time.To - _time.From) / 50 * steps;
        SetPointer(next < _time.From ? _time.From : next > _time.To ? _time.To : next);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(TimeSpan? at)
    {
        if (_pointer == at) return;
        _pointer = at;
        InvalidateVisual();
    }
}
