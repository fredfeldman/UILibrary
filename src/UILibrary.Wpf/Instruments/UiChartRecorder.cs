using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

public enum RecorderPaper
{
    /// <summary>A strip that feeds down, away from the pens. The newest reading is at the top.</summary>
    Strip,
    /// <summary>A round chart, one <see cref="UiChartRecorder.Span"/> per turn, clockwise from the top.</summary>
    Round,
}

/// <summary>Paper chart recorder with up to four pens that share one scale.</summary>
public class UiChartRecorder : UiChart
{
    public const int MaxPens = 4;

    public static readonly DependencyProperty PaperProperty = DependencyProperty.Register(nameof(Paper), typeof(RecorderPaper), typeof(UiChartRecorder), Meta(RecorderPaper.Strip));
    public static readonly DependencyProperty SpanProperty = DependencyProperty.Register(nameof(Span), typeof(TimeSpan), typeof(UiChartRecorder),
        Meta(TimeSpan.FromDays(1)), v => (TimeSpan)v >= TimeSpan.FromSeconds(1) && (TimeSpan)v <= TimeSpan.FromDays(3660));
    public static readonly DependencyProperty ViewTimeProperty = DependencyProperty.Register(nameof(ViewTime), typeof(DateTime?), typeof(UiChartRecorder),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiChartRecorder)d).ClearPointer()));
    public static readonly DependencyProperty PaperBrushProperty = DependencyProperty.Register(nameof(PaperBrush), typeof(Brush), typeof(UiChartRecorder), Meta(Brushes.Ivory));
    public static readonly DependencyProperty PaperLineBrushProperty = DependencyProperty.Register(nameof(PaperLineBrush), typeof(Brush), typeof(UiChartRecorder), Meta(Brushes.LightGray));
    public static readonly DependencyProperty PaperInkBrushProperty = DependencyProperty.Register(nameof(PaperInkBrush), typeof(Brush), typeof(UiChartRecorder), Meta(Brushes.DimGray));

    private readonly TrendSeriesCollection _pens;
    private readonly List<(TrendSeries Pen, Point At)> _tips = [];
    private DateTime? _pointer;

    public UiChartRecorder() => _pens = new TrendSeriesCollection(MaxPens, InvalidateVisual);

    public RecorderPaper Paper { get => (RecorderPaper)GetValue(PaperProperty); set => SetValue(PaperProperty, value); }
    /// <summary>Time on the visible strip, or per turn of a round chart. A day by default.</summary>
    public TimeSpan Span { get => (TimeSpan)GetValue(SpanProperty); set => SetValue(SpanProperty, value); }
    /// <summary>The time to look back at: the strip's top end, or a time on the round chart to show. Null, the default, follows the newest reading.</summary>
    public DateTime? ViewTime { get => (DateTime?)GetValue(ViewTimeProperty); set => SetValue(ViewTimeProperty, value); }
    public Brush? PaperBrush { get => (Brush?)GetValue(PaperBrushProperty); set => SetValue(PaperBrushProperty, value); }
    public Brush? PaperLineBrush { get => (Brush?)GetValue(PaperLineBrushProperty); set => SetValue(PaperLineBrushProperty, value); }
    public Brush? PaperInkBrush { get => (Brush?)GetValue(PaperInkBrushProperty); set => SetValue(PaperInkBrushProperty, value); }

    /// <summary>One series per pen.</summary>
    public ObservableCollection<TrendSeries> Series => _pens;

    protected override Size NaturalSize => Paper == RecorderPaper.Strip ? new(360, 420) : new(400, 440);
    internal DateTime? Pointer => _pointer;
    internal int SlotOf(TrendSeries series) => _pens.SlotOf(series);
    private protected override bool IsPointing => _pointer is not null;

    public override string Description
    {
        get
        {
            var latest = Series.Where(s => s.Count > 0).Select(s => $"{s.Name} {ValueText(s[^1].Value)}").ToArray();
            return latest.Length == 0 ? UiTexts.Get("No data") : string.Join(", ", latest) + (ViewTime is { } t ? UiTexts.Fill($", showing {t.ToString("g", CultureInfo.CurrentCulture)}") : "");
        }
    }

    // ---- Time ----

    private DateTime? Newest => Series.Where(s => s.Count > 0).Select(s => (DateTime?)s[^1].Time).DefaultIfEmpty().Max();
    private DateTime? Oldest => Series.Where(s => s.Count > 0).Select(s => (DateTime?)s[0].Time).DefaultIfEmpty().Min();

    /// <summary>The time on the paper. Round charts start at whole turns: midnight for a day, Monday for a week.</summary>
    internal (DateTime From, DateTime To) Shown
    {
        get
        {
            var time = ViewTime ?? Newest ?? DateTime.Now;
            if (Paper == RecorderPaper.Strip) return (time - DateTime.MinValue > Span ? time - Span : DateTime.MinValue, time - DateTime.MinValue > Span ? time : DateTime.MinValue + Span);
            var from = new DateTime(time.Ticks / Span.Ticks * Span.Ticks, time.Kind);
            return (from, DateTime.MaxValue - from > Span ? from + Span : DateTime.MaxValue);
        }
    }

    /// <summary>Shows the paper before this one, down to the oldest reading.</summary>
    public void ShowPrevious()
    {
        if (Oldest is { } oldest && oldest < Shown.From) SetCurrentValue(ViewTimeProperty, Paper == RecorderPaper.Strip ? Shown.From : Shown.From.AddTicks(-1));
    }

    /// <summary>Shows the paper after this one, and follows the newest reading again when that is it.</summary>
    public void ShowNext()
    {
        if (ViewTime is null) return;
        var next = Paper == RecorderPaper.Strip ? Shown.To + Span : Shown.To;
        SetCurrentValue(ViewTimeProperty, Newest is not { } newest || next > newest || (Paper == RecorderPaper.Round && newest < Shown.To + Span) ? null : next);
    }

    /// <summary>Follows the newest reading.</summary>
    public void ShowLive() => SetCurrentValue(ViewTimeProperty, null);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.PageUp) ShowPrevious();
        else if (e.Key == Key.PageDown) ShowNext();
        else if (e.Key == Key.End) ShowLive();
        else { base.OnKeyDown(e); return; }
        e.Handled = true;
    }

    // ---- Drawing ----

    private Brush PenBrush(TrendSeries pen) => TryFindResource("Ui.Brush.Pen." + (_pens.SlotOf(pen) + 1)) as Brush ?? AccentBrush ?? Brushes.SteelBlue;

    private IEnumerable<ChartLimit> PrintedLimits => (Limits ?? []).Where(l => double.IsFinite(l.Value));

    protected override void Draw(DrawingContext context, Size size)
    {
        _tips.Clear();
        var top = DrawTitle(context, size);
        top = DrawKey(context, size, top) + 6;
        var room = new Rect(0, top, size.Width, Math.Max(size.Height - top, 0));
        Plot = default;
        if (room.Height < 60 || room.Width < 60) return;

        var (from, to) = Shown;
        FitScale(from, to);
        if (Paper == RecorderPaper.Strip) DrawStrip(context, room, from, to); else DrawRound(context, room, from, to);

        if (_pointer is not { } pointer || pointer < from || pointer > to) return;
        var rows = new List<(Brush?, string, string)>();
        foreach (var pen in Series.Where(s => s.Count > 0))
        {
            var point = pen.Nearest(pointer)!.Value;
            // Not a value from far away, when a pen has stopped or not started.
            if ((point.Time - pointer).Duration() > Span / 60) point = new(pointer, double.NaN);
            else if (double.IsFinite(point.Value)) context.DrawEllipse(PenBrush(pen), new Pen(PaperBrush, 2), Place(point.Time, point.Value), 5, 5);
            rows.Add((PenBrush(pen), pen.Name, ValueText(point.Value)));
        }
        rows.AddRange(PrintedLimits.Select(l => ((Brush?)null, l.Name, ValueText(l.Value))));
        DrawTip(context, Place(pointer, Axis.Min), pointer.ToString("G", CultureInfo.CurrentCulture), rows);
    }

    private void FitScale(DateTime from, DateTime to)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        if (!double.IsFinite(Minimum) || !double.IsFinite(Maximum))
            foreach (var pen in Series)
                for (var i = pen.IndexAt(from); i < pen.Count && pen[i].Time <= to; i++)
                    if (double.IsFinite(pen[i].Value)) (min, max) = (Math.Min(min, pen[i].Value), Math.Max(max, pen[i].Value));
        foreach (var limit in PrintedLimits) (min, max) = (Math.Min(min, limit.Value), Math.Max(max, limit.Value));
        if (!double.IsFinite(min) || !double.IsFinite(max)) (min, max) = (0, 100);
        (min, max) = Scale.Round(min, max, 5);
        if (double.IsFinite(Minimum)) min = Minimum;
        if (double.IsFinite(Maximum)) max = Maximum;
        Axis = (min, max > min ? max : min + 1);
    }

    /// <summary>0 to 1 on the printed scale. A pen stops at the edge, as on a real recorder.</summary>
    private double Fraction(double value) => Math.Clamp((value - Axis.Min) / (Axis.Max - Axis.Min), 0, 1);

    private static double Turn((DateTime From, DateTime To) shown, DateTime time) => (time - shown.From) / (shown.To - shown.From);

    /// <summary>Where a reading is on the paper.</summary>
    internal Point Place(DateTime time, double value)
    {
        var turn = Turn(Shown, time);
        if (Paper == RecorderPaper.Strip) return new Point(Plot.Left + Fraction(value) * Plot.Width, Plot.Bottom - turn * Plot.Height);
        return OnDisc(turn, Hub + Fraction(value) * (Plot.Width / 2 - Hub));
    }

    private double Hub => Plot.Width / 2 * 0.2;

    private Point OnDisc(double turn, double radius)
    {
        var angle = turn * 2 * Math.PI;
        return new Point(Plot.Left + Plot.Width / 2 + radius * Math.Sin(angle), Plot.Top + Plot.Height / 2 - radius * Math.Cos(angle));
    }

    private void DrawPens(DrawingContext context, DateTime from, DateTime to, Func<DateTime, double> along, double longest)
    {
        foreach (var pen in Series.Where(s => s.Count > 0))
        {
            var line = new Pen(PenBrush(pen), 1.75) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            context.DrawGeometry(null, line, TrendLines.Build(pen, from, to, along, Place, longest));
            var last = pen[^1];
            if (double.IsFinite(last.Value) && last.Time >= from && last.Time <= to) _tips.Add((pen, Place(last.Time, last.Value)));
        }
    }

    private Pen PaperLine(bool strong) => new(PaperLineBrush, strong ? 1.25 : 0.5);
    private Pen LimitLine => new(PaperInkBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat };

    private static string TimeText(DateTime time, TimeSpan step, TimeSpan span) => time.ToString(
        step < TimeSpan.FromMinutes(1) ? "T" : step < TimeSpan.FromDays(1) ? "t" : span <= TimeSpan.FromDays(7) ? "ddd" : "d", CultureInfo.CurrentCulture);

    private void DrawStrip(DrawingContext context, Rect room, DateTime from, DateTime to)
    {
        const double margin = 16;
        var step = Scale.Step(Axis.Max - Axis.Min, 5);
        var line = Text("0", SmallSize, PaperInkBrush).Height;
        // The scale is on the recorder, above the paper; the paper feeds under it.
        Plot = new Rect(room.Left + margin, room.Top + line + 10, room.Width - 2 * margin, room.Height - line - 10);
        var paper = new Rect(room.Left, Plot.Top, room.Width, Plot.Height);
        context.PushClip(new RectangleGeometry(paper));
        context.DrawRectangle(PaperBrush, null, paper);

        foreach (var tick in Scale.Ticks(Axis.Min, Axis.Max, 25))
            context.DrawLine(PaperLine(false), Place(from, tick), Place(to, tick));
        var time = TrendLines.Step(Span, (int)(Plot.Height / 55));
        foreach (var mark in TrendLines.Marks(from, to, time / 5)) context.DrawLine(PaperLine(false), Place(mark, Axis.Min), Place(mark, Axis.Max));
        foreach (var tick in Scale.Ticks(Axis.Min, Axis.Max, 5)) context.DrawLine(PaperLine(true), Place(from, tick), Place(to, tick));
        foreach (var mark in TrendLines.Marks(from, to, time))
        {
            context.DrawLine(PaperLine(true), Place(mark, Axis.Min), Place(mark, Axis.Max));
            var text = Text(TimeText(mark, time, Span), SmallSize - 1, PaperInkBrush);
            context.DrawText(text, Place(mark, Axis.Min) + new Vector(3, 1));
        }
        // Sprocket holes move with the paper.
        var holes = Span / Math.Max(Plot.Height / 18, 1);
        foreach (var mark in TrendLines.Marks(from, to, holes))
            foreach (var x in new[] { paper.Left + margin / 2, paper.Right - margin / 2 })
                context.DrawEllipse(Background, null, new Point(x, Place(mark, Axis.Min).Y), 2.75, 2.75);

        foreach (var limit in PrintedLimits) context.DrawLine(LimitLine, Place(from, limit.Value), Place(to, limit.Value));
        DrawPens(context, from, to, t => Turn((from, to), t) * Plot.Height, double.PositiveInfinity);
        context.Pop();

        foreach (var tick in Scale.Ticks(Axis.Min, Axis.Max, 5))
        {
            var text = Text(Scale.Text(tick, step), SmallSize, SecondaryBrush);
            var x = Place(to, tick).X;
            context.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, Math.Max(0, room.Right - text.Width)), room.Top));
        }
        foreach (var (pen, at) in _tips)
            context.DrawGeometry(PenBrush(pen), new Pen(PaperBrush, 1), Polygon(at, at + new Vector(-6, -11), at + new Vector(6, -11)));
        if (_pointer is { } pointer && pointer >= from && pointer <= to) context.DrawLine(new Pen(PaperInkBrush, 1), Place(pointer, Axis.Min), Place(pointer, Axis.Max));
    }

    private void DrawRound(DrawingContext context, Rect room, DateTime from, DateTime to)
    {
        var line = Text("0", SmallSize, PaperInkBrush).Height;
        var edge = Math.Min(room.Width, room.Height) / 2 - 1;
        var center = new Point(room.Left + room.Width / 2, room.Top + edge + 1);
        var radius = edge - line - 8;
        Plot = new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        context.DrawEllipse(PaperBrush, null, center, edge, edge);

        double Radius(double value) => Hub + Fraction(value) * (radius - Hub);
        foreach (var tick in Scale.Ticks(Axis.Min, Axis.Max, 25)) context.DrawEllipse(null, PaperLine(false), center, Radius(tick), Radius(tick));
        var time = TrendLines.Step(Span, (int)(2 * Math.PI * radius / 72));
        // Counted from the turn's start, so that any span divides cleanly.
        for (var i = 0; time / 4 * i < to - from; i++)
        {
            var turn = time / 4 * i / (to - from);
            context.DrawLine(PaperLine(i % 4 == 0), OnDisc(turn, Hub), OnDisc(turn, radius));
            if (i % 4 != 0) continue;
            var text = Text(TimeText(from + time * (i / 4), time, Span), SmallSize - 1, PaperInkBrush);
            // Along the rim, and never upside down.
            var degrees = turn * 360;
            var at = OnDisc(turn, radius + (edge - radius) / 2);
            context.PushTransform(new RotateTransform(degrees is > 90 and < 270 ? degrees + 180 : degrees, at.X, at.Y));
            context.DrawText(text, new Point(at.X - text.Width / 2, at.Y - text.Height / 2));
            context.Pop();
        }
        foreach (var tick in Scale.Ticks(Axis.Min, Axis.Max, 5)) context.DrawEllipse(null, PaperLine(true), center, Radius(tick), Radius(tick));
        foreach (var limit in PrintedLimits) context.DrawEllipse(null, LimitLine, center, Radius(limit.Value), Radius(limit.Value));

        // The scale, printed on two radii, clear of the time lines.
        var step = Scale.Step(Axis.Max - Axis.Min, 5);
        foreach (var turn in new[] { 0.125, 0.625 })
            foreach (var tick in Scale.Ticks(Axis.Min, Axis.Max, 5))
            {
                var text = Text(Scale.Text(tick, step), SmallSize - 1, PaperInkBrush);
                var at = OnDisc(turn, Radius(tick));
                var box = new Rect(at.X - text.Width / 2 - 2, at.Y - text.Height / 2, text.Width + 4, text.Height);
                context.PushOpacity(0.8);
                context.DrawRectangle(PaperBrush, null, box);
                context.Pop();
                context.DrawText(text, new Point(box.X + 2, box.Y));
            }
        // Over the print, like ink.
        DrawPens(context, from, to, t => Turn((from, to), t) * 2 * Math.PI * radius, 6);
        context.DrawEllipse(Background, new Pen(LineBrush, 1), center, Hub * 0.45, Hub * 0.45);
        foreach (var (pen, at) in _tips) context.DrawEllipse(PenBrush(pen), new Pen(PaperBrush, 2), at, 5, 5);
        if (_pointer is { } pointer && pointer >= from && pointer <= to) context.DrawLine(new Pen(PaperInkBrush, 1), Place(pointer, Axis.Min), Place(pointer, Axis.Max));
    }

    // The pens' names and newest values, on chips of paper, since the pen colors are made for paper.
    private double DrawKey(DrawingContext context, Size size, double top)
    {
        double x = 0, line = 0;
        foreach (var pen in Series) Entry(pen.Name, pen.Count > 0 ? ValueText(pen[^1].Value) : UiTexts.Get("No data"), new Pen(PenBrush(pen), 2.5));
        foreach (var limit in PrintedLimits) Entry(limit.Name, ValueText(limit.Value), new Pen(PaperInkBrush, 1.5) { DashStyle = new DashStyle([3, 2], 0), DashCap = PenLineCap.Flat });
        return top + line;

        void Entry(string name, string value, Pen key)
        {
            var text = Text(name, SmallSize, SecondaryBrush, maxWidth: Math.Max(size.Width * 0.6, 1));
            var number = Text(value, SmallSize, Foreground, bold: true);
            line = text.Height + 5;
            var width = 28 + text.Width + 6 + number.Width;
            if (x > 0 && x + width > size.Width) (x, top) = (0, top + line);
            context.DrawRoundedRectangle(PaperBrush, null, new Rect(x, top + 1, 22, text.Height - 2), 2, 2);
            context.DrawLine(key, new Point(x + 3, top + text.Height / 2), new Point(x + 19, top + text.Height / 2));
            context.DrawText(text, new Point(x + 28, top));
            context.DrawText(number, new Point(x + 34 + text.Width, top));
            x += width + 18;
        }
    }

    // ---- Pointer ----

    private protected override void PointAt(Point at)
    {
        if (Plot.Width <= 0) return;
        var (from, to) = Shown;
        double turn;
        if (Paper == RecorderPaper.Strip) turn = Math.Clamp((Plot.Bottom - at.Y) / Plot.Height, 0, 1);
        else
        {
            var arm = at - new Point(Plot.Left + Plot.Width / 2, Plot.Top + Plot.Height / 2);
            if (arm.Length > Plot.Width / 2 + 20 || arm.Length < Hub * 0.45) { ClearPointer(); return; }
            turn = Math.Atan2(arm.X, -arm.Y) / (2 * Math.PI);
            if (turn < 0) turn += 1;
        }
        var time = from + (to - from) * turn;
        var nearest = Series.Select(s => s.Nearest(time)).Where(p => p is not null).Select(p => p!.Value.Time)
            .Where(t => t >= from && t <= to).OrderBy(t => (t - time).Duration()).Cast<DateTime?>().FirstOrDefault();
        // Blank paper has nothing to read.
        SetPointer(nearest is { } n && (n - time).Duration() <= Span / 60 ? n : null);
    }

    private protected override void MovePointer(int steps)
    {
        var (from, to) = Shown;
        if (Series.FirstOrDefault(s => s.IndexAt(from) < s.Count && s[s.IndexAt(from)].Time <= to) is not { } pen) return;
        int first = pen.IndexAt(from), last = pen.IndexAt(to);
        if (last == pen.Count || pen[last].Time > to) last--;
        // A press moves a pixel or so, however many readings there are.
        var stride = Math.Max(1, (last - first) / 400);
        SetPointer(pen[Math.Clamp(_pointer is { } p ? pen.IndexAt(p) + steps * stride : last, first, last)].Time);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(DateTime? time)
    {
        if (_pointer == time) return;
        _pointer = time;
        InvalidateVisual();
    }
}
