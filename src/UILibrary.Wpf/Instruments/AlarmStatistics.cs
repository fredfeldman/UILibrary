using System.Globalization;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// What <see cref="AlarmStatistics"/> counts as too much, for one operator. The numbers to begin with are those that descriptions of EEMUA 191, ISA-18.2 and IEC 62682 give, except those for chattering, which are a common choice.
/// Use what your own rules for alarms say.
/// </summary>
public sealed record AlarmGoals
{
    /// <summary>Good up to this many alarms in 10 minutes, as a mean. 1 to begin with.</summary>
    public double Good { get; init; } = 1;
    /// <summary>Too much above this many alarms in 10 minutes, as a mean. 2 to begin with.</summary>
    public double Most { get; init; } = 2;
    /// <summary>A flood begins with more than this many alarms in 10 minutes. 10 to begin with.</summary>
    public int FloodStart { get; init; } = 10;
    /// <summary>A flood ends before 10 minutes with fewer alarms than this. 5 to begin with.</summary>
    public int FloodEnd { get; init; } = 5;
    /// <summary>Good while less than this share of the time is flooded. 0.01 to begin with.</summary>
    public double FloodShare { get; init; } = 0.01;
    /// <summary>An alarm chatters when it comes this often within <see cref="ChatterTime"/>. 3 to begin with.</summary>
    public int ChatterCount { get; init; } = 3;
    /// <summary>One minute to begin with.</summary>
    public TimeSpan ChatterTime { get; init; } = TimeSpan.FromMinutes(1);
    /// <summary>An alarm that is active for longer than this is stale. One day to begin with.</summary>
    public TimeSpan StaleAfter { get; init; } = TimeSpan.FromDays(1);
    /// <summary>Good while there are fewer stale alarms than this. 5 to begin with.</summary>
    public int Stale { get; init; } = 5;
}

/// <summary>One alarm in the statistics.</summary>
/// <param name="Count">Times it was raised in the period.</param>
/// <param name="Share">Of all alarms, from 0 to 1.</param>
/// <param name="ActiveTime">How long it was active in the period, in all.</param>
/// <param name="ChatterCount">How many of its alarms belong to chattering.</param>
public sealed record AlarmCount(string Name, AlarmSeverity Severity, int Count, double Share, TimeSpan ActiveTime, int ChatterCount, bool IsStale);

/// <param name="Count">Alarms raised during the flood.</param>
public sealed record AlarmFlood(DateTime From, DateTime To, int Count);

/// <summary>One number with what is wanted, and whether it is good.</summary>
public sealed record AlarmFigure(string Name, string Value, string Goal, Tone Tone);

/// <summary>
/// How well the alarms of a plant serve its operator: how many come, how often too many come at once, and which ones make most of them.
/// The numbers of the goals are for one operator, so give it the alarms of one place of work. The larger the period, the more they say: 30 days are often asked for.
/// </summary>
public sealed class AlarmStatistics
{
    /// <summary>The time in which alarms are counted together.</summary>
    public static readonly TimeSpan Step = TimeSpan.FromMinutes(10);
    private const int MostSteps = 1_000_000;

