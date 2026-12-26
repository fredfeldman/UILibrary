using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A state of the air with its name, such as "After the cooler".</summary>
public sealed record AirPoint(string Name, MoistAir Air);

/// <summary>The psychrometric chart: temperature and water in the air, with the way of the air through coolers, heaters and rooms.</summary>
public class UiPsychrometricChart : UiChart
{
    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiPsychrometricChart), Meta(value), isValid);
    public static readonly DependencyProperty TemperatureMinimumProperty = Add(nameof(TemperatureMinimum), double.NaN);
    public static readonly DependencyProperty TemperatureMaximumProperty = Add(nameof(TemperatureMaximum), double.NaN);
    public static readonly DependencyProperty PressureProperty = Add(nameof(Pressure), MoistAir.SeaLevel, v => (double)v is >= 0.5 and <= 2);
    public static readonly DependencyProperty IsConnectedProperty = Add(nameof(IsConnected), true);
    public static readonly DependencyProperty ShowEnthalpyProperty = Add(nameof(ShowEnthalpy), true);

    public static readonly DependencyProperty UnitsProperty = Add(nameof(Units), ChartUnits.Metric);

    private (double Min, double Max) _t = (0, 1);
    private (double Temperature, double Water)? _pointer;
    private int _point = -1;

    static UiPsychrometricChart() => UnitProperty.OverrideMetadata(typeof(UiPsychrometricChart), Meta("g/kg"));

    public UiPsychrometricChart() => Points.CollectionChanged += (_, _) => { _point = -1; _pointer = null; InvalidateVisual(); };

    /// <summary>In the order in which the air passes them. Give them the pressure of the chart.</summary>
    public ObservableCollection<AirPoint> Points { get; } = [];
    /// <summary>Left end of the axis, in °C. NaN, the default, is -10 or less. The ends of the water are <see cref="UiChart.Minimum"/> and <see cref="UiChart.Maximum"/>.</summary>
    public double TemperatureMinimum { get => (double)GetValue(TemperatureMinimumProperty); set => SetValue(TemperatureMinimumProperty, value); }
    /// <summary>NaN, the default, is 45 °C or more.</summary>
    public double TemperatureMaximum { get => (double)GetValue(TemperatureMaximumProperty); set => SetValue(TemperatureMaximumProperty, value); }
    /// <summary>The absolute pressure for which the curves are, in bar. See <see cref="MoistAir.PressureAt"/> for places high above the sea.</summary>
    public double Pressure { get => (double)GetValue(PressureProperty); set => SetValue(PressureProperty, value); }
    /// <summary>Draws arrows from each point to the next one.</summary>
    public bool IsConnected { get => (bool)GetValue(IsConnectedProperty); set => SetValue(IsConnectedProperty, value); }
    /// <summary>The lines of equal enthalpy.</summary>
    public bool ShowEnthalpy { get => (bool)GetValue(ShowEnthalpyProperty); set => SetValue(ShowEnthalpyProperty, value); }

    /// <summary>What the chart shows. The values, and the ends of the axes, are in °C and g/kg all the same.</summary>
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }
    private UnitTexts Texts => UnitTexts.Of(Units);
    private protected override double ShownFactor => Texts.WaterFactor;
    // A unit of the app's own stays.
    private protected override string? ShownUnit => Units == ChartUnits.Metric || Unit != UnitTexts.Metric.Water ? Unit : Texts.Water;

    protected override Size NaturalSize => new(640, 420);
    private protected override bool IsPointing => _pointer is not null;
    internal (double Temperature, double Water)? Pointed => _pointer;

    internal double X(double temperature) => Plot.Left + (temperature - _t.Min) / (_t.Max - _t.Min) * Plot.Width;
    private Point Place(double temperature, double water) => new(X(temperature), Math.Clamp(Y(water), -1e5, 1e5));

    private string Degrees(double value) => Texts.DegreeText(value);
    private static string Percent(double value) => $"{value.ToString("0", CultureInfo.CurrentCulture)} %";

    public override string Description => Points.Count == 0 ? UiTexts.Get("No points") : string.Join(", ", Points.Select(p => $"{p.Name} {Degrees(p.Air.Temperature)} {Percent(p.Air.Humidity)}"));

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
        var unit = Text(UiTexts.Fill($"Water, {ShownUnit}"), SmallSize, SecondaryBrush);
        context.DrawText(unit, new Point(0, top));
        if (size.Width > unit.Width + 240)
        {
            context.PushTransform(new TranslateTransform(unit.Width + 24, top));
            DrawLegend(context, size, 0, ShowEnthalpy ? [(UiTexts.Get("Relative humidity"), SeriesBrush(0)), (UiTexts.Fill($"Enthalpy, {Texts.Enthalpy}"), SeriesBrush(1))] : [(UiTexts.Get("Relative humidity"), SeriesBrush(0))]);
            context.Pop();
        }
        top += unit.Height + 2;
        var highest = Points.Select(p => p.Air.Water).Append(25).Max();
        if (!DrawAxes(context, new Size(size.Width, Math.Max(size.Height - unit.Height - 4, 0)), top, 0, highest)) { Plot = Rect.Empty; return; }
        var below = Text(UiTexts.Fill($"Temperature, {Texts.Degree}"), SmallSize, SecondaryBrush);
        context.DrawText(below, new Point(Plot.Left + (Plot.Width - below.Width) / 2, size.Height - below.Height));
        _t = DrawXAxis(context, size, Points.Select(p => p.Air.Temperature).Append(-10).Min(), Points.Select(p => p.Air.Temperature).Append(45).Max(), TemperatureMinimum, TemperatureMaximum, false, Texts.DegreeFactor, Texts.DegreeOffset);
        DrawLimitLines(context);

        var names = new List<Rect>();
        context.PushClip(new RectangleGeometry(Plot));
        if (ShowEnthalpy) DrawEnthalpies(context, names);
        for (var humidity = 10; humidity <= 100; humidity += 10)
        {
            var isAir = humidity == 100;
            var part = humidity;
            var curve = Enumerable.Range(0, 121).Select(i => _t.Min + (_t.Max - _t.Min) * i / 120).Select(t => (T: t, W: WaterFor(t, part))).TakeWhile(p => double.IsFinite(p.W)).Select(p => Place(p.T, p.W)).ToArray();
            if (curve.Length < 2) continue;
            DrawPath(context, isAir ? new Pen(Foreground, 2) : new Pen(SeriesBrush(0), humidity % 20 == 0 ? 1 : 0.6), curve);
            if (humidity % 20 != 0) continue;
            // Where the curve leaves the chart.
            var end = Array.FindIndex(curve, p => p.Y < Plot.Top);
            var at = end < 0 ? curve[^1] : curve[end - 1 < 0 ? 0 : end - 1];
            var text = Text($"{humidity} %", SmallSize - 1, SecondaryBrush);
            DrawName(context, names, text, end < 0 ? new Point(Plot.Right - text.Width - 3, at.Y - text.Height - 1) : new Point(at.X - text.Width - 6, Plot.Top + 3));
        }
        DrawWay(context, names);
        context.Pop();
        context.DrawRectangle(null, new Pen(LineBrush, 1), Plot);
        DrawLimitNames(context, names);
        if (_point >= 0 && _point < Points.Count) _pointer = (Points[_point].Air.Temperature, Points[_point].Air.Water);
        if (_pointer is not { } pointer) return;
        var cross = Place(pointer.Temperature, pointer.Water);
        context.DrawLine(new Pen(LineBrush, 1), new Point(cross.X, Plot.Top), new Point(cross.X, Plot.Bottom));
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, cross.Y), new Point(Plot.Right, cross.Y));
        var air = _point >= 0 ? Points[_point].Air : AirAt(pointer.Temperature, pointer.Water);
        DrawTip(context, cross, _point >= 0 ? Points[_point].Name : air is null ? UiTexts.Get("More water than the air can hold") : UiTexts.Get("Air"), air is null ? [(null, UiTexts.Get("Temperature"), Degrees(pointer.Temperature))] :
        [
            (null, UiTexts.Get("Temperature"), Degrees(air.Temperature)), (null, UiTexts.Get("Relative humidity"), Percent(air.Humidity)), (null, UiTexts.Get("Water"), $"{(air.Water * ShownFactor).ToString("0.0", CultureInfo.CurrentCulture)} {ShownUnit}"),
            (null, UiTexts.Get("Dew point"), double.IsNaN(air.DewPoint) ? UiTexts.Get("Below ") + Degrees(-100) : Degrees(air.DewPoint)), (null, UiTexts.Get("Wet bulb"), Degrees(air.WetBulb)), (null, UiTexts.Get("Enthalpy"), Texts.AirEnthalpyText(air.Enthalpy)),
        ]);
    }

    /// <summary>NaN where water nearly boils.</summary>
    private double WaterFor(double temperature, double humidity)
    {
        var vapor = MoistAir.SaturationPressure(temperature) * humidity / 100;
        return temperature is > -100 and < 200 && vapor < Pressure * 0.95 ? 621.945 * vapor / (Pressure - vapor) : double.NaN;
    }

    private MoistAir? AirAt(double temperature, double water)
    {
        try { return MoistAir.FromWater(temperature, Math.Max(water, 0), Pressure); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    private static void DrawName(DrawingContext context, List<Rect> names, FormattedText text, Point at)
    {
        var box = new Rect(at, new Size(text.Width, text.Height));
        if (names.Any(Rect.Inflate(box, 2, 0).IntersectsWith)) return;
        names.Add(box);
        context.DrawText(text, at);
    }

    private void DrawEnthalpies(DrawingContext context, List<Rect> names)
    {
        var pen = new Pen(SeriesBrush(1), 0.75) { DashStyle = new DashStyle([6, 3], 0) };
        double low = 1.006 * _t.Min, high = 1.006 * _t.Max + Axis.Max / 1000 * (2501 + 1.86 * _t.Max);
        double WaterOf(double enthalpy, double t) => 1000 * (enthalpy - 1.006 * t) / (2501 + 1.86 * t);
        var (factor, offset) = (Texts.EnthalpyFactor, Texts.AirOffset);
        (low, high) = (low * factor + offset, high * factor + offset);
        var step = Scale.Step(high - low, Math.Clamp((int)(Plot.Width / 60), 2, 14));
        for (var number = Math.Ceiling(low / step) * step; number < high; number += step)
        {
            var enthalpy = (number - offset) / factor;
            // From the saturation curve, where it is found by halves, down to dry air. The lines are straight to within a pixel.
            double from = _t.Min, dry = enthalpy / 1.006;
            if (WaterOf(enthalpy, from) is var there && !(there < WaterFor(from, 100)))
            {
                var to = dry;
                for (var i = 0; i < 40; i++) { var middle = (from + to) / 2; if (WaterOf(enthalpy, middle) < WaterFor(middle, 100)) to = middle; else from = middle; }
            }
            Point start = Place(from, WaterOf(enthalpy, from)), end = Place(dry, 0);
            context.DrawLine(pen, start, end);
            var text = Text(Scale.Text(number, step), SmallSize - 1, SecondaryBrush);
            var at = new Point(start.X - text.Width - 4, start.Y - text.Height);
            if (Plot.Contains(new Rect(at, new Size(text.Width, text.Height)))) DrawName(context, names, text, at);
        }
    }

    private static void DrawPath(DrawingContext context, Pen pen, Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo(points[1..], true, true);
        }
        context.DrawGeometry(null, pen, geometry);
    }

    private void DrawWay(DrawingContext context, List<Rect> names)
    {
        var places = Points.Select(p => Place(p.Air.Temperature, p.Air.Water)).ToArray();
        if (IsConnected)
            for (var i = 1; i < places.Length; i++)
            {
                var way = places[i] - places[i - 1];
                if (way.Length < 22) { context.DrawLine(new Pen(AccentBrush, 3), places[i - 1], places[i]); continue; }
                way.Normalize();
                Point tip = places[i] - way * 10, back = tip - way * 10;
                var side = new Vector(-way.Y, way.X) * 5;
                context.DrawLine(new Pen(AccentBrush, 3), places[i - 1], back);
                context.DrawGeometry(AccentBrush, null, Polygon(tip, back + side, back - side));
            }
        for (var i = 0; i < places.Length; i++)
        {
            context.DrawEllipse(Background, null, places[i], 9, 9);
            context.DrawEllipse(TipBrush, new Pen(AccentBrush, 2), places[i], 9, 9);
            var number = Text((i + 1).ToString(CultureInfo.CurrentCulture), SmallSize, Foreground, bold: true);
            context.DrawText(number, new Point(places[i].X - number.Width / 2, places[i].Y - number.Height / 2));
            var name = Text(Points[i].Name, SmallSize, Foreground, bold: true);
            // On the side where it hides nothing, right first.
            var spots = new Point[] { new(places[i].X + 13, places[i].Y - name.Height / 2), new(places[i].X - 13 - name.Width, places[i].Y - name.Height / 2), new(places[i].X - name.Width / 2, places[i].Y + 11), new(places[i].X - name.Width / 2, places[i].Y - 11 - name.Height) }
                .Select(p => new Rect(p, new Size(name.Width, name.Height))).Where(Plot.Contains).ToArray();
            if (spots.Length == 0) continue;
            var others = places.Select(p => new Rect(p.X - 10, p.Y - 10, 20, 20)).Concat(names).ToArray();
            var spot = spots.FirstOrDefault(s => !others.Any(s.IntersectsWith) && !Crosses(s), spots[0]);
            context.PushOpacity(0.85);
            context.DrawRectangle(TipBrush, null, Rect.Inflate(spot, 2, 0));
            context.Pop();
            context.DrawText(name, spot.TopLeft);
            names.Add(spot);
        }

        bool Crosses(Rect box) => IsConnected && Enumerable.Range(1, Math.Max(places.Length - 1, 0)).Any(i => Enumerable.Range(0, 41).Any(n => box.Contains(places[i - 1] + (places[i] - places[i - 1]) * (n / 40.0))));
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty) return;
        // A point attracts the pointer.
        for (var i = Points.Count - 1; i >= 0; i--)
            if ((Place(Points[i].Air.Temperature, Points[i].Air.Water) - at).Length <= 10) { Corner(i); return; }
        _point = -1;
        SetPointer((_t.Min + Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1) * (_t.Max - _t.Min), Axis.Min + Math.Clamp((Plot.Bottom - at.Y) / Plot.Height, 0, 1) * (Axis.Max - Axis.Min)));
    }

    private void Corner(int i)
    {
        if (_point == i) return;
        _point = i;
        SetPointer((Points[i].Air.Temperature, Points[i].Air.Water));
    }

    private protected override void MovePointer(int steps)
    {
        if (Points.Count > 0) Corner(_point < 0 ? 0 : (_point + steps + Points.Count) % Points.Count);
    }

    private protected override void ClearPointer()
    {
        _point = -1;
        SetPointer(null);
    }

    private void SetPointer((double, double)? pointer)
    {
        _pointer = pointer;
        InvalidateVisual();
    }
}
