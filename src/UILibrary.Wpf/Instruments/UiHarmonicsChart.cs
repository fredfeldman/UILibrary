using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>The highest share of one harmonic, in percent of the reference.</summary>
public readonly record struct HarmonicLimit(int Order, double Percent);

/// <summary>Works out harmonics.</summary>
public static class Harmonics
{
    /// <summary>
    /// The amplitudes of the first orders, from samples at equal distances. They have to be of whole periods, because half a period more shows up as harmonics that are not there.
    /// </summary>
    /// <param name="samples">At least two for each period of the highest order.</param>
    /// <param name="periods">How many periods of the supply the samples are.</param>
    /// <param name="orders">How many, with the fundamental first.</param>
    public static double[] FromSamples(IReadOnlyList<double> samples, int periods, int orders = 25)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(periods, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(orders, 1);
        if (samples.Count <= 2L * periods * orders) throw new ArgumentException($"{samples.Count} samples of {periods} periods are too few for {orders} orders.", nameof(samples));
        var result = new double[orders];
        for (var order = 1; order <= orders; order++)
        {
            double real = 0, imaginary = 0, turn = 2 * Math.PI * order * periods / samples.Count;
            for (var i = 0; i < samples.Count; i++) { real += samples[i] * Math.Cos(turn * i); imaginary += samples[i] * Math.Sin(turn * i); }
            result[order - 1] = 2 * Math.Sqrt(real * real + imaginary * imaginary) / samples.Count;
        }
        return result;
    }

    /// <summary>The total distortion in percent: all orders from the second on, over the fundamental or another reference. NaN when that is zero.</summary>
    public static double Distortion(IReadOnlyList<double> amplitudes, double reference = double.NaN)
    {
        var over = double.IsFinite(reference) ? reference : amplitudes.Count > 0 ? amplitudes[0] : double.NaN;
        return over > 0 ? Math.Sqrt(amplitudes.Skip(1).Where(double.IsFinite).Sum(a => a * a)) / over * 100 : double.NaN;
    }
}

