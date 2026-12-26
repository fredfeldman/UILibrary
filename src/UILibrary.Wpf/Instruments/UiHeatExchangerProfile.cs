using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>The temperatures of both sides of a heat exchanger along its way, over the heat, with the place where they come closest.</summary>
public class UiHeatExchangerProfile : UiChart
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiHeatExchangerProfile),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiHeatExchangerProfile)d).Tell()));
    public static readonly DependencyProperty ExchangeProperty = Add<HeatExchange?>(nameof(Exchange), null);
    public static readonly DependencyProperty HeatProperty = Add(nameof(Heat), double.NaN);
    public static readonly DependencyProperty SmallestDifferenceProperty = Add(nameof(SmallestDifference), double.NaN);

    private double? _pointer;
    private string _description;

    static UiHeatExchangerProfile()
    {
        UnitProperty.OverrideMetadata(typeof(UiHeatExchangerProfile), Meta("°C"));
        FormatProperty.OverrideMetadata(typeof(UiHeatExchangerProfile), Meta("0.0"));
    }

    public UiHeatExchangerProfile() => _description = Description;

    /// <summary>Set a new one to show new values.</summary>
    public HeatExchange? Exchange { get => (HeatExchange?)GetValue(ExchangeProperty); set => SetValue(ExchangeProperty, value); }
    /// <summary>What goes over, in kW. NaN, the default, shows the heat in percent.</summary>
    public double Heat { get => (double)GetValue(HeatProperty); set => SetValue(HeatProperty, value); }
    /// <summary>Warns when the two sides come closer than this, in kelvin. NaN, the default, for none.</summary>
    public double SmallestDifference { get => (double)GetValue(SmallestDifferenceProperty); set => SetValue(SmallestDifferenceProperty, value); }

    protected override Size NaturalSize => new(480, 300);
    private protected override bool IsPointing => _pointer is not null;
    internal double? Pointed => _pointer;
    private bool HasHeat => double.IsFinite(Heat) && Heat > 0;
    private static string Kelvin(double value) => $"{value.ToString("0.0", CultureInfo.CurrentCulture)} K";

    private (Tone Tone, string Words) State
    {
        get
        {
            if (Exchange is not { HasSignal: true } x) return (Tone.Neutral, UiTexts.Get("No signal"));
            if (!x.IsPossible) return (Tone.Danger, UiTexts.Get("The cold side is warmer than the hot one. Check the sensors and the flow"));
            var words = UiTexts.Fill($"Closest {Kelvin(x.Pinch.Difference)}, mean {Kelvin(x.MeanDifference)}") + (HasHeat ? $", {x.Conductance(Heat).ToString("0.##", CultureInfo.CurrentCulture)} kW/K" : "");
            return x.Pinch.Difference < SmallestDifference ? (Tone.Warning, words + UiTexts.Fill($", closer than {Kelvin(SmallestDifference)}")) : (double.IsFinite(SmallestDifference) ? Tone.Success : Tone.Accent, words);
        }
    }

    public override string Description => Exchange is not { HasSignal: true } x ? State.Words
        : UiTexts.Fill($"{x.Hot.Name} from {ValueText(x.Hot.Inlet)} to {ValueText(x.Hot.Outlet)}, {x.Cold.Name} from {ValueText(x.Cold.Inlet)} to {ValueText(x.Cold.Outlet)}") + ". " + State.Words;

    private void Tell()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    internal double X(double share) => Plot.Left + share * Plot.Width;

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Exchange is not { HasSignal: true } x)
        {
            DrawNothing(context, size, top, Exchange is null ? null : UiTexts.Get("No signal"));
            return;
        }
        var (tone, words) = State;
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        DrawState(context, tone, words, new Point(0, top), size.Width);
        top = DrawLegend(context, size, top + line + 4, [(x.Hot.Name, DangerBrush ?? SeriesBrush(1)), (x.Cold.Name, SeriesBrush(0))]);
        var temperatures = x.Points.SelectMany(p => new[] { p.Hot, p.Cold }).ToList();
        if (!DrawAxes(context, new Size(size.Width, Math.Max(size.Height - line - 4, 0)), top, temperatures.Min(), temperatures.Max())) { Plot = Rect.Empty; return; }
        var below = Text(UiTexts.Get("Heat") + (HasHeat ? ", kW" : ", %"), SmallSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(below, new Point(Plot.Left + Math.Max((Plot.Width - below.Width) / 2, 0), size.Height - below.Height));
        var whole = HasHeat ? Heat : 100;
        DrawXAxis(context, size, 0, whole, 0, whole, false);
        DrawLimitLines(context);

        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        Point[] hot = [.. x.Points.Select(p => new Point(X(p.Share), Y(p.Hot)))], cold = [.. x.Points.Select(p => new Point(X(p.Share), Y(p.Cold)))];
        Line(hot, DangerBrush ?? SeriesBrush(1), true);
        Line(cold, SeriesBrush(0), x.Flow == HeatFlow.Parallel);
        if (x.IsPossible)
        {
            double at = X(x.Pinch.Share), from = Y(x.Pinch.Hot), to = Y(x.Pinch.Cold);
            context.DrawLine(new Pen(Foreground, 1.5) { DashStyle = new DashStyle([2, 2], 0) }, new Point(at, from), new Point(at, to));
            var text = Text(Kelvin(x.Pinch.Difference), SmallSize, Foreground, bold: true);
            var left = at + 6 + text.Width <= Plot.Right ? at + 6 : at - 6 - text.Width;
            // Between the lines, or where they are too close, above or below them.
            var middle = (from + to) / 2 - text.Height / 2;
            var places = new[] { middle, from - text.Height - 14, to + 14 }.Select(y => new Rect(left, y, text.Width, text.Height)).ToArray();
            var place = places.Where(p => p.Top >= Plot.Top && p.Bottom <= Plot.Bottom && !boxes.Any(p.IntersectsWith)).Concat(places).First();
            context.DrawText(text, place.TopLeft);
            boxes.Add(place);
        }
        context.Pop();
        DrawLimitNames(context, boxes);
        if (_pointer is not { } share) return;
        var point = x.At(share);
        context.DrawLine(new Pen(LineBrush, 1), new Point(X(share), Plot.Top), new Point(X(share), Plot.Bottom));
        DrawTip(context, new Point(X(share), Plot.Top), $"{(share * whole).ToString("0.#", CultureInfo.CurrentCulture)} {(HasHeat ? "kW" : "%")}",
            [(DangerBrush, x.Hot.Name, ValueText(point.Hot)), (SeriesBrush(0), x.Cold.Name, ValueText(point.Cold)), (null, UiTexts.Get("Difference"), Kelvin(point.Difference))]);

        // With an arrow for the way it flows.
        void Line(Point[] points, Brush brush, bool goesRight)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(points[0], false, false);
                g.PolyLineTo(points[1..], true, true);
            }
            context.DrawGeometry(null, new Pen(brush, 2.5) { LineJoin = PenLineJoin.Round }, geometry);
            for (var i = 1; i < points.Length; i++)
                for (var part = 0; part < 8; part++) boxes.Add(new Rect(points[i - 1] + (points[i] - points[i - 1]) * (part / 8.0), points[i - 1] + (points[i] - points[i - 1]) * ((part + 1) / 8.0)));
            foreach (var place in new[] { 0.27, 0.77 })
            {
                var at = Plot.Left + place * Plot.Width;
                var k = Math.Max(Array.FindIndex(points, p => p.X >= at), 1);
                var (a, b) = (points[k - 1], points[k]);
                if (b.X <= a.X) continue;
                var way = b - a;
                way.Normalize();
                if (!goesRight) way = -way;
                var tip = a + (b - a) * ((at - a.X) / (b.X - a.X)) + way * 6;
                var side = new Vector(-way.Y, way.X);
                context.DrawGeometry(brush, null, Polygon(tip, tip - way * 12 + side * 6, tip - way * 12 - side * 6));
            }
        }
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty) SetPointer(Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (!Plot.IsEmpty) SetPointer(_pointer is { } p ? Math.Clamp(Math.Round(p * 50) + steps, 0, 50) / 50 : Exchange!.Pinch.Share);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(double? share)
    {
        if (_pointer == share) return;
        _pointer = share;
        InvalidateVisual();
    }
}
