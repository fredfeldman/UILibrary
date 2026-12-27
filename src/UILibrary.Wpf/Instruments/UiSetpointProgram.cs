using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// A <see cref="SetpointProgram"/> as a line over time, with the place where it is now and the measured value. Give it a <see cref="Run"/>, or <see cref="Program"/> and <see cref="Elapsed"/> when a controller goes through the program.
/// </summary>
public class UiSetpointProgram : UiChart
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiSetpointProgram),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiSetpointProgram)d).OnSource(e)));
    public static readonly DependencyProperty RunProperty = Add<ProgramRun?>(nameof(Run), null);
    public static readonly DependencyProperty ProgramProperty = Add<SetpointProgram?>(nameof(Program), null);
    public static readonly DependencyProperty ElapsedProperty = Add<TimeSpan?>(nameof(Elapsed), null);
    public static readonly DependencyProperty ActualProperty = Add(nameof(Actual), double.NaN);

    private double? _pointer; // hours
    private string _description;

    public UiSetpointProgram() => _description = Description;

    /// <summary>The program that this computer goes through. It counts before the other three.</summary>
    public ProgramRun? Run { get => (ProgramRun?)GetValue(RunProperty); set => SetValue(RunProperty, value); }
    public SetpointProgram? Program { get => (SetpointProgram?)GetValue(ProgramProperty); set => SetValue(ProgramProperty, value); }
    /// <summary>The place in the program, such as from the controller. Null when it does not run.</summary>
    public TimeSpan? Elapsed { get => (TimeSpan?)GetValue(ElapsedProperty); set => SetValue(ElapsedProperty, value); }
    /// <summary>The measured value. NaN for none.</summary>
    public double Actual { get => (double)GetValue(ActualProperty); set => SetValue(ActualProperty, value); }

    /// <summary>For the time at which the program ends. Tests give their own.</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    protected override Size NaturalSize => new(520, 260);
    private protected override bool IsPointing => _pointer is not null;
    internal TimeSpan? Pointed => _pointer is { } hours ? TimeSpan.FromHours(hours) : null;

    private SetpointProgram? Shown => Run?.Program ?? Program;
    private TimeSpan? Now => Run is { } run ? run.State == ProgramState.Ready ? null : run.Elapsed : Elapsed;
    private double Measured => Run?.Actual ?? Actual;
    private int IndexNow => Run?.SegmentIndex ?? Shown!.SegmentAt(Now ?? TimeSpan.Zero);

    private void OnSource(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property == RunProperty)
        {
            // Weak, because a run can outlive this.
            if (e.OldValue is ProgramRun old) PropertyChangedEventManager.RemoveHandler(old, OnRunChanged, "");
            if (e.NewValue is ProgramRun run) PropertyChangedEventManager.AddHandler(run, OnRunChanged, "");
        }
        if (e.Property == RunProperty || e.Property == ProgramProperty) _pointer = null;
        Refresh();
    }

    private void OnRunChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    /// <summary>Hours and minutes, or minutes and seconds.</summary>
    internal static string TimeText(TimeSpan time, bool isLong = false) => isLong || time.TotalHours >= 1 ? UiTexts.Format("{0} h", $"{(int)time.TotalHours}:{time.Minutes:00}") : UiTexts.Format("{0} min", $"{time.Minutes}:{time.Seconds:00}");

    /// <summary>What the program does now, in words.</summary>
    internal (Tone Tone, string Text) Status
    {
        get
        {
            if (Shown is not { } program) return (Tone.Neutral, UiTexts.Get("No data"));
            if (Now is not { } now) return (Tone.Neutral, UiTexts.Fill($"Ready, takes {TimeText(program.Duration)}"));
            if (Run?.State == ProgramState.Stopped) return (Tone.Warning, UiTexts.Fill($"Stopped after {TimeText(now)}"));
            if (Run is { State: ProgramState.Finished } || Run is null && now >= program.Duration) return (Tone.Success, UiTexts.Get("Finished"));
            var i = IndexNow;
            var step = program.Segments.Count == 1 ? program.Segments[i].Name : UiTexts.Fill($"{program.Segments[i].Name}, step {i + 1} of {program.Segments.Count}");
            if (Run?.State == ProgramState.Waiting) return (Tone.Warning, step + ". " + UiTexts.Fill($"Waits for {ValueText(program.TargetOf(i))}"));
            var left = program.Duration - now;
            if (Run?.State == ProgramState.Held) return (Tone.Warning, step + ". " + UiTexts.Fill($"Held, {TimeText(left)} left"));
            var end = Clock.GetLocalNow().DateTime + left;
            var time = end.ToString(end.Date == Clock.GetLocalNow().Date ? "t" : "g", CultureInfo.CurrentCulture);
            // A step that waits can take longer.
            return (Tone.Accent, step + ". " + (program.Segments.Skip(i).Any(s => s.WaitsForValue) ? UiTexts.Fill($"{TimeText(left)} left, ends at {time} or later") : UiTexts.Fill($"{TimeText(left)} left, ends at {time}")));
        }
    }

    public override string Description
    {
        get
        {
            if (Shown is not { } program) return UiTexts.Get("No data");
            var words = $"{program.Name}: {Status.Text}";
            if (Now is { } now) words += $". {UiTexts.Get("Setpoint")} {ValueText(SetpointNow(program, now))}";
            return double.IsFinite(Measured) ? $"{words}, {UiTexts.Get("Actual")} {ValueText(Measured)}" : words;
        }
    }

    private double SetpointNow(SetpointProgram program, TimeSpan now) => Run?.Setpoint ?? program.ValueAt(now);

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Shown is not { } program)
        {
            DrawNothing(context, size, top);
            return;
        }
        var trace = Run?.Trace ?? [];
        var hasActual = double.IsFinite(Measured) || trace.Any(t => double.IsFinite(t.Value));
        var line = Text("0", SmallSize, Foreground).Height;
        var (tone, status) = Status;
        DrawState(context, tone, status, new Point(0, top), size.Width);
        top += line + 4;
        Brush wanted = SeriesBrush(0), actual = SeriesBrush(1);
        if (hasActual) top = DrawLegend(context, size, top, [(UiTexts.Get("Setpoint"), wanted), (UiTexts.Get("Actual"), actual)]);

        var values = Enumerable.Range(0, program.Segments.Count).Select(program.TargetOf).Append(program.Start).Concat(trace.Select(t => t.Value)).Append(Measured).Where(double.IsFinite).ToArray();
        if (!DrawAxes(context, size, top, values.Min(), values.Max())) { Plot = Rect.Empty; return; }

        // Every second step has a ground of its own, so that their ends are seen.
        for (var i = 0; i < program.Segments.Count; i++)
        {
            double left = X(program.StartOf(i)), right = X(program.EndOf(i));
            if (i % 2 == 1)
            {
                context.PushOpacity(0.35);
                context.DrawRectangle(TrackBrush, null, new Rect(left, Plot.Top, Math.Max(right - left, 0), Plot.Height));
                context.Pop();
            }
        }
        DrawTimes(context, size, program);
        DrawLimitLines(context);

        var boxes = new List<Rect>();
        var path = new List<Point> { new(Plot.Left, Y(program.Start)) };
        for (var i = 0; i < program.Segments.Count; i++)
        {
            if (program.Segments[i].IsJump) path.Add(new Point(X(program.StartOf(i)), Y(program.TargetOf(i))));
            path.Add(new Point(X(program.EndOf(i)), Y(program.TargetOf(i))));
        }
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 2, 2)));
        var pen = new Pen(wanted, 2) { LineJoin = PenLineJoin.Round };
        // What is still to come is lighter.
        var nowX = Now is { } n ? X(n) : Plot.Left;
        if (Now is not null)
        {
            context.PushClip(new RectangleGeometry(new Rect(Plot.Left - 2, Plot.Top - 2, Math.Max(nowX - Plot.Left + 2, 0), Plot.Height + 4)));
            DrawPath(context, pen, path);
            context.Pop();
            context.PushClip(new RectangleGeometry(new Rect(nowX, Plot.Top - 2, Math.Max(Plot.Right + 2 - nowX, 0), Plot.Height + 4)));
            context.PushOpacity(0.5);
        }
        DrawPath(context, pen, path);
        if (Now is not null) { context.Pop(); context.Pop(); }
        for (var i = 1; i < path.Count; i++) for (var part = 0; part < 8; part++) boxes.Add(new Rect(path[i - 1] + (path[i] - path[i - 1]) * (part / 8.0), path[i - 1] + (path[i] - path[i - 1]) * ((part + 1) / 8.0)));
        var run = new List<Point>();
        foreach (var (at, value) in trace)
        {
            if (double.IsFinite(value)) { run.Add(new Point(X(at), Y(value))); continue; }
            DrawPath(context, new Pen(actual, 2) { LineJoin = PenLineJoin.Round }, run);
            run.Clear();
        }
        DrawPath(context, new Pen(actual, 2) { LineJoin = PenLineJoin.Round }, run);
        for (var i = 1; i < trace.Count; i++) if (double.IsFinite(trace[i - 1].Value) && double.IsFinite(trace[i].Value)) boxes.Add(new Rect(new Point(X(trace[i - 1].At), Y(trace[i - 1].Value)), new Point(X(trace[i].At), Y(trace[i].Value))));
        if (Now is { } now)
        {
            context.DrawLine(new Pen(Foreground, 1) { DashStyle = new DashStyle([3, 3], 0) }, new Point(nowX, Plot.Top), new Point(nowX, Plot.Bottom));
            context.DrawEllipse(Background, new Pen(wanted, 2.5), new Point(nowX, Y(SetpointNow(program, now))), 5, 5);
            if (double.IsFinite(Measured)) context.DrawEllipse(actual, new Pen(Background, 1.5), new Point(nowX, Y(Measured)), 5, 5);
        }
        context.Pop();
        DrawNames(context, program, boxes, line);
        DrawLimitNames(context, boxes);

        if (_pointer is not { } hours) return;
        var pointed = TimeSpan.FromHours(Math.Min(hours, program.Duration.TotalHours));
        var index = program.SegmentAt(pointed);
        context.DrawLine(new Pen(LineBrush, 1), new Point(X(pointed), Plot.Top), new Point(X(pointed), Plot.Bottom));
        var rows = new List<(Brush?, string, string)> { (wanted, UiTexts.Get("Setpoint"), ValueText(program.ValueAt(pointed))) };
        // At the same place there can be many values, from the time of waiting. The last one counts.
        if (Now >= pointed && trace.LastOrDefault(t => t.At <= pointed, (At: TimeSpan.MinValue, Value: double.NaN)) is { Value: var was } && double.IsFinite(was)) rows.Add((actual, UiTexts.Get("Actual"), ValueText(was)));
        DrawTip(context, new Point(X(pointed), Plot.Top), $"{program.Segments[index].Name}, {TimeText(pointed)}", rows);
    }

    private double X(TimeSpan at) => Plot.Left + Math.Clamp(at / Shown!.Duration, 0, 1) * Plot.Width;

    private void DrawTimes(DrawingContext context, Size size, SetpointProgram program)
    {
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        var step = TrendLines.Step(program.Duration, Math.Max((int)(Plot.Width / 70), 2));
        var right = double.NegativeInfinity;
        for (var at = TimeSpan.Zero; at <= program.Duration; at += step)
        {
            var x = Math.Round(X(at)) + 0.5;
            context.DrawLine(new Pen(LineBrush, 1), new Point(x, Plot.Bottom), new Point(x, Plot.Bottom + 4));
            var text = Text(at == TimeSpan.Zero ? "0" : TimeText(at, program.Duration.TotalHours >= 1), SmallSize, SecondaryBrush);
            var left = Math.Clamp(x - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (left < right + 8) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
    }

    // At the top or at the bottom of the step, whichever is free of lines.
    private void DrawNames(DrawingContext context, SetpointProgram program, List<Rect> boxes, double line)
    {
        for (var i = 0; i < program.Segments.Count; i++)
        {
            double left = X(program.StartOf(i)), width = X(program.EndOf(i)) - left;
            if (width < 30) continue;
            var text = Text(program.Segments[i].Name, SmallSize, i == IndexNow && Now is not null ? Foreground : SecondaryBrush, maxWidth: width - 6);
            text.TextAlignment = TextAlignment.Center;
            var spots = new[] { Plot.Top + 2, Plot.Bottom - line - 2 }.Select(y => new Rect(left + 3, y, width - 6, line)).ToArray();
            var spot = spots.Where(s => !boxes.Any(s.IntersectsWith)).DefaultIfEmpty(spots[0]).First();
            context.DrawText(text, spot.TopLeft);
            boxes.Add(spot);
        }
    }

    private static void DrawPath(DrawingContext context, Pen pen, IReadOnlyList<Point> points)
    {
        if (points.Count < 2) return;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo([.. points.Skip(1)], true, true);
        }
        context.DrawGeometry(null, pen, geometry);
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty && Shown is { } program) SetPointer(Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1) * program.Duration.TotalHours);
    }

    private protected override void MovePointer(int steps)
    {
        if (Shown is not { } program) return;
        var all = program.Duration.TotalHours;
        SetPointer(_pointer is { } p ? Math.Clamp(p + steps * all / 50, 0, all) : Math.Min((Now ?? TimeSpan.Zero).TotalHours, all));
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(double? hours)
    {
        if (_pointer == hours) return;
        _pointer = hours;
        InvalidateVisual();
    }
}