/// <summary>The harmonics of a current or voltage in percent, against limits that the app sets.</summary>
public class UiHarmonicsChart : UiChart
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiHarmonicsChart), Meta(value));
    public static readonly DependencyProperty AmplitudesProperty = Add<IReadOnlyList<double>?>(nameof(Amplitudes), null);
    public static readonly DependencyProperty ReferenceProperty = Add(nameof(Reference), double.NaN);
    public static readonly DependencyProperty DistortionLimitProperty = Add(nameof(DistortionLimit), double.NaN);
    public static readonly DependencyProperty AmplitudeUnitProperty = Add<string?>(nameof(AmplitudeUnit), "A");

    private int? _pointer;

    static UiHarmonicsChart()
    {
        UnitProperty.OverrideMetadata(typeof(UiHarmonicsChart), Meta("%"));
        FormatProperty.OverrideMetadata(typeof(UiHarmonicsChart), Meta("0.0"));
    }

    public UiHarmonicsChart() => OrderLimits.CollectionChanged += (_, _) => InvalidateVisual();

    /// <summary>The fundamental first, then the second harmonic and so on. NaN has no signal. Set a new list to show new values.</summary>
    public IReadOnlyList<double>? Amplitudes { get => (IReadOnlyList<double>?)GetValue(AmplitudesProperty); set => SetValue(AmplitudesProperty, value); }
    /// <summary>What 100 % is. NaN, the default, takes the fundamental. Some limits are for the highest load current instead.</summary>
    public double Reference { get => (double)GetValue(ReferenceProperty); set => SetValue(ReferenceProperty, value); }
    /// <summary>The highest total distortion in percent. NaN for none.</summary>
    public double DistortionLimit { get => (double)GetValue(DistortionLimitProperty); set => SetValue(DistortionLimitProperty, value); }
    /// <summary>The unit of <see cref="Amplitudes"/>, for the tooltip.</summary>
    public string? AmplitudeUnit { get => (string?)GetValue(AmplitudeUnitProperty); set => SetValue(AmplitudeUnitProperty, value); }
    /// <summary>A mark above the column of each order that has a limit. The library has no limits of its own.</summary>
    public ObservableCollection<HarmonicLimit> OrderLimits { get; } = [];

    protected override Size NaturalSize => new(520, 280);
    private protected override bool IsPointing => _pointer is not null;
    private double Whole => double.IsFinite(Reference) ? Reference : Amplitudes is { Count: > 0 } a ? a[0] : double.NaN;
    /// <summary>The total distortion in percent, or NaN.</summary>
    public double Distortion => Amplitudes is { } a ? Harmonics.Distortion(a, Reference) : double.NaN;
    /// <summary>The orders above their limit.</summary>
    public IReadOnlyList<int> OrdersAboveLimit => [.. OrderLimits.Where(l => ShareOf(l.Order) > l.Percent).Select(l => l.Order).Distinct().Order()];

    /// <summary>In percent, or NaN.</summary>
    internal double ShareOf(int order) => Amplitudes is { } a && order >= 1 && order <= a.Count && Whole > 0 ? a[order - 1] / Whole * 100 : double.NaN;
    private double LimitOf(int order) => OrderLimits.Where(l => l.Order == order).Select(l => l.Percent).DefaultIfEmpty(double.NaN).Last();
    private bool IsTooHigh => Distortion > DistortionLimit;
    /// <summary>The place in the row of columns: the second harmonic is first, as the fundamental is what the rest is measured by.</summary>
    private int Columns => Math.Max((Amplitudes?.Count ?? 0) - 1, 0);

    public override string Description
    {
        get
        {
            if (Columns == 0 || !(Whole > 0)) return UiTexts.Get("No data");
            var above = OrdersAboveLimit;
            return UiTexts.Fill($"Total distortion {ValueText(Distortion)}") + (IsTooHigh ? UiTexts.Fill($", above the limit of {ValueText(DistortionLimit)}") : "")
                + (above.Count > 0 ? UiTexts.Get(". Above their limit: ") + string.Join(", ", above.Select(o => UiTexts.Fill($"order {o}, {ValueText(ShareOf(o))}"))) : OrderLimits.Count > 0 ? UiTexts.Get(". No order above its limit") : "");
        }
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Columns == 0 || !(Whole > 0))
        {
            DrawNothing(context, size, top);
            return;
        }
        var above = OrdersAboveLimit;
        var total = UiTexts.Fill($"Total {ValueText(Distortion)}") + (double.IsFinite(DistortionLimit) ? UiTexts.Fill($", limit {ValueText(DistortionLimit)}") : "") + (above.Count > 0 ? UiTexts.Fill($". {(above.Count == 1 ? UiTexts.Get("One order") : UiTexts.Fill($"{above.Count} orders"))} above the limit") : "");
        DrawState(context, IsTooHigh || above.Count > 0 ? Controls.Tone.Danger : double.IsFinite(DistortionLimit) || OrderLimits.Count > 0 ? Controls.Tone.Success : Controls.Tone.Accent, total, new Point(0, top), size.Width);
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        top += line + 6;
        var shares = Enumerable.Range(2, Columns).Select(o => (Order: o, Share: ShareOf(o), Limit: LimitOf(o))).ToArray();
        var highest = shares.SelectMany(s => new[] { s.Share, s.Limit }).Where(double.IsFinite).DefaultIfEmpty(1).Max();
        if (!DrawAxes(context, new Size(size.Width, Math.Max(size.Height - line - 4, 0)), top, 0, Math.Max(highest, 0.1))) { Plot = Rect.Empty; return; }
        var below = Text(UiTexts.Get("Order"), SmallSize, SecondaryBrush);
        context.DrawText(below, new Point(Plot.Left + (Plot.Width - below.Width) / 2, size.Height - below.Height));
        DrawLimitLines(context);

        var band = Plot.Width / Columns;
        var width = Math.Max(Math.Min(24, band - 2), 1);
        var boxes = new List<Rect>();
        var right = double.NegativeInfinity;
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        foreach (var (order, share, limit) in shares)
        {
            var x = Plot.Left + (order - 1.5) * band;
            if (_pointer == order) context.DrawRectangle(TrackBrush, null, new Rect(x - band / 2, Plot.Top, band, Plot.Height));
            if (double.IsFinite(share) && share > 0)
            {
                var y = Math.Min(Y(share), Plot.Bottom - 1);
                var box = new Rect(x - width / 2, y, width, Math.Max(Plot.Bottom - y, 0));
                context.DrawRectangle(share > limit ? DangerBrush : SeriesBrush(0), null, box);
                boxes.Add(box);
            }
            if (!double.IsFinite(limit)) continue;
            var at = Y(limit);
            context.DrawLine(new Pen(Foreground, 2), new Point(x - Math.Min(width / 2 + 3, band / 2), at), new Point(x + Math.Min(width / 2 + 3, band / 2), at));
            boxes.Add(new Rect(x - width / 2, at - 1, width, 2));
        }
        context.Pop();
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        // The odd orders matter most, so they keep their numbers longest.
        var every = band >= 18 ? 1 : 2;
        foreach (var (order, _, _) in shares.Where(s => every == 1 || s.Order % 2 == 1))
        {
            var text = Text(order.ToString(CultureInfo.CurrentCulture), SmallSize, SecondaryBrush);
            var x = Plot.Left + (order - 1.5) * band - text.Width / 2;
            if (x < right + 4) continue;
            context.DrawText(text, new Point(x, Plot.Bottom + 5));
            right = x + text.Width;
        }
        DrawLimitNames(context, boxes);
        if (_pointer is not { } p || p > Columns + 1) return;
        var rows = new List<(Brush?, string, string)> { (ShareOf(p) > LimitOf(p) ? DangerBrush : SeriesBrush(0), UiTexts.Get("Share"), ValueText(ShareOf(p))) };
        if (double.IsFinite(Amplitudes![p - 1])) rows.Add((null, UiTexts.Get("Amplitude"), $"{Amplitudes[p - 1].ToString("0.###", CultureInfo.CurrentCulture)} {AmplitudeUnit}".Trim()));
        if (double.IsFinite(LimitOf(p))) rows.Add((null, UiTexts.Get("Limit"), ValueText(LimitOf(p))));
        DrawTip(context, new Point(Plot.Left + (p - 1.5) * band, Plot.Top), UiTexts.Fill($"Order {p}"), rows);
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty && Columns > 0) SetPointer(Math.Clamp((int)((at.X - Plot.Left) / Plot.Width * Columns), 0, Columns - 1) + 2);
    }

    private protected override void MovePointer(int steps)
    {
        if (Columns > 0) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 2, Columns + 1) : 2);
    }

    internal int? Pointed => _pointer;
    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? order)
    {
        if (_pointer == order) return;
        _pointer = order;
        InvalidateVisual();
    }
}
