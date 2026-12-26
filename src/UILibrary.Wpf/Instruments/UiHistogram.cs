using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>How often values come, with the limits that are wanted and how well the process keeps them.</summary>
public class UiHistogram : UiChart
{
    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiHistogram),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiHistogram)d).Work()), isValid);
    public static readonly DependencyProperty ValuesProperty = Add<IReadOnlyList<double>?>(nameof(Values), null);
    public static readonly DependencyProperty LowerWantedProperty = Add(nameof(LowerWanted), double.NaN);
    public static readonly DependencyProperty UpperWantedProperty = Add(nameof(UpperWanted), double.NaN);
    public static readonly DependencyProperty SigmaWithinProperty = Add(nameof(SigmaWithin), double.NaN);
    public static readonly DependencyProperty NeededCpkProperty = Add(nameof(NeededCpk), 1.33);
    public static readonly DependencyProperty ColumnCountProperty = Add(nameof(ColumnCount), 0, v => (int)v is >= 0 and <= 200);
    public static readonly DependencyProperty ShowNormalProperty = Add(nameof(ShowNormal), true);

    private int? _pointer;
    private string _description;

    public UiHistogram() => _description = Description;

    /// <summary>In the order they were measured. NaN is left out. Set a new list to show new values.</summary>
    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    /// <summary>The smallest value that is good. NaN, the default, for none.</summary>
    public double LowerWanted { get => (double)GetValue(LowerWantedProperty); set => SetValue(LowerWantedProperty, value); }
    /// <summary>The largest value that is good. NaN, the default, for none.</summary>
    public double UpperWanted { get => (double)GetValue(UpperWantedProperty); set => SetValue(UpperWantedProperty, value); }
    /// <summary>The standard deviation over a short time, for Cp and Cpk. NaN, the default, takes it from the differences between each value and the next.</summary>
    public double SigmaWithin { get => (double)GetValue(SigmaWithinProperty); set => SetValue(SigmaWithinProperty, value); }
    /// <summary>Warns when Cpk is less. 1.33 to begin with, which is often asked for. NaN for none.</summary>
    public double NeededCpk { get => (double)GetValue(NeededCpkProperty); set => SetValue(NeededCpkProperty, value); }
    /// <summary>About how many columns. 0, the default, takes a number that suits the values. The columns always have round ends.</summary>
    public int ColumnCount { get => (int)GetValue(ColumnCountProperty); set => SetValue(ColumnCountProperty, value); }
    /// <summary>The curve of a normal distribution with the same mean and the same spread, to compare with.</summary>
    public bool ShowNormal { get => (bool)GetValue(ShowNormalProperty); set => SetValue(ShowNormalProperty, value); }

    /// <summary>Null without values, or while the lower limit is not below the upper one.</summary>
    public ProcessCapability? Capability { get; private set; }
    /// <summary>The lower end, the upper end and the count of each column. A value on a border belongs to the upper one.</summary>
    public IReadOnlyList<(double From, double To, int Count)> Columns { get; private set; } = [];

    protected override Size NaturalSize => new(480, 280);
    private protected override bool IsPointing => _pointer is not null;
    internal int? Pointed => _pointer;
    private (double Min, double Max) _x = (0, 1);
    internal double X(double value) => Plot.Left + (value - _x.Min) / (_x.Max - _x.Min) * Plot.Width;

    private void Work()
    {
        double[] all = [.. (Values ?? []).Where(double.IsFinite)];
        // The two limits are set one after the other, so for a moment they may not fit together.
        Capability = all.Length == 0 || UpperWanted <= LowerWanted ? null : new(Values!, LowerWanted, UpperWanted, SigmaWithin);
        Columns = Sort(all, ColumnCount);
        _pointer = null;
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private static (double, double, int)[] Sort(double[] all, int wanted)
    {
        if (all.Length == 0) return [];
        double low = all.Min(), high = all.Max();
        if (!(high > low)) return [(low - 0.5, low + 0.5, all.Length)];
        var width = 0.0;
        if (wanted == 0)
        {
            // Twice the middle half over the third root of the count (Freedman and Diaconis, 1981).
            Array.Sort(all);
            width = 2 * (all[all.Length * 3 / 4] - all[all.Length / 4]) / Math.Cbrt(all.Length);
            wanted = Math.Clamp(width > 0 ? (int)Math.Ceiling((high - low) / width) : (int)Math.Ceiling(Math.Log2(all.Length) + 1), 4, 60);
        }
        var step = Scale.Step(high - low, wanted);
        // The place is found on whole numbers, as 0.1 × 3 is not quite 0.3.
        long Place(double value) => (long)Math.Floor(value / step + 1e-9);
        var first = Place(low);
        var counts = new int[Place(high) - first + 1];
        foreach (var value in all) counts[Place(value) - first]++;
        return [.. counts.Select((count, i) => ((first + i) * step, (first + i + 1) * step, count))];
    }

    private (Tone Tone, string Words) State
    {
        get
        {
            if (UpperWanted <= LowerWanted) return (Tone.Danger, UiTexts.Get("The largest wanted value is not above the smallest"));
            if (Capability is not { Count: >= 2 } c) return (Tone.Neutral, UiTexts.Get("Too few values"));
            string Number(double value) => value.ToString("0.00", CultureInfo.CurrentCulture);
            var words = UiTexts.Fill($"Mean {ValueText(c.Mean)}, standard deviation {c.Sigma.ToString("G3", CultureInfo.CurrentCulture)}, {c.Count} values");
            if (!double.IsFinite(c.Cpk)) return (Tone.Accent, words);
            words = (double.IsFinite(c.Cp) ? $"Cp {Number(c.Cp)}, " : "") + $"Cpk {Number(c.Cpk)}, " + UiTexts.Fill($"{(c.OutsideShare * 100).ToString("0.##", CultureInfo.CurrentCulture)} % not good") + ". " + words;
            return (c.OutsideShare > 0 && c.Cpk < 1 ? Tone.Danger : c.OutsideShare > 0 || c.Cpk < NeededCpk ? Tone.Warning : Tone.Success, words);
        }
    }

    public override string Description => Columns.Count == 0 ? UiTexts.Get("No data") : State.Words;

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Columns.Count == 0)
        {
            DrawNothing(context, size, top);
            return;
        }
        var (tone, words) = State;
        DrawState(context, tone, words, new Point(0, top), size.Width);
        top += Text("0", SmallSize, SecondaryBrush).Height + 6;
        double width = Columns[0].To - Columns[0].From, count = Columns.Sum(c => c.Count);
        var isNormal = ShowNormal && Capability is { Count: >= 2, Sigma: > 0 };
        double Normal(double x) => count * width / (Capability!.Sigma * Math.Sqrt(2 * Math.PI)) * Math.Exp(-Math.Pow((x - Capability.Mean) / Capability.Sigma, 2) / 2);
        if (!DrawAxes(context, size, top, 0, Math.Max(Columns.Max(c => c.Count), isNormal ? Normal(Capability!.Mean) : 0))) { Plot = Rect.Empty; return; }
        var wanted = new[] { LowerWanted, UpperWanted }.Where(double.IsFinite).ToArray();
        double low = wanted.Append(Columns[0].From).Min(), high = wanted.Append(Columns[^1].To).Max();
        var gap = (high - low) * 0.03;
        if (wanted.Length > 0) (low, high) = (low - gap, high + gap);
        _x = DrawXAxis(context, size, low, high, low, high, false);

        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        for (var i = 0; i < Columns.Count; i++)
        {
            var (from, to, number) = Columns[i];
            if (_pointer == i) context.DrawRectangle(TrackBrush, null, new Rect(new Point(X(from), Plot.Top), new Point(X(to), Plot.Bottom)));
            if (number == 0) continue;
            var box = new Rect(new Point(X(from) + 0.75, Y(number)), new Point(Math.Max(X(to) - 0.75, X(from) + 1), Plot.Bottom));
            context.DrawRectangle(to <= LowerWanted || from >= UpperWanted ? DangerBrush : SeriesBrush(0), null, box);
            boxes.Add(box);
        }
        if (isNormal)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                Point At(int i) { var x = _x.Min + (_x.Max - _x.Min) * i / 120; return new(X(x), Y(Normal(x))); }
                g.BeginFigure(At(0), false, false);
                g.PolyLineTo([.. Enumerable.Range(1, 120).Select(At)], true, true);
            }
            context.DrawGeometry(null, new Pen(SeriesBrush(1), 2), geometry);
        }
        context.Pop();
        foreach (var (value, name) in new[] { (LowerWanted, UiTexts.Get("Smallest")), (UpperWanted, UiTexts.Get("Largest")) })
        {
            if (!double.IsFinite(value)) continue;
            var x = Math.Round(X(value)) + 0.5;
            context.DrawLine(new Pen(Foreground, 2) { DashStyle = new DashStyle([4, 2.5], 0), DashCap = PenLineCap.Flat }, new Point(x, Plot.Top), new Point(x, Plot.Bottom));
            var text = Text($"{name} {value.ToString("G6", CultureInfo.CurrentCulture)}", SmallSize, Foreground, bold: true, maxWidth: Plot.Width);
            var isRight = double.Equals(value, LowerWanted) ? x + 5 + text.Width <= Plot.Right : x - 5 - text.Width < Plot.Left;
            var place = new Point(isRight ? x + 5 : x - 5 - text.Width, Plot.Top + 2);
            // Over the data, on a ground of its own.
            if (TipBrush is { } ground) context.DrawRectangle(ground, null, new Rect(place.X - 2, place.Y, text.Width + 4, text.Height));
            context.DrawText(text, place);
        }
        if (_pointer is not { } p || p >= Columns.Count) return;
        var column = Columns[p];
        string Ends(double value) => Scale.Text(value, width);
        DrawTip(context, new Point(X((column.From + column.To) / 2), Plot.Top), UiTexts.Fill($"{Ends(column.From)} to {Ends(column.To)} {Unit}").TrimEnd(),
            [(SeriesBrush(0), UiTexts.Get("Values"), column.Count.ToString("N0", CultureInfo.CurrentCulture)), (null, UiTexts.Get("Share"), $"{(column.Count / count * 100).ToString("0.#", CultureInfo.CurrentCulture)} %")]);
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty || Columns.Count == 0) return;
        var value = _x.Min + (at.X - Plot.Left) / Plot.Width * (_x.Max - _x.Min);
        SetPointer(Math.Clamp((int)Math.Floor((value - Columns[0].From) / (Columns[0].To - Columns[0].From)), 0, Columns.Count - 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (Columns.Count > 0) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 0, Columns.Count - 1) : 0);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? column)
    {
        if (_pointer == column) return;
        _pointer = column;
        InvalidateVisual();
    }
}
