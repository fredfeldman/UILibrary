namespace UILibrary.Wpf.Instruments;

/// <summary>
/// The middle of a steady process, and how much its points move by chance. The limits are three sigma from the middle. They come from the process itself, and have nothing to do with what the customer wants.
/// </summary>
/// <param name="Center">The mean.</param>
/// <param name="Sigma">The standard deviation of the points on the chart. For means of groups it is smaller than that of the single values.</param>
public sealed record ControlLimits(double Center, double Sigma)
{
    // How much larger the mean range of n values is than their standard deviation: d2, for values with a normal distribution.
    private static readonly double[] RangeFactors = [0, 0, 1.128, 1.693, 2.059, 2.326, 2.534, 2.704, 2.847, 2.970, 3.078];

    public double Upper => Center + 3 * Sigma;
    public double Lower => Center - 3 * Sigma;
    public bool IsValid => double.IsFinite(Center) && double.IsFinite(Sigma) && Sigma >= 0;

    /// <summary>
    /// For a chart of single values, from the mean difference between each value and the next. So a slow drift does not make the limits wide. Null for less than two values. Take at least 20, from a time when all was well.
    /// </summary>
    public static ControlLimits? FromValues(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var all = values.ToList();
        var ranges = all.Zip(all.Skip(1), (a, b) => Math.Abs(b - a)).Where(double.IsFinite).ToList();
        var known = all.Where(double.IsFinite).ToList();
        return ranges.Count == 0 ? null : new(known.Average(), ranges.Average() / RangeFactors[2]);
    }

    /// <summary>For a chart of the means of groups of 2 to 10 values that were taken together, from the mean range within the groups. All groups have the same size.</summary>
    public static ControlLimits? FromGroups(IEnumerable<IReadOnlyList<double>> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var all = groups.ToList();
        if (all.Count == 0) return null;
        var size = all[0].Count;
        if (size is < 2 or > 10 || all.Any(g => g.Count != size)) throw new ArgumentException("The groups have the same size, from 2 to 10 values.", nameof(groups));
        var known = all.Where(g => g.All(double.IsFinite)).ToList();
        return known.Count == 0 ? null : new(known.Average(g => g.Average()), known.Average(g => g.Max() - g.Min()) / RangeFactors[size] / Math.Sqrt(size));
    }
}

/// <summary>
/// Signs that a process is not steady, after L. S. Nelson, "The Shewhart Control Chart: Tests for Special Causes", Journal of Quality Technology 16, 1984. The more of them are used, the more often one of them comes by chance.
/// </summary>
[Flags]
public enum ControlRules
{
    None = 0,
    /// <summary>One point outside the limits.</summary>
    Outside = 1,
    /// <summary>Nine points in a row on one side of the middle.</summary>
    OneSide = 2,
    /// <summary>Six points in a row, each higher than the last, or each lower.</summary>
    Trend = 4,
    /// <summary>Fourteen points in a row that go up and down in turn.</summary>
    UpAndDown = 8,
    /// <summary>Two of three points in a row more than two sigma from the middle, on the same side.</summary>
    TwoOfThree = 16,
    /// <summary>Four of five points in a row more than one sigma from the middle, on the same side.</summary>
    FourOfFive = 32,
    /// <summary>Fifteen points in a row within one sigma. The limits may be too wide.</summary>
    TooQuiet = 64,
    /// <summary>Eight points in a row, none of them within one sigma, on either side.</summary>
    NoneInside = 128,
    /// <summary>The first three. Few false signs, and they find most changes.</summary>
    Usual = Outside | OneSide | Trend,
    All = 255,
}

/// <summary>A sign in the points: the rule, and the first and the last point that belong to it.</summary>
public readonly record struct ControlSignal(ControlRules Rule, int First, int Last);

/// <summary>Looks for signs.</summary>
public static class ControlCheck
{
    /// <summary>Each place where a rule is met. A run that goes on is one sign. NaN ends a run.</summary>
    public static IReadOnlyList<ControlSignal> Find(IReadOnlyList<double> values, ControlLimits limits, ControlRules rules = ControlRules.Usual)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(limits);
        var found = new List<ControlSignal>();
        if (!limits.IsValid) return found;
        double Away(int i) => values[i] - limits.Center;
        int Side(int i) => double.IsFinite(values[i]) ? Math.Sign(Away(i)) : 0;
        bool Beyond(int i, int sigmas, int side) => Away(i) * side > sigmas * limits.Sigma;
        int Step(int i) => i > 0 && double.IsFinite(values[i]) && double.IsFinite(values[i - 1]) ? Math.Sign(values[i] - values[i - 1]) : 0;

        Look(ControlRules.Outside, 1, (from, _) => Beyond(from, 3, 1) || Beyond(from, 3, -1));
        Look(ControlRules.OneSide, 9, (from, to) => Side(from) != 0 && Same(from, to, Side));
        Look(ControlRules.Trend, 6, (from, to) => Step(from + 1) != 0 && Same(from + 1, to, Step));
        Look(ControlRules.UpAndDown, 14, (from, to) => Enumerable.Range(from + 2, to - from - 1).All(i => Step(i) != 0 && Step(i) == -Step(i - 1)));
        Look(ControlRules.TwoOfThree, 3, (from, to) => Some(from, to, 2, 2));
        Look(ControlRules.FourOfFive, 5, (from, to) => Some(from, to, 4, 1));
        Look(ControlRules.TooQuiet, 15, (from, to) => Enumerable.Range(from, to - from + 1).All(i => Math.Abs(Away(i)) < limits.Sigma));
        Look(ControlRules.NoneInside, 8, (from, to) => Enumerable.Range(from, to - from + 1).All(i => Math.Abs(Away(i)) > limits.Sigma));
        return [.. found.OrderBy(s => s.First).ThenBy(s => s.Rule)];

