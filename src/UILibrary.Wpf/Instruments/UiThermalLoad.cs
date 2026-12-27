using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>How warm a motor is by a <see cref="MotorThermalModel"/>: the time that was, and where it goes at the current now.</summary>
public class UiThermalLoad : UiChart
{
    private static DependencyProperty Add(string name, TimeSpan value) => DependencyProperty.Register(name, typeof(TimeSpan), typeof(UiThermalLoad), Meta(value), v => (TimeSpan)v > TimeSpan.Zero);
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(MotorThermalModel), typeof(UiThermalLoad),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiThermalLoad)d).Listen((MotorThermalModel?)e.OldValue, (MotorThermalModel?)e.NewValue)));
    public static readonly DependencyProperty PastProperty = Add(nameof(Past), TimeSpan.FromMinutes(30));
    public static readonly DependencyProperty FutureProperty = Add(nameof(Future), TimeSpan.FromMinutes(15));

    private double? _pointer; // minutes from now
    private string _description;

    public UiThermalLoad() => _description = Description;

    public MotorThermalModel? Model { get => (MotorThermalModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    /// <summary>How much of the time before now to show. Half an hour to begin with.</summary>
    public TimeSpan Past { get => (TimeSpan)GetValue(PastProperty); set => SetValue(PastProperty, value); }
    /// <summary>How far to look ahead. A quarter of an hour to begin with.</summary>
    public TimeSpan Future { get => (TimeSpan)GetValue(FutureProperty); set => SetValue(FutureProperty, value); }

    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    protected override Size NaturalSize => new(460, 300);
    private protected override bool IsPointing => _pointer is not null;
    private protected override string? ShownUnit => "%";
    internal double? Pointed => _pointer;

    // Weak, because a model lives longer than the page that shows it.
    private void Listen(MotorThermalModel? before, MotorThermalModel? now)
    {
        if (before is not null) WeakEventManager<MotorThermalModel, EventArgs>.RemoveHandler(before, nameof(MotorThermalModel.Changed), OnChanged);
        if (now is not null) WeakEventManager<MotorThermalModel, EventArgs>.AddHandler(now, nameof(MotorThermalModel.Changed), OnChanged);
        _pointer = null;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        Findings = Model?.Check() ?? [];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    private static string Percent(double value) => UiTexts.Format("{0} %", value.ToString("0", CultureInfo.CurrentCulture));

    public override string Description => Model is not { Time: not null } model ? UiTexts.Get("No data")
        : UiTexts.Fill($"{Percent(model.Level)} of the way to a trip") + string.Concat(Figures(model).Select(f => $", {f.Name} {f.Value}")) + string.Concat(Findings.Select(f => ". " + f.Text));

    private static IEnumerable<(string Name, string Value)> Figures(MotorThermalModel model)
    {
        yield return (UiTexts.Get("Current"), double.IsFinite(model.Current) ? $"{UiMotorStart.Amperes(model.Current)}, {Percent(model.Current / model.RatedCurrent * 100)}" : UiTexts.Get("No signal"));
        if (model.CanStartIn is { } wait) yield return (UiTexts.Get("Can start again"), wait == TimeSpan.Zero ? UiTexts.Get("now") : UiTexts.Fill($"in {UiSetpointProgram.TimeText(wait)}"));
        yield return (UiTexts.Get("Starts in an hour"), model.StartsInHour.ToString(CultureInfo.CurrentCulture));
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        double top = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 4;
        }
        if (Model is not { Time: { } now } model)
        {
            DrawNothing(context, size, top);
            return;
        }
        var line = Text("0", SmallSize, Foreground).Height;
        var tone = Findings.Count > 0 && Findings[0].Tone is Tone.Danger or Tone.Warning ? Findings[0].Tone : Tone.Accent;
        var level = Text(Percent(model.Level), FontSize * 2.2, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(level, new Point(0, top));
        context.DrawText(Text(UiTexts.Get("On the way to a trip"), SmallSize, SecondaryBrush, maxWidth: size.Width), new Point(0, top + level.Height));
        var figures = Figures(model).ToArray();
        var left = Math.Max(level.Width + 24, size.Width * 0.32);
        var cell = (size.Width - left) / figures.Length;
        if (cell >= 70)
            for (var i = 0; i < figures.Length; i++)
            {
                context.DrawText(Text(figures[i].Name, SmallSize, SecondaryBrush, maxWidth: cell - 8), new Point(left + i * cell, top + 6));
                context.DrawText(Text(figures[i].Value, SmallSize, Foreground, bold: true, maxWidth: cell - 8), new Point(left + i * cell, top + 6 + line));
            }
        top += level.Height + line + 8;
        var bottom = size.Height;
        foreach (var finding in Findings.Take(Math.Max((int)((size.Height - top - 90) / (line + 4)), 1)).Reverse())
        {
            bottom -= line + 4;
            DrawState(context, finding.Tone, finding.Text, new Point(0, bottom + 2), size.Width);
        }

        var past = model.History.Where(p => p.Time >= now - Past).ToArray();
        // The one before cuts the line at the edge.
        if (model.History.LastOrDefault(p => p.Time < now - Past) is { Time.Ticks: > 0 } outside) past = [outside, .. past];
        var future = Enumerable.Range(0, 41).Select(i => (Minutes: Future.TotalMinutes * i / 40, Level: model.LevelAfter(Future * (i / 40.0), model.Current))).ToArray();
        // No further than the trip: after it there is no current.
        if (model.TripsIn is { } trip) future = [.. future.Where(f => f.Minutes < trip.TotalMinutes), .. trip <= Future ? [(trip.TotalMinutes, Math.Max(model.Level, 100))] : Array.Empty<(double, double)>()];
        if (!DrawAxes(context, new Size(size.Width, bottom), top, 0, past.Select(p => p.Value).Concat(future.Select(f => f.Level)).Append(110).Max())) { Plot = Rect.Empty; return; }
        DrawTimes(context, size);

        var hundred = Math.Round(Y(100)) + 0.5;
        context.PushOpacity(0.14);
        context.DrawRectangle(DangerBrush, null, new Rect(new Point(Plot.Left, Plot.Top), new Point(Plot.Right, Math.Max(hundred, Plot.Top))));
        context.Pop();
        context.DrawLine(new Pen(DangerBrush, 1.5), new Point(Plot.Left, hundred), new Point(Plot.Right, hundred));
        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        context.DrawLine(new Pen(LineBrush, 1), new Point(X(0), Plot.Top), new Point(X(0), Plot.Bottom));
        if (past.Length > 0) context.DrawGeometry(null, new Pen(AccentBrush, 2) { LineJoin = PenLineJoin.Round }, TrendLines.Build(past, t => X((t - now).TotalMinutes), (t, v) => new Point(X((t - now).TotalMinutes), Y(v))));
        for (var i = 1; i < future.Length; i++)
        {
            var (from, to) = (new Point(X(future[i - 1].Minutes), Y(future[i - 1].Level)), new Point(X(future[i].Minutes), Y(future[i].Level)));
            boxes.Add(new Rect(from, to));
        }
        if (future.Length > 1) context.DrawGeometry(null, new Pen(AccentBrush, 2) { DashStyle = new DashStyle([2, 2], 0), DashCap = PenLineCap.Flat }, Path([.. future.Select(f => new Point(X(f.Minutes), Y(f.Level)))]));
        context.Pop();
        context.DrawEllipse(BrushFor(tone), new Pen(Background, 2), new Point(X(0), Y(model.Level)), 5, 5);
        var words = Text(UiTexts.Get("Trip"), SmallSize, Foreground);
        if (hundred - words.Height - 2 >= Plot.Top) context.DrawText(words, new Point(Plot.Left + 4, hundred - words.Height - 1));

        if (_pointer is not { } minutes) return;
        var at = X(minutes);
        context.DrawLine(new Pen(LineBrush, 1), new Point(at, Plot.Top), new Point(at, Plot.Bottom));
        var value = minutes > 0 ? model.TripsIn is { } end && minutes > end.TotalMinutes ? double.NaN : model.LevelAfter(TimeSpan.FromMinutes(minutes), model.Current)
            : past.Where(p => (p.Time - now).TotalMinutes <= minutes).Select(p => p.Value).DefaultIfEmpty(double.NaN).Last();
        DrawTip(context, new Point(at, Plot.Top), now.AddMinutes(minutes).ToString("T", CultureInfo.CurrentCulture), [(null, minutes > 0 ? UiTexts.Get("If the current stays") : UiTexts.Get("On the way to a trip"), double.IsFinite(value) ? Percent(value) : "–")]);
    }

    private static StreamGeometry Path(Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo(points[1..], true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private double X(double minutes) => Plot.Left + (minutes + Past.TotalMinutes) / (Past + Future).TotalMinutes * Plot.Width;

    private void DrawTimes(DrawingContext context, Size size)
    {
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        var step = TrendLines.Step(Past + Future, Math.Max((int)(Plot.Width / 60), 2));
        var right = double.NegativeInfinity;
        for (var at = -step * Math.Floor(Past / step); at <= Future; at += step)
        {
            var text = Text(at == TimeSpan.Zero ? UiTexts.Get("Now") : UiTexts.Format("{0} min", at.TotalMinutes.ToString("+0.##;-0.##", CultureInfo.CurrentCulture)), SmallSize, SecondaryBrush);
            var left = Math.Clamp(X(at.TotalMinutes) - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (left < right + 8) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty) SetPointer(Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1) * (Past + Future).TotalMinutes - Past.TotalMinutes);
    }

    private protected override void MovePointer(int steps)
    {
        if (Model?.Time is not null) SetPointer(Math.Clamp((_pointer ?? 0) + steps * (Past + Future).TotalMinutes / 45, -Past.TotalMinutes, Future.TotalMinutes));
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(double? minutes)
    {
        if (_pointer == minutes) return;
        _pointer = minutes;
        InvalidateVisual();
    }
}
