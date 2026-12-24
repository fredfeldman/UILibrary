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