        bool Same(int from, int to, Func<int, int> of) => Enumerable.Range(from, to - from + 1).All(i => of(i) == of(from));

        // The last point has to belong to it, so that an old one gives no new sign.
        bool Some(int from, int to, int count, int sigmas) => Enumerable.Range(from, to - from + 1).All(i => double.IsFinite(values[i]))
            && new[] { 1, -1 }.Any(side => Beyond(to, sigmas, side) && Enumerable.Range(from, to - from + 1).Count(i => Beyond(i, sigmas, side)) >= count);

        void Look(ControlRules rule, int length, Func<int, int, bool> isMet)
        {
            if ((rules & rule) == 0) return;
            ControlSignal? open = null;
            for (var to = length - 1; to < values.Count; to++)
            {
                var from = to - length + 1;
                if (!isMet(from, to)) continue;
                if (open is { } o && o.Last == to - 1 && rule != ControlRules.Outside) open = o with { Last = to };
                else
                {
                    if (open is { } done) found.Add(done);
                    open = new(rule, from, to);
                }
            }
            if (open is { } last) found.Add(last);
        }
    }

    /// <summary>The rule in words.</summary>
    public static string TextOf(ControlRules rule) => rule switch
    {
        ControlRules.Outside => UiTexts.Get("Outside the limits"),
        ControlRules.OneSide => UiTexts.Get("Nine or more on one side"),
        ControlRules.Trend => UiTexts.Get("Six or more in one direction"),
        ControlRules.UpAndDown => UiTexts.Get("Up and down in turn"),
        ControlRules.TwoOfThree => UiTexts.Get("Two of three near a limit"),
        ControlRules.FourOfFive => UiTexts.Get("Four of five away from the middle"),
        ControlRules.TooQuiet => UiTexts.Get("Too close to the middle"),
        ControlRules.NoneInside => UiTexts.Get("None close to the middle"),
        _ => "",
    };
}

/// <summary>
/// How well a process keeps within what is wanted. The numbers mean something only for a steady process whose values have a normal distribution: look at the control chart and the histogram first.
/// </summary>
public sealed class ProcessCapability
{
    /// <param name="values">In the order they were measured. NaN is left out.</param>
    /// <param name="lower">The smallest value that is good. NaN when there is no such limit.</param>
    /// <param name="upper">The largest value that is good. NaN when there is no such limit.</param>
    /// <param name="sigmaWithin">The standard deviation over a short time. NaN takes it from the differences between each value and the next.</param>
    public ProcessCapability(IEnumerable<double> values, double lower = double.NaN, double upper = double.NaN, double sigmaWithin = double.NaN)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (upper <= lower) throw new ArgumentException("The upper limit is above the lower one.", nameof(upper));
        double[] all = [.. values.Where(double.IsFinite)];
        (Lower, Upper, Count) = (lower, upper, all.Length);
        if (all.Length < 2) return;
        Mean = all.Average();
        Sigma = Math.Sqrt(all.Sum(v => (v - Mean) * (v - Mean)) / (all.Length - 1));
        SigmaWithin = sigmaWithin > 0 ? sigmaWithin : ControlLimits.FromValues(all)!.Sigma;
        OutsideShare = all.Count(v => v < lower || v > upper) / (double)all.Length;
    }

    public double Lower { get; }
    public double Upper { get; }
    public int Count { get; }
    public double Mean { get; } = double.NaN;
    /// <summary>The standard deviation of all values, with slow changes in it.</summary>
    public double Sigma { get; } = double.NaN;
    /// <summary>The standard deviation over a short time.</summary>
    public double SigmaWithin { get; } = double.NaN;
    /// <summary>The share of the values that were not good, from 0 to 1.</summary>
    public double OutsideShare { get; } = double.NaN;

    /// <summary>What the process could do in the middle between the limits. NaN without both limits.</summary>
    public double Cp => Wide(SigmaWithin);
    /// <summary>What it can do where it is now, to the nearer limit. Often at least 1.33 is asked for.</summary>
    public double Cpk => Near(SigmaWithin);
    /// <summary>Like <see cref="Cp"/>, but with the slow changes in it: what it did.</summary>
    public double Pp => Wide(Sigma);
    /// <summary>Like <see cref="Cpk"/>, but with the slow changes in it.</summary>
    public double Ppk => Near(Sigma);

    private double Wide(double sigma) => sigma > 0 ? (Upper - Lower) / (6 * sigma) : double.NaN;
    private double Near(double sigma) => sigma > 0 && new[] { Upper - Mean, Mean - Lower }.Where(double.IsFinite).ToArray() is { Length: > 0 } rooms ? rooms.Min() / (3 * sigma) : double.NaN;
}
