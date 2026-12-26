using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// When breakers and fuses trip, on logarithmic scales of current and time, with the currents of the loads they protect.
/// It shows the curves it is given and decides nothing: whether a device suits is for its data sheet and the one who designs the panel.
/// </summary>
public class UiTripCurveChart : UiChart
{
    public const int MaxCurves = 8;

    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiTripCurveChart), Meta(value));
    public static readonly DependencyProperty CurrentMinimumProperty = Add(nameof(CurrentMinimum), double.NaN);
    public static readonly DependencyProperty CurrentMaximumProperty = Add(nameof(CurrentMaximum), double.NaN);
    public static readonly DependencyProperty FaultCurrentProperty = Add(nameof(FaultCurrent), double.NaN);
    public static readonly DependencyProperty FaultNameProperty = Add(nameof(FaultName), UiTexts.Get("Short circuit"));

    private (double Min, double Max) _x = (1, 10);
    private double? _pointer;

    public UiTripCurveChart()
    {
        Curves.CollectionChanged += (_, _) => Changed();
        Loads.CollectionChanged += (_, _) => Changed();
        void Changed()
        {
            if (Curves.Count + Loads.Count > MaxCurves) throw new InvalidOperationException($"This chart shows at most {MaxCurves} curves and loads. Use a second chart.");
            InvalidateVisual();
        }
    }

    public ObservableCollection<TripCurve> Curves { get; } = [];
    /// <summary>Drawn as dashed lines.</summary>
    public ObservableCollection<LoadCurve> Loads { get; } = [];
    /// <summary>Left end of the axis, in amperes. NaN, the default, fits it. The ends of the time are <see cref="UiChart.Minimum"/> and <see cref="UiChart.Maximum"/>, in seconds.</summary>
    public double CurrentMinimum { get => (double)GetValue(CurrentMinimumProperty); set => SetValue(CurrentMinimumProperty, value); }
    public double CurrentMaximum { get => (double)GetValue(CurrentMaximumProperty); set => SetValue(CurrentMaximumProperty, value); }
    /// <summary>A line up at the current of a short circuit, in amperes. NaN for none.</summary>
    public double FaultCurrent { get => (double)GetValue(FaultCurrentProperty); set => SetValue(FaultCurrentProperty, value); }
    public string FaultName { get => (string)GetValue(FaultNameProperty); set => SetValue(FaultNameProperty, value); }

    protected override Size NaturalSize => new(480, 420);
    private protected override bool HasLogAxis => true;
    private protected override bool IsPointing => _pointer is not null;
    private bool HasFault => double.IsFinite(FaultCurrent) && FaultCurrent > 0;

    internal double X(double current) => Plot.Left + Scale.Part(current, _x.Min, _x.Max, true) * Plot.Width;
    /// <summary>The current that the tooltip is about.</summary>
    internal double? Pointed => _pointer;
    private static string Amperes(double current) => $"{current.ToString(current < 10 ? "0.##" : current < 100 ? "0.#" : "#,0", CultureInfo.CurrentCulture)} A";

    public override string Description
    {
        get
        {
            if (Curves.Count + Loads.Count == 0) return UiTexts.Get("No curves");
            var at = _pointer ?? (HasFault ? FaultCurrent : double.NaN);
            var names = string.Join(", ", Curves.Select(c => c.Name).Concat(Loads.Select(l => l.Name)));
            return double.IsNaN(at) ? names : $"At {Amperes(at)}: " + string.Join(", ", Curves.Select(c => $"{c.Name} {Lower(c.TextAt(at))}"));
        }
    }

    private static string Lower(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Curves.Count + Loads.Count == 0)
        {
            DrawNothing(context, size, top, UiTexts.Get("No curves"));
            return;
        }
        top = DrawLegend(context, size, top, Curves.Select((c, i) => (c.Name, SeriesBrush(i))).Concat(Loads.Select((l, i) => (l.Name, SeriesBrush(Curves.Count + i)))));
        var line = Text("0", SmallSize, SecondaryBrush);
        context.DrawText(Text(UiTexts.Get("Time, s"), SmallSize, SecondaryBrush), new Point(0, top));
        top += line.Height + 2;

        var points = Curves.SelectMany(c => c.Earliest.Concat(c.Latest)).ToList();
        var steps = Loads.SelectMany(l => l.Steps).ToList();
        var times = points.Select(p => p.Y).Concat(steps.Select(s => s.Until)).Where(double.IsFinite).DefaultIfEmpty(1).ToList();
        var currents = points.Select(p => p.X).Concat(steps.Select(s => s.Current)).Concat(HasFault ? [FaultCurrent] : []).ToList();
        if (!DrawAxes(context, new Size(size.Width, Math.Max(size.Height - line.Height - 4, 0)), top, times.Min(), times.Max())) { Plot = Rect.Empty; return; }
        var below = Text(UiTexts.Get("Current, A"), SmallSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(below, new Point(Plot.Left + Math.Max((Plot.Width - below.Width) / 2, 0), size.Height - below.Height));
        _x = DrawXAxis(context, size, currents.Min(), currents.Max(), CurrentMinimum, CurrentMaximum, true);
        DrawLimitLines(context);

        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        for (var i = 0; i < Curves.Count; i++)
        {
            var brush = SeriesBrush(i);
            Point[] earliest = [.. Curves[i].Earliest.Select(Place)], latest = [.. Curves[i].Latest.Select(Place)];
            if (latest.Length > 0)
            {
                context.PushOpacity(0.22);
                context.DrawGeometry(brush, null, Polygon([.. earliest, .. latest.Reverse()]));
                context.Pop();
            }
            var pen = new Pen(brush, 2) { LineJoin = PenLineJoin.Round };
            foreach (var curve in new[] { earliest, latest }.Where(c => c.Length > 0)) DrawPath(context, pen, curve, boxes);
        }
        for (var i = 0; i < Loads.Count; i++)
        {
            var path = new List<Point>();
            var from = Plot.Bottom;
            foreach (var step in Loads[i].Steps)
            {
                var to = double.IsFinite(step.Until) ? Place(new Point(step.Current, step.Until)).Y : Plot.Top - 2;
                var x = X(step.Current);
                path.Add(new Point(x, from));
                path.Add(new Point(x, to));
                from = to;
            }
            DrawPath(context, new Pen(SeriesBrush(Curves.Count + i), 2.5) { DashStyle = new DashStyle([3, 1.5], 0), DashCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round }, path, boxes);
        }
        if (HasFault)
        {
            var x = X(FaultCurrent);
            context.DrawLine(new Pen(DangerBrush, 2), new Point(x, Plot.Top), new Point(x, Plot.Bottom));
            boxes.Add(new Rect(x - 1, Plot.Top, 2, Plot.Height));
            var text = Text($"{FaultName} {Amperes(FaultCurrent)}".Trim(), SmallSize, Foreground, bold: true, maxWidth: Plot.Width);
            // On the side that is free of curves.
            var places = Enumerable.Range(0, 12).SelectMany(row => new[] { x + 6, x - 6 - text.Width }.Select(left => new Rect(left, Plot.Top + 4 + row * (Plot.Height - text.Height - 8) / 11, text.Width, text.Height)))
                .Where(p => p.Left >= Plot.Left && p.Right <= Plot.Right).ToArray();
            var place = places.Where(p => !boxes.Any(p.IntersectsWith)).Concat(places).Append(new Rect(Plot.Left + 4, Plot.Top + 4, text.Width, text.Height)).First();
            context.DrawText(text, place.TopLeft);
            boxes.Add(place);
        }
        context.Pop();
        DrawLimitNames(context, boxes);
        if (_pointer is not { } current || X(current) is var at && (at < Plot.Left - 1 || at > Plot.Right + 1)) return;
        context.DrawLine(new Pen(LineBrush, 1), new Point(at, Plot.Top), new Point(at, Plot.Bottom));
        DrawTip(context, new Point(at, Plot.Top), Amperes(current), [.. Curves.Select((c, i) => ((Brush?)SeriesBrush(i), c.Name, c.TextAt(current)))]);
    }

    // WPF cannot draw to places very far away.
    private Point Place(Point value) => new(Math.Clamp(X(value.X), -1e5, 1e5), Math.Clamp(Y(value.Y), -1e5, 1e5));

    private static void DrawPath(DrawingContext context, Pen pen, IReadOnlyList<Point> points, List<Rect> boxes)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo([.. points.Skip(1)], true, true);
        }
        context.DrawGeometry(null, pen, geometry);
        // In short parts, because the box around a slanted line is mostly empty.
        for (var i = 1; i < points.Count; i++)
            for (var part = 0; part < 8; part++) boxes.Add(new Rect(points[i - 1] + (points[i] - points[i - 1]) * (part / 8.0), points[i - 1] + (points[i] - points[i - 1]) * ((part + 1) / 8.0)));
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty) return;
        SetPointer(Scale.Between(_x.Min, _x.Max, Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1), true));
    }

    /// <summary>Twenty steps for each power of ten, on the same places each time.</summary>
    private protected override void MovePointer(int steps)
    {
        if (Plot.IsEmpty) return;
        var at = _pointer is { } p ? Math.Round(Math.Log10(p) * 20) + steps : Math.Round(Math.Log10(HasFault ? FaultCurrent : Math.Sqrt(_x.Min * _x.Max)) * 20);
        SetPointer(Math.Clamp(Math.Pow(10, at / 20), _x.Min, _x.Max));
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(double? current)
    {
        if (_pointer == current) return;
        var old = Description;
        _pointer = current;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }
}
