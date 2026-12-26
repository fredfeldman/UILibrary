using System.Globalization;

namespace UILibrary.Wpf.Instruments;

/// <summary>Round tick values.</summary>
internal static class Scale
{
    public static double Step(double span, int count)
    {
        if (!(span > 0) || double.IsInfinity(span)) return 1;
        var raw = span / Math.Max(count, 1);
        var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var lead = raw / power;
        return power * (lead <= 1.0001 ? 1 : lead <= 2.0001 ? 2 : lead <= 5.0001 ? 5 : 10);
    }

    public static IReadOnlyList<double> Ticks(double min, double max, int count)
    {
        if (!(max > min) || !double.IsFinite(max - min)) return [];
        var step = Step(max - min, count);
        var ticks = new List<double>();
        for (var i = Math.Ceiling(min / step - 1e-9); i * step <= max + step * 1e-9 && ticks.Count < 200; i++) ticks.Add(i * step + 0.0);
        return ticks;
    }

    // ---- Scales on which equal distances are equal factors ----

    /// <summary>The place on the scale, 0 at its start and 1 at its end.</summary>
    public static double Part(double value, double min, double max, bool isLog) => isLog ? Math.Log(value / min) / Math.Log(max / min) : (value - min) / (max - min);

    /// <summary>The value between two others, on a straight line on the screen.</summary>
    public static double Between(double from, double to, double part, bool isLog) => isLog && from > 0 && to > 0 ? from * Math.Pow(to / from, part) : from + (to - from) * part;

    /// <summary>1 to 9 of each power of ten. Those that <paramref name="count"/> has room for get a number.</summary>
    public static IReadOnlyList<(double Value, bool HasText)> LogTicks(double min, double max, int count)
    {
        if (!(min > 0) || !(max > min) || double.IsInfinity(max)) return [];
        int first = (int)Math.Floor(Math.Log10(min) + 1e-9), last = (int)Math.Ceiling(Math.Log10(max) - 1e-9);
        double low = min * (1 - 1e-9), high = max * (1 + 1e-9);
        var decades = Math.Log10(max / min);
        var every = Math.Max((int)Math.Ceiling(decades / Math.Max(count, 1)), 1);
        var leads = decades * 9 <= count ? 9 : decades * 2 <= count ? 3 : 1;
        var ticks = new List<(double Value, bool HasText)>();
        for (var power = first; power <= last && ticks.Count < 2000; power++)
            for (var lead = 1; lead <= 9; lead++)
                if (Math.Pow(10, power) * lead is var value && value >= low && value <= high && (every == 1 || lead == 1))
                    ticks.Add((value, lead == 1 ? (power - first) % every == 0 : leads == 9 || leads == 3 && lead is 2 or 5));
        if (ticks.Count(t => t.HasText) >= 2) return ticks;
        if (ticks.Count >= 2) return [.. ticks.Select(t => (t.Value, true))];
        return [.. Ticks(min, max, count).Select(t => (t, true))]; // less than two round numbers in it
    }

    public static string LogText(double value) => Math.Abs(value) >= 10000 ? (value / 1000).ToString("#,0.###", CultureInfo.CurrentCulture) + "K" : value.ToString("0.#########", CultureInfo.CurrentCulture);

    /// <summary>Widens the values to 1, 2 or 5 of a power of ten.</summary>
    public static (double Min, double Max) RoundLog(double min, double max)
    {
        if (!(max > min)) (min, max) = (min / 2, max * 2);
        double Lead(double value, bool isUp)
        {
            var power = Math.Pow(10, Math.Floor(Math.Log10(value) + 1e-9));
            var lead = value / power;
            return power * (isUp ? lead <= 1.0001 ? 1 : lead <= 2.0001 ? 2 : lead <= 5.0001 ? 5 : 10 : lead >= 4.9999 ? 5 : lead >= 1.9999 ? 2 : 1);
        }
        return (Lead(min, false), Lead(max, true));
    }

    /// <summary>Tick text with just the decimals the step needs.</summary>
    public static string Text(double value, double step)
    {
        var decimals = Math.Clamp((int)Math.Ceiling(-Math.Log10(step) - 1e-9), 0, 10);
        if (Math.Abs(value) < step * 1e-6) value = 0;
        return Math.Abs(value) >= 10000 && step >= 100
            ? (value / 1000).ToString("#,0.#", CultureInfo.CurrentCulture) + "K"
            : value.ToString("N" + decimals, CultureInfo.CurrentCulture);
    }

    /// <summary>Widens the values to round ends.</summary>
    public static (double Min, double Max) Round(double min, double max, int count)
    {
        if (!(max > min)) { var pad = Math.Max(Math.Abs(min) * 0.05, 0.5); (min, max) = (min - pad, max + pad); }
        var step = Step(max - min, count);
        return (Math.Floor(min / step + 1e-9) * step, Math.Ceiling(max / step - 1e-9) * step);
    }
}