    /// <param name="records">In any order. Also those that were raised before the period, as they may still be active in it. Alarms with the same name are one.</param>
    public AlarmStatistics(IEnumerable<AlarmRecord> records, DateTime from, DateTime to, AlarmGoals? goals = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (to <= from) throw new ArgumentException("The period ends after it begins.", nameof(to));
        if ((to - from) / Step > MostSteps) throw new ArgumentOutOfRangeException(nameof(from), from, "The period is too long.");
        (From, To, Goals) = (from, to, goals ?? new());

        AlarmRecord[] all = [.. records.Where(r => r.RaisedAt < to && !(r.ClearedAt <= from && r.RaisedAt < from)).OrderBy(r => r.RaisedAt)];
        AlarmRecord[] raised = [.. all.Where(r => r.RaisedAt >= from)];
        Count = raised.Length;

        var counts = new int[(int)Math.Ceiling((to - from) / Step)];
        foreach (var record in raised) counts[(int)((record.RaisedAt - from) / Step)]++;
        Steps = counts;
        Floods = FindFloods();
        FloodShare = Floods.Sum(f => (f.To - f.From).Ticks) / (double)(to - from).Ticks;

        DateTime Later(DateTime a, DateTime b) => a > b ? a : b;
        DateTime End(AlarmRecord r) => r.ClearedAt is { } cleared && cleared < to ? cleared : to;
        // Stale while in the period, not only before it.
        bool IsStale(AlarmRecord r) => End(r) - r.RaisedAt > Goals.StaleAfter && End(r) > from;
        Alarms =
        [
            .. all.GroupBy(r => r.Name).Select(g =>
            {
                DateTime[] times = [.. g.Where(r => r.RaisedAt >= from).Select(r => r.RaisedAt)];
                return new AlarmCount(g.Key, g.Max(r => r.Severity), times.Length, Count == 0 ? 0 : (double)times.Length / Count,
                    new TimeSpan(g.Sum(r => Math.Max((End(r) - Later(r.RaisedAt, from)).Ticks, 0))), CountChatter(times), g.Any(IsStale));
            }).OrderByDescending(a => a.Count).ThenByDescending(a => a.ActiveTime),
        ];

        TimeSpan[] waits = [.. raised.Where(r => r.AcknowledgedAt is not null).Select(r => r.AcknowledgedAt!.Value - r.RaisedAt).Order()];
        if (waits.Length > 0) MiddleAnswer = (waits[(waits.Length - 1) / 2] + waits[waits.Length / 2]) / 2;
    }

    public DateTime From { get; }
    public DateTime To { get; }
    public AlarmGoals Goals { get; }

    /// <summary>Alarms raised in the period.</summary>
    public int Count { get; }
    /// <summary>How many came in each 10 minutes, from <see cref="From"/> on. The last ones can be fewer minutes.</summary>
    public IReadOnlyList<int> Steps { get; }
    /// <summary>The mean of 10 minutes. NaN for a shorter period.</summary>
    public double Average => To - From >= Step ? Count / ((To - From) / Step) : double.NaN;
    /// <summary>The most in any 10 minutes.</summary>
    public int Busiest => Steps.Max();
    public IReadOnlyList<AlarmFlood> Floods { get; }
    /// <summary>Of the time, from 0 to 1.</summary>
    public double FloodShare { get; }
    /// <summary>The most frequent first. An alarm that was raised before the period and was active in it has the count 0.</summary>
    public IReadOnlyList<AlarmCount> Alarms { get; }
    /// <summary>What the ten most frequent alarms make of all, from 0 to 1.</summary>
    public double TopTenShare => Alarms.Take(10).Sum(a => a.Share);
    /// <summary>Different alarms that chattered.</summary>
    public int ChatteringCount => Alarms.Count(a => a.ChatterCount > 0);
    /// <summary>Different alarms that were active for too long.</summary>
    public int StaleCount => Alarms.Count(a => a.IsStale);
    /// <summary>From an alarm to its acknowledgement: half of them took longer. Null when none was acknowledged.</summary>
    public TimeSpan? MiddleAnswer { get; }
    /// <summary>For a <see cref="UiParetoChart"/>.</summary>
    public IReadOnlyList<ParetoItem> Pareto => [.. Alarms.Select(a => new ParetoItem(a.Name, a.Count))];

    private List<AlarmFlood> FindFloods()
    {
        var floods = new List<AlarmFlood>();
        int? start = null;
        for (var i = 0; i <= Steps.Count; i++)
        {
            if (start is null && i < Steps.Count && Steps[i] > Goals.FloodStart) start = i;
            if (start is not { } first || i < Steps.Count && Steps[i] >= Math.Min(Goals.FloodEnd, Goals.FloodStart + 1)) continue;
            var end = From + Step * i;
            floods.Add(new(From + Step * first, end > To ? To : end, Steps.Skip(first).Take(i - first).Sum()));
            start = null;
        }
        return floods;
    }

