using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>The pressure-enthalpy diagram of a refrigerant, with a refrigeration cycle on it. Pressures are absolute.</summary>
public class UiPressureEnthalpyDiagram : UiChart
{
    public static readonly DependencyProperty RefrigerantProperty = DependencyProperty.Register(nameof(Refrigerant), typeof(Refrigerant), typeof(UiPressureEnthalpyDiagram), Meta(null));
    public static readonly DependencyProperty CycleProperty = DependencyProperty.Register(nameof(Cycle), typeof(RefrigerationCycle), typeof(UiPressureEnthalpyDiagram), Meta(null));
    public static readonly DependencyProperty ShowEntropyProperty = DependencyProperty.Register(nameof(ShowEntropy), typeof(bool), typeof(UiPressureEnthalpyDiagram), Meta(true));
    public static readonly DependencyProperty EnthalpyMinimumProperty = DependencyProperty.Register(nameof(EnthalpyMinimum), typeof(double), typeof(UiPressureEnthalpyDiagram), Meta(double.NaN));
    public static readonly DependencyProperty EnthalpyMaximumProperty = DependencyProperty.Register(nameof(EnthalpyMaximum), typeof(double), typeof(UiPressureEnthalpyDiagram), Meta(double.NaN));

    public static readonly DependencyProperty UnitsProperty = DependencyProperty.Register(nameof(Units), typeof(ChartUnits), typeof(UiPressureEnthalpyDiagram), Meta(ChartUnits.Metric));

    private (double Min, double Max) _h = (0, 1);
    private (double Enthalpy, double Pressure, string? Name)? _pointer;
    private int _corner = -1;

    /// <summary>Its name in XAML, such as "R744". Null takes that of the cycle.</summary>
    public Refrigerant? Refrigerant { get => (Refrigerant?)GetValue(RefrigerantProperty); set => SetValue(RefrigerantProperty, value); }
    /// <summary>Drawn when it is valid and of the same refrigerant.</summary>
    public RefrigerationCycle? Cycle { get => (RefrigerationCycle?)GetValue(CycleProperty); set => SetValue(CycleProperty, value); }
    /// <summary>The lines of equal entropy, along which a compression without losses goes.</summary>
    public bool ShowEntropy { get => (bool)GetValue(ShowEntropyProperty); set => SetValue(ShowEntropyProperty, value); }
    /// <summary>Left end of the axis. NaN, the default, fits it. The ends of the pressure are <see cref="UiChart.Minimum"/> and <see cref="UiChart.Maximum"/>.</summary>
    public double EnthalpyMinimum { get => (double)GetValue(EnthalpyMinimumProperty); set => SetValue(EnthalpyMinimumProperty, value); }
    public double EnthalpyMaximum { get => (double)GetValue(EnthalpyMaximumProperty); set => SetValue(EnthalpyMaximumProperty, value); }

