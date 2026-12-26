using System.Globalization;
using System.Windows;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// When a breaker, fuse or relay trips: points of current in amperes and time in seconds, from its data sheet. Most have a band, from the earliest to the latest time.
/// Between two points a curve is straight on logarithmic scales.
/// </summary>
public sealed class TripCurve
{
    /// <param name="name">Such as "Q1, 16 A".</param>
    /// <param name="earliest">The curve before which it does not trip. The currents do not go down, but two times may have the same current.</param>
    /// <param name="latest">The curve after which it has tripped. Leave it out for a device with one curve.</param>
    public TripCurve(string name, IEnumerable<Point> earliest, IEnumerable<Point>? latest = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Earliest, Latest) = (name, Checked(earliest), latest is null ? [] : Checked(latest));
    }

    /// <summary>For curves given in multiples of the rated current.</summary>
    public static TripCurve FromMultiples(string name, double ratedCurrent, IEnumerable<Point> earliest, IEnumerable<Point>? latest = null)
    {
        if (!double.IsFinite(ratedCurrent) || ratedCurrent <= 0) throw new ArgumentOutOfRangeException(nameof(ratedCurrent), "The rated current is above zero.");
        Point Real(Point p) => new(p.X * ratedCurrent, p.Y);
        return new(name, earliest.Select(Real), latest?.Select(Real));
    }

    public string Name { get; }
    public IReadOnlyList<Point> Earliest { get; }
    /// <summary>Empty for a device with one curve.</summary>
    public IReadOnlyList<Point> Latest { get; }

    private static Point[] Checked(IEnumerable<Point> points)
    {
        var all = points.ToArray();
        if (all.Length < 2) throw new ArgumentException("A curve has at least two points.");
        for (var i = 0; i < all.Length; i++)
        {
            if (!double.IsFinite(all[i].X) || !double.IsFinite(all[i].Y) || all[i].X <= 0 || all[i].Y <= 0) throw new ArgumentException($"Point {i + 1} is not above zero.");
            if (i > 0 && all[i].X < all[i - 1].X) throw new ArgumentException($"The current of point {i + 1} is lower than the one before.");
        }
        return all;
    }

    /// <summary>
    /// The earliest and the latest time to trip at a current that stays the same. Infinite below the first point of the curve, where it is not known to trip,
    /// and NaN above the last one, where the curve says nothing.
    /// </summary>
    public (double Earliest, double Latest) TimesAt(double current)
    {
        var earliest = Time(Earliest, current, false);
        return (earliest, Latest.Count == 0 ? Time(Earliest, current, true) : Time(Latest, current, true));
    }

    private static double Time(IReadOnlyList<Point> curve, double current, bool isLatest)
    {
        if (!(current > 0) || current < curve[0].X) return double.IsNaN(current) ? double.NaN : double.PositiveInfinity;
        if (current > curve[^1].X) return double.NaN;
        double low = double.PositiveInfinity, high = 0;
        void Take(double time) => (low, high) = (Math.Min(low, time), Math.Max(high, time));
        for (var i = 1; i < curve.Count; i++)
        {
            var (from, to) = (curve[i - 1], curve[i]);
            if (current < from.X || current > to.X) continue;
            if (from.X == to.X) { Take(from.Y); Take(to.Y); }
            else Take(Scale.Between(from.Y, to.Y, Math.Log(current / from.X) / Math.Log(to.X / from.X), true));
        }
        return isLatest ? high : low;
    }

    /// <summary>The times at a current in words, such as "4 s to 12 s".</summary>
    public string TextAt(double current)
    {
        var (earliest, latest) = TimesAt(current);
        if (double.IsPositiveInfinity(earliest) && !double.IsFinite(latest)) return UiTexts.Fill($"Not within {TimeText(Earliest[0].Y)}");
        if (double.IsNaN(earliest)) return double.IsFinite(latest) ? UiTexts.Fill($"Within {TimeText(latest)}") : UiTexts.Get("Not in the curve");
        if (!double.IsFinite(latest)) return UiTexts.Fill($"Not before {TimeText(earliest)}");
        if (double.IsPositiveInfinity(earliest)) return UiTexts.Fill($"Within {TimeText(latest)}");
        var (from, to) = (TimeText(earliest), TimeText(latest));
        return from == to ? from : UiTexts.Fill($"{from} to {to}");
    }

    internal static string TimeText(double seconds)
    {
        var (value, unit) = seconds < 120 ? (seconds, "s") : seconds < 7200 ? (seconds / 60, "min") : (seconds / 3600, "h");
        return $"{value.ToString(value < 0.1 ? "0.####" : value < 1 ? "0.###" : value < 10 ? "0.##" : "0.#", CultureInfo.CurrentCulture)} {unit}";
    }
}

/// <summary>A current that lasts until a time after the start, in seconds. The last one of a load may be infinite.</summary>
public readonly record struct LoadStep(double Current, double Until);

/// <summary>The current of a load from the moment it is switched on, such as a motor that starts.</summary>
public sealed class LoadCurve
{
    public LoadCurve(string name, params IEnumerable<LoadStep> steps)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var all = steps.ToArray();
        if (all.Length == 0) throw new ArgumentException("A load has at least one step.");
        var before = 0.0;
        foreach (var step in all)
        {
            if (!double.IsFinite(step.Current) || step.Current <= 0) throw new ArgumentException("The current of each step is above zero.");
            if (!(step.Until > before)) throw new ArgumentException("Each step ends after the one before.");
            before = step.Until;
        }
        (Name, Steps) = (name, all);
    }

    /// <summary>A motor on the mains: its starting current until it runs, then the rated current. Its first peak is not in it: add a step of its own for that.</summary>
    public static LoadCurve Motor(string name, double ratedCurrent, double startingCurrent, double startSeconds) =>
        new(name, new LoadStep(startingCurrent, startSeconds), new LoadStep(ratedCurrent, double.PositiveInfinity));

    public string Name { get; }
    public IReadOnlyList<LoadStep> Steps { get; }
}