    private int CountChatter(DateTime[] times)
    {
        int size = Math.Max(Goals.ChatterCount, 2), next = 0, count = 0;
        for (var i = 0; i + size <= times.Length; i++)
        {
            if (times[i + size - 1] - times[i] > Goals.ChatterTime) continue;
            // Each alarm once, though it can be in more than one group.
            next = Math.Max(next, i);
            count += i + size - next;
            next = i + size;
        }
        return count;
    }

    private static string Percent(double share) => $"{(share * 100).ToString("0.#", CultureInfo.CurrentCulture)} %";

    /// <summary>"141 alarms, 1 flood".</summary>
    internal string CountText => (Count == 1 ? UiTexts.Get("1 alarm") : UiTexts.Fill($"{Count} alarms")) + ", " + (Floods.Count == 1 ? UiTexts.Get("1 flood") : UiTexts.Fill($"{Floods.Count} floods"));

    /// <summary>The numbers in short, with their goals.</summary>
    public IReadOnlyList<AlarmFigure> Figures =>
    [
        new(UiTexts.Get("In 10 minutes, mean"), double.IsNaN(Average) ? "–" : Average.ToString("0.##", CultureInfo.CurrentCulture), UiTexts.Fill($"up to {Goals.Good}, at most {Goals.Most}"),
            double.IsNaN(Average) ? Tone.Neutral : Average <= Goals.Good ? Tone.Success : Average <= Goals.Most ? Tone.Warning : Tone.Danger),
        new(UiTexts.Get("Busiest 10 minutes"), Busiest.ToString("N0", CultureInfo.CurrentCulture), UiTexts.Fill($"at most {Goals.FloodStart}"), Busiest <= Goals.FloodStart ? Tone.Success : Tone.Danger),
        new(UiTexts.Get("Time in floods"), Percent(FloodShare), UiTexts.Fill($"less than {Percent(Goals.FloodShare)}"), FloodShare < Goals.FloodShare ? Tone.Success : Tone.Danger),
        // With few different alarms, ten of them always make most. So it is not judged.
        new(UiTexts.Get("Ten most frequent"), Count == 0 ? "–" : Percent(TopTenShare), UiTexts.Get("of all alarms"), Tone.Neutral),
        new(UiTexts.Get("Chattering alarms"), ChatteringCount.ToString("N0", CultureInfo.CurrentCulture), UiTexts.Get("none"), ChatteringCount == 0 ? Tone.Success : Tone.Warning),
        new(UiTexts.Get("Stale alarms"), StaleCount.ToString("N0", CultureInfo.CurrentCulture), UiTexts.Fill($"fewer than {Goals.Stale}"), StaleCount < Goals.Stale ? Tone.Success : Tone.Danger),
    ];

    /// <summary>The numbers and the alarms, for Excel or <see cref="ReportPages.Of"/>.</summary>
    public IReadOnlyList<ReportTable> ToTables() =>
    [
        new(UiTexts.Get("Alarm statistics"), [UiTexts.Get("Name"), UiTexts.Get("Value"), UiTexts.Get("Goal")],
        [
            [UiTexts.Get("From"), From.ToString("g", CultureInfo.CurrentCulture), null], [UiTexts.Get("To"), To.ToString("g", CultureInfo.CurrentCulture), null], [UiTexts.Get("Alarms"), Count.ToString("N0", CultureInfo.CurrentCulture), null],
            .. Figures.Select(f => new object?[] { f.Name, f.Value, f.Goal }),
        ]),
        new(UiTexts.Get("Alarms"), [UiTexts.Get("Alarm"), UiTexts.Get("Severity"), UiTexts.Get("Count"), UiTexts.Get("Share in %"), UiTexts.Get("Hours active"), UiTexts.Get("Chattering"), UiTexts.Get("Stale")],
            [.. Alarms.Select(a => new object?[] { a.Name, a.Severity == AlarmSeverity.Alarm ? UiTexts.Get("Alarm") : UiTexts.Get("Warning"), a.Count, Math.Round(a.Share * 100, 1), Math.Round(a.ActiveTime.TotalHours, 2), a.ChatterCount, a.IsStale ? UiTexts.Get("Yes") : null })]),
    ];
}