    /// <summary>What the chart shows. The values, and the ends of the axes, are in bar and kJ/kg all the same.</summary>
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }
    private UnitTexts Texts => UnitTexts.Of(Units);

    private Refrigerant? Shown => Refrigerant ?? Cycle?.Refrigerant;
    private RefrigerationCycle? ShownCycle => Cycle is { IsValid: true } cycle && cycle.Refrigerant == Shown ? cycle : null;
    protected override Size NaturalSize => new(640, 420);
    private protected override bool IsPointing => _pointer is not null;

    public override string Description => Shown is not { } refrigerant ? UiTexts.Get("No refrigerant") : ShownCycle is not { } cycle ? UiTexts.Fill($"{refrigerant.Name}, no cycle")
        : UiTexts.Fill($"{refrigerant.Name}, {Texts.PressureText(cycle.Points[0].Pressure)} to {Texts.PressureText(cycle.Points[1].Pressure)}, superheat {Texts.DifferenceText(cycle.Superheat)}, ") + (double.IsFinite(cycle.Subcooling) ? UiTexts.Fill($"subcooling {Texts.DifferenceText(cycle.Subcooling)}, ") : "") + UiTexts.Fill($"COP {Number(cycle.Cop)}");

    private static string Number(double value) => value.ToString("0.0", CultureInfo.CurrentCulture);

    internal double XOf(double enthalpy) => Plot.Left + (enthalpy - _h.Min) / (_h.Max - _h.Min) * Plot.Width;
    /// <summary>Equal distances are equal factors, so that low and high pressures both show.</summary>
    internal double YOf(double pressure) => Plot.Bottom - Math.Log(pressure / Axis.Min) / Math.Log(Axis.Max / Axis.Min) * Plot.Height;
    private Point Place(double enthalpy, double pressure) => new(XOf(enthalpy), YOf(pressure));

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var title = Text(string.IsNullOrEmpty(Label) ? Shown?.Name ?? "" : Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(title, default);
        if (Shown is not { } refrigerant)
        {
            var empty = Text(UiTexts.Get("No refrigerant"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height - empty.Height) / 2));
            return;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var top = title.Height + line + 6;
        var left = Text(Units == ChartUnits.Metric ? "0.05" : "1000", SmallSize, SecondaryBrush).Width + 10;
        if (size.Width - left - 8 < 40 || size.Height - top - 2 * line - 12 < 30) return;
        Plot = new Rect(left, top, size.Width - left - 8, size.Height - top - 2 * line - 12);
        SetAxes(refrigerant);
        var unit = Text(Units == ChartUnits.Metric ? UiTexts.Get("Pressure, bar absolute") : UiTexts.Get("Pressure, psia"), SmallSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(unit, new Point(0, title.Height));
        if (size.Width > unit.Width + 220)
        {
            context.PushTransform(new TranslateTransform(unit.Width + 24, title.Height));
            DrawLegend(context, size, 0, ShowEntropy ? [(UiTexts.Get("Temperature"), SeriesBrush(1)), (UiTexts.Get("Entropy"), SeriesBrush(2))] : [(UiTexts.Get("Temperature"), SeriesBrush(1))]);
            context.Pop();
        }
        var below = Text(UiTexts.Fill($"Enthalpy, {Texts.Enthalpy}"), SmallSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(below, new Point(Plot.Left + Math.Max((Plot.Width - below.Width) / 2, 0), size.Height - below.Height));
        DrawGrid(context, size);

        context.PushClip(new RectangleGeometry(Plot));
        DrawRefrigerant(context, refrigerant);
        if (ShownCycle is { } cycle) DrawCycle(context, cycle);
        context.Pop();
        // A corner goes along when the cycle changes, and away when there is none anymore.
        if (_corner >= 0)
        {
            if (ShownCycle?.Points[_corner] is { } corner) _pointer = (corner.Enthalpy, corner.Pressure, $"{_corner + 1}  {corner.Name}");
            else (_corner, _pointer) = (-1, null);
        }
        if (_pointer is { } pointer) DrawPointer(context, refrigerant, pointer.Enthalpy, pointer.Pressure, pointer.Name);
    }

    private void SetAxes(Refrigerant refrigerant)
    {
        var (min, max) = (double.IsFinite(Minimum) && Minimum > 0 ? Minimum : refrigerant.LowestPressure, double.IsFinite(Maximum) && Maximum > 0 ? Maximum : refrigerant.HighestPressure);
        Axis = max > min * 1.01 ? (min, max) : (min, min * 10);
        double low = refrigerant.Levels[0].Liquid, high = refrigerant.Levels.Max(l => l.Vapor);
        (low, high) = (low - (high - low) * 0.08, high + (high - low) * 0.45);
        foreach (var point in ShownCycle?.Points ?? []) (low, high) = (Math.Min(low, point.Enthalpy - 10), Math.Max(high, point.Enthalpy + 20));
        if (double.IsFinite(EnthalpyMinimum)) low = EnthalpyMinimum;
        if (double.IsFinite(EnthalpyMaximum)) high = EnthalpyMaximum;
        _h = high > low ? (low, high) : (low, low + 100);
    }

    private void DrawGrid(DrawingContext context, Size size)
    {
        var pen = new Pen(TrackBrush, 1);
        var above = double.PositiveInfinity;
        for (var power = Math.Floor(Math.Log10(Axis.Min * Texts.PressureFactor)); power <= Math.Log10(Axis.Max * Texts.PressureFactor); power++)
            foreach (var number in new[] { 1, 2, 5 }.Select(n => n * Math.Pow(10, power)).Where(p => p >= Axis.Min * Texts.PressureFactor && p <= Axis.Max * Texts.PressureFactor))
            {
                var y = Math.Round(YOf(number / Texts.PressureFactor)) + 0.5;
                context.DrawLine(pen, new Point(Plot.Left, y), new Point(Plot.Right, y));
                var text = Text(number.ToString("0.###", CultureInfo.CurrentCulture), SmallSize, SecondaryBrush);
                if (y + text.Height / 2 > above) continue;
                context.DrawText(text, new Point(Plot.Left - 6 - text.Width, y - text.Height / 2));
                above = y - text.Height / 2;
            }
        var count = Math.Clamp((int)(Plot.Width / 80), 2, 12);
        var factor = Texts.EnthalpyFactor;
        var step = Scale.Step((_h.Max - _h.Min) * factor, count);
        foreach (var enthalpy in Scale.Ticks(_h.Min * factor, _h.Max * factor, count))
        {
            var x = Math.Round(XOf(enthalpy / factor)) + 0.5;
            context.DrawLine(pen, new Point(x, Plot.Top), new Point(x, Plot.Bottom));
            var text = Text(Scale.Text(enthalpy, step), SmallSize, SecondaryBrush);
            context.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0)), Plot.Bottom + 5));
        }
        context.DrawRectangle(null, new Pen(LineBrush, 1), Plot);
    }

    private void DrawRefrigerant(DrawingContext context, Refrigerant refrigerant)
    {
        var dome = refrigerant.Levels.Where(l => l.Pressure <= refrigerant.CriticalPressure * 1.0001).ToList();
        for (var part = 1; part < 10; part++)
        {
            context.PushOpacity(0.45);
            context.DrawGeometry(null, new Pen(LineBrush, 0.75), Curve(dome.Select(l => Place(l.Liquid + (l.Vapor - l.Liquid) * part / 10, l.Pressure))));
            context.Pop();
        }
        if (ShowEntropy)
        {
            double low = dome.Min(l => l.VaporS[0]), high = refrigerant.Levels[0].VaporS[^1], step = Scale.Step(high - low, 10);
            var pen = new Pen(SeriesBrush(2), 0.75) { DashStyle = new DashStyle([6, 3], 0) };
            for (var entropy = Math.Ceiling(low / step) * step; entropy < high; entropy += step)
                context.DrawGeometry(null, pen, Curve(refrigerant.Levels.Where(l => entropy >= l.VaporS[0]).Select(l => (Enthalpy: l.Find(entropy, true, true), l.Pressure)).Where(p => double.IsFinite(p.Enthalpy)).Select(p => Place(p.Enthalpy, p.Pressure))));
        }

        var names = new List<Rect>();
        for (var degrees = Texts.IsothermFrom; degrees <= Texts.IsothermTo; degrees += Texts.IsothermStep)
        {
            var temperature = Texts.Celsius(degrees);
            var points = Isotherm(refrigerant, temperature).Select(p => Place(p.Enthalpy, p.Pressure)).ToList();
            if (points.Count < 2) continue;
            context.DrawGeometry(null, new Pen(SeriesBrush(1), 1), Curve(points));
            var text = Text($"{degrees} {Texts.Degree}", SmallSize - 1, SecondaryBrush);
            // Left of the dome, and for the vapor at the bottom.
            if (refrigerant.BubblePressure(temperature) is var pressure && double.IsFinite(pressure)) Name(new Point(XOf(refrigerant.At(pressure)!.Liquid) - text.Width - 5, YOf(pressure) - text.Height / 2));
            if (refrigerant.At(Axis.Min) is { } bottom && bottom.Find(temperature, false, true) is var enthalpy && double.IsFinite(enthalpy)) Name(new Point(XOf(enthalpy) + 3, Plot.Bottom - text.Height - 2));

            void Name(Point at)
            {
                var box = new Rect(at, new Size(text.Width, text.Height));
                if (!Plot.Contains(box) || names.Any(n => n.IntersectsWith(Rect.Inflate(box, 3, 0)))) return;
                names.Add(box);
                context.DrawRectangle(Background, null, box);
                context.DrawText(text, at);
            }
        }
        context.DrawGeometry(null, new Pen(Foreground, 2) { LineJoin = PenLineJoin.Round }, Curve(dome.Select(l => Place(l.Liquid, l.Pressure)).Concat(dome.AsEnumerable().Reverse().Select(l => Place(l.Vapor, l.Pressure)))));
        context.DrawEllipse(Foreground, null, Place(dome[^1].Liquid, dome[^1].Pressure), 3, 3);
    }

    /// <summary>From the vapor at the bottom, across the dome, up through the liquid.</summary>
    internal static IEnumerable<(double Enthalpy, double Pressure)> Isotherm(Refrigerant refrigerant, double temperature)
    {
        double dew = refrigerant.DewPressure(temperature), bubble = refrigerant.BubblePressure(temperature);
        var isBelow = double.IsFinite(dew) && double.IsFinite(bubble);
        foreach (var level in refrigerant.Levels.Where(l => !isBelow || l.Pressure < dew))
            if (level.Find(temperature, false, temperature >= level.VaporT[0]) is var h && double.IsFinite(h)) yield return (h, level.Pressure);
        if (!isBelow) yield break;
        yield return (refrigerant.At(dew)!.Vapor, dew);
        yield return (refrigerant.At(bubble)!.Liquid, bubble);
        foreach (var level in refrigerant.Levels.Where(l => l.Pressure > bubble))
            if (level.Find(temperature, false, false) is var h && double.IsFinite(h)) yield return (h, level.Pressure);
    }

    private static StreamGeometry Curve(IEnumerable<Point> points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var isOpen = false;
            foreach (var point in points)
            {
                var at = new Point(Math.Clamp(point.X, -1e5, 1e5), Math.Clamp(point.Y, -1e5, 1e5));
                if (isOpen) g.LineTo(at, true, true); else g.BeginFigure(at, false, false);
                isOpen = true;
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private void DrawCycle(DrawingContext context, RefrigerationCycle cycle)
    {
        var places = cycle.Points.Select(p => Place(p.Enthalpy, p.Pressure)).ToArray();
        context.DrawGeometry(null, new Pen(AccentBrush, 3) { LineJoin = PenLineJoin.Round }, Polygon(places));
        for (var i = 0; i < places.Length; i++)
        {
            context.DrawEllipse(Background, new Pen(AccentBrush, 2), places[i], 9, 9);
            var number = Text((i + 1).ToString(CultureInfo.CurrentCulture), SmallSize, Foreground, bold: true);
            context.DrawText(number, new Point(places[i].X - number.Width / 2, places[i].Y - number.Height / 2));
        }
    }

    private void DrawPointer(DrawingContext context, Refrigerant refrigerant, double enthalpy, double pressure, string? name)
    {
        var at = Place(enthalpy, pressure);
        context.DrawLine(new Pen(LineBrush, 1), new Point(at.X, Plot.Top), new Point(at.X, Plot.Bottom));
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, at.Y), new Point(Plot.Right, at.Y));
        var rows = new List<(Brush?, string, string)> { (null, UiTexts.Get("Pressure"), Texts.PressureText(pressure)), (null, UiTexts.Get("Enthalpy"), Texts.EnthalpyText(enthalpy)) };
        var temperature = refrigerant.Temperature(pressure, enthalpy);
        rows.Add((null, UiTexts.Get("Temperature"), double.IsFinite(temperature) ? Texts.DegreeText(temperature) : UiTexts.Get("Not in the table")));
        if (double.IsFinite(temperature))
        {
            rows.Add((null, UiTexts.Get("Entropy"), Texts.EntropyText(refrigerant.Entropy(pressure, enthalpy))));
            if (refrigerant.Quality(pressure, enthalpy) is var quality && double.IsFinite(quality)) rows.Add((null, UiTexts.Get("Vapor"), quality.ToString("P0", CultureInfo.CurrentCulture)));
            else if (pressure > refrigerant.CriticalPressure) name ??= UiTexts.Get("Above the critical pressure");
            else if (refrigerant.At(pressure) is { } level && enthalpy > level.Vapor) rows.Add((null, UiTexts.Get("Superheat"), Texts.DifferenceText(temperature - level.VaporT[0])));
            else if (refrigerant.At(pressure) is { } cold) rows.Add((null, UiTexts.Get("Subcooling"), Texts.DifferenceText(cold.LiquidT[0] - temperature)));
        }
        DrawTip(context, at, name ?? refrigerant.Name, rows);
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty || Shown is null) return;
        // A corner of the cycle attracts the pointer.
        var points = ShownCycle?.Points ?? [];
        for (var i = 0; i < points.Count; i++)
            if ((Place(points[i].Enthalpy, points[i].Pressure) - at).Length <= 10) { Corner(i); return; }
        _corner = -1;
        at = new Point(Math.Clamp(at.X, Plot.Left, Plot.Right), Math.Clamp(at.Y, Plot.Top, Plot.Bottom));
        SetPointer((_h.Min + (at.X - Plot.Left) / Plot.Width * (_h.Max - _h.Min), Axis.Min * Math.Pow(Axis.Max / Axis.Min, (Plot.Bottom - at.Y) / Plot.Height), null));
    }

    private void Corner(int i)
    {
        _corner = i;
        var point = ShownCycle!.Points[i];
        SetPointer((point.Enthalpy, point.Pressure, $"{i + 1}  {point.Name}"));
    }

    private protected override void MovePointer(int steps)
    {
        if (!Plot.IsEmpty && ShownCycle is { } cycle) Corner(_corner < 0 ? 0 : (_corner + steps + cycle.Points.Count) % cycle.Points.Count);
    }

    private protected override void ClearPointer()
    {
        _corner = -1;
        SetPointer(null);
    }

    private void SetPointer((double, double, string?)? pointer)
    {
        if (_pointer == pointer) return;
        _pointer = pointer;
        InvalidateVisual();
    }
}
