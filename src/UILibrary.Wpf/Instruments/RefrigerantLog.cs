using System.Globalization;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Instruments;

/// <summary>What was done to a refrigeration circuit.</summary>
public enum RefrigerantWork
{
    /// <summary>The first charge of a new plant.</summary>
    Installation,
    /// <summary>Refrigerant was put in because it was missing.</summary>
    Addition,
    Removal,
    /// <summary>Taken out for the season, to be put in again.</summary>
    SeasonalRemoval,
    /// <summary>Put in again after a <see cref="SeasonalRemoval"/>. It is no leak when it is not more than was taken out within the last twelve months.</summary>
    SeasonalAddition,
    /// <summary>The charge after a change to another refrigerant.</summary>
    Retrofit,
    /// <summary>Somebody looked for leaks.</summary>
    Inspection,
    Repair,
    /// <summary>A repair was tested before refrigerant was put in, and was tight.</summary>
    FirstTest,
    /// <summary>All repairs were tested again in normal operation, and were tight.</summary>
    FollowUpTest,
}

/// <summary>A line of a <see cref="RefrigerantLog"/>.</summary>
/// <param name="Amount">The refrigerant in kg that was put in or taken out. 0 for work without it.</param>
public sealed record RefrigerantEntry(DateOnly Date, RefrigerantWork Work, double Amount = 0)
{
    /// <summary>It was put in for the same leak as the addition before, so both count as one.</summary>
    public bool IsSameLeak { get; init; }
    public string? Person { get; init; }
    public string? Remark { get; init; }

    internal bool HasAmount => Work <= RefrigerantWork.Retrofit;
}

/// <summary>How a leak rate is worked out. A company uses the same way for all its plants.</summary>
public enum LeakRateMethod
{
    /// <summary>What was added, as if it went on like since the last addition for a year.</summary>
    Annualized,
    /// <summary>All that was added within a year, or since the last <see cref="RefrigerantWork.FollowUpTest"/>.</summary>
    RollingAverage,
}

/// <summary>What a plant is used for, as the rules of the United States divide them.</summary>
public enum ApplianceKind
{
    /// <summary>Shops, cold stores and the like.</summary>
    CommercialRefrigeration,
    IndustrialProcess,
    /// <summary>Air conditioning, and what is neither of the others.</summary>
    ComfortCooling,
}

/// <summary>The limits that a <see cref="RefrigerantLog"/> is compared with. Set your own for other countries.</summary>
/// <param name="Limit">The highest leak rate, in % a year.</param>
public sealed record LeakRules(double Limit)
{
    /// <summary>Plants with less refrigerant than this, in kg, are left alone.</summary>
    public double SmallestCharge { get; init; }
    /// <summary>From this day on. The first leak rate after it is worked out in a way of its own.</summary>
    public DateOnly? Since { get; init; }
    /// <summary>The days from a leak rate that is too high to a repair with its first test.</summary>
    public int RepairDays { get; init; } = 30;
    /// <summary>The days from the first test to the second.</summary>
    public int FollowUpDays { get; init; } = 10;
    /// <summary>The months between two inspections in the year after a repair.</summary>
    public int InspectionMonths { get; init; } = 12;
    /// <summary>A plant with this charge, in kg, or more is looked at each <see cref="LargeInspectionMonths"/>.</summary>
    public double LargeCharge { get; init; } = double.PositiveInfinity;
    public int LargeInspectionMonths { get; init; } = 3;
    /// <summary>A plant that loses this much of its charge in a calendar year, in %, has to be reported.</summary>
    public double ReportFrom { get; init; } = double.PositiveInfinity;

    internal const double PoundsPerKilogram = 2.2046226;

    /// <summary>
    /// 40 CFR 84.106 of the United States, as of December 2026. It is for HFCs and other substitutes with a global warming potential above 53, and leaves out small air conditioners and transport refrigeration:
    /// whether it is meant for a plant is up to you.
    /// </summary>
    public static LeakRules UnitedStates(ApplianceKind kind) => new(kind switch { ApplianceKind.CommercialRefrigeration => 20, ApplianceKind.IndustrialProcess => 30, _ => 10 })
    {
        SmallestCharge = 15 / PoundsPerKilogram, Since = new(2026, 1, 1), LargeCharge = kind == ApplianceKind.ComfortCooling ? double.PositiveInfinity : 500 / PoundsPerKilogram, ReportFrom = 125,
    };
}

/// <summary>The leak rate that one addition of refrigerant stands for.</summary>
/// <param name="Amount">What was added, in kg. For <see cref="LeakRateMethod.RollingAverage"/> all that counts.</param>
/// <param name="Days">The days that it is worked out from.</param>
/// <param name="Percent">The part of the charge that is lost in a year.</param>
public sealed record LeakRate(DateOnly Date, double Amount, int Days, double Percent, bool IsTooHigh);

/// <summary>Something that has to be done.</summary>
public sealed record LeakTask(string Text, DateOnly Due);

/// <summary>
/// The book of a refrigeration circuit: what was put in and taken out, the leak rates that follow from it, and what has to be done by when. Amounts are in kg. Use it from one thread.
/// </summary>
public sealed class RefrigerantLog
{
    private const double Slack = 1e-9;
    private readonly List<RefrigerantEntry> _entries = [];

    /// <param name="fullCharge">The refrigerant in kg that the plant needs to work normally.</param>
    public RefrigerantLog(string name, string refrigerant, double fullCharge, LeakRules rules)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(refrigerant);
        ArgumentNullException.ThrowIfNull(rules);
        if (!(fullCharge > 0) || !double.IsFinite(fullCharge)) throw new ArgumentOutOfRangeException(nameof(fullCharge));
        if (!(rules.Limit > 0)) throw new ArgumentException("The limit is above 0.", nameof(rules));
        (Name, Refrigerant, FullCharge, Rules) = (name, refrigerant, fullCharge, rules);
    }

    public string Name { get; }
    public string Refrigerant { get; }
    public double FullCharge { get; }
    public LeakRules Rules { get; }
    public LeakRateMethod Method { get; init; } = LeakRateMethod.Annualized;

    /// <summary>In the order of their dates. Entries of one day stay in the order in which they were added.</summary>
    public IReadOnlyList<RefrigerantEntry> Entries => _entries;

    public event EventHandler? Changed;

    /// <summary>Whether the plant is large enough for the rules.</summary>
    public bool IsCovered => FullCharge >= Rules.SmallestCharge - Slack;

    public void Add(RefrigerantEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!double.IsFinite(entry.Amount) || entry.Amount < 0 || entry.HasAmount && entry.Amount == 0) throw new ArgumentException("The amount is above 0 for refrigerant that was put in or taken out.", nameof(entry));
        var index = _entries.Count;
        while (index > 0 && _entries[index - 1].Date > entry.Date) index--;
        _entries.Insert(index, entry);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Remove(RefrigerantEntry entry)
    {
        var isGone = _entries.Remove(entry);
        if (isGone) Changed?.Invoke(this, EventArgs.Empty);
        return isGone;
    }

    /// <summary>The additions that count as lost, with their place in the list. A first charge and what comes back after the season do not.</summary>
    private List<(int Index, RefrigerantEntry Entry)> Losses()
    {
        var losses = new List<(int, RefrigerantEntry)>();
        (DateOnly Date, double Left)? season = null;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            if (entry.Work == RefrigerantWork.SeasonalRemoval) season = (entry.Date, entry.Amount);
            else if (entry.Work == RefrigerantWork.SeasonalAddition && season is { } removed && entry.Date <= removed.Date.AddYears(1) && entry.Amount <= removed.Left + Slack) season = (removed.Date, removed.Left - entry.Amount);
            else if (entry.Work is RefrigerantWork.Addition or RefrigerantWork.SeasonalAddition) losses.Add((i, entry));
        }
        return losses;
    }

    /// <summary>The leak rate at each addition, the oldest first. Additions for the same leak, and those of one day, are one.</summary>
    public IReadOnlyList<LeakRate> Rates()
    {
        var rates = new List<LeakRate>();
        var losses = Losses();
        DateOnly? start = null; // when refrigerant was added before this leak
        DateOnly? added = null;
        double sum = 0;
        var isFirst = false;
        var next = 0;
        var tested = -1;
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            if (entry.Work == RefrigerantWork.FollowUpTest) tested = i;
            if (next < losses.Count && losses[next].Index == i)
            {
                next++;
                var goesOn = rates.Count > 0 && (entry.IsSameLeak || entry.Date == rates[^1].Date);
                if (goesOn) sum += entry.Amount;
                else
                {
                    (start, sum) = (added, entry.Amount);
                    isFirst = Rules.Since is { } since && entry.Date >= since && !rates.Any(r => r.Date >= since);
                }
                var (amount, days) = Method == LeakRateMethod.Annualized
                    ? (sum, isFirst || start is not { } from ? 365 : Math.Clamp(entry.Date.DayNumber - from.DayNumber, 1, 365))
                    : (losses.Take(next).Where(l => isFirst ? l.Entry.Date >= Rules.Since : l.Index > tested && l.Entry.Date.DayNumber > entry.Date.DayNumber - 365).Sum(l => l.Entry.Amount), 365);
                var percent = amount / FullCharge * 365 / days * 100;
                var rate = new LeakRate(entry.Date, amount, days, percent, IsCovered && (Rules.Since is not { } begin || entry.Date >= begin) && percent > Rules.Limit + Slack);
                if (goesOn) rates[^1] = rate; else rates.Add(rate);
            }
            if (entry.Work is RefrigerantWork.Installation or RefrigerantWork.Addition or RefrigerantWork.SeasonalAddition or RefrigerantWork.Retrofit) added = entry.Date;
        }
        return rates;
    }

    /// <summary>What was lost from one day to another, both included, in kg: all that had to be added.</summary>
    public double LostBetween(DateOnly from, DateOnly to) => Losses().Where(l => l.Entry.Date >= from && l.Entry.Date <= to).Sum(l => l.Entry.Amount);

    /// <summary>What has to be done after a leak rate that was too high. Empty when nothing is open.</summary>
    public IReadOnlyList<LeakTask> Tasks(DateOnly today)
    {
        var high = Rates().Where(r => r.IsTooHigh && r.Date <= today).ToArray();
        if (high.Length == 0) return [];
        DateOnly? Last(RefrigerantWork work, DateOnly from) => _entries.Where(e => e.Work == work && e.Date >= from && e.Date <= today).Select(e => (DateOnly?)e.Date).LastOrDefault();
        // The first one that was not repaired counts, and not a later one that would give more time.
        var tested = Last(RefrigerantWork.FollowUpTest, DateOnly.MinValue);
        var open = high.FirstOrDefault(r => tested is not { } t || r.Date > t);
        if (open is not null)
        {
            if (Last(RefrigerantWork.FirstTest, open.Date) is { } first) return [new(UiTexts.Get("Test the repair again in normal operation"), first.AddDays(Rules.FollowUpDays))];
            return [new(UiTexts.Get("Repair the leaks and test the repair"), open.Date.AddDays(Rules.RepairDays))];
        }
        var end = tested!.Value.AddYears(1);
        var due = (Last(RefrigerantWork.Inspection, tested.Value) ?? tested.Value).AddMonths(FullCharge >= Rules.LargeCharge - Slack ? Rules.LargeInspectionMonths : Rules.InspectionMonths);
        // The last one is at the end of the year.
        return due > end ? [] : [new(UiTexts.Get("Look for leaks again"), due)];
    }

    /// <summary>What a person should know, with the worst first.</summary>
    public IReadOnlyList<InstrumentFinding> Check(DateOnly today)
    {
        static string Day(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);
        static string Percent(double value) => UiTexts.Format("{0} %", value.ToString("0.#", CultureInfo.CurrentCulture));
        var found = new List<InstrumentFinding>();
        if (!IsCovered) return [new(Tone.Neutral, UiTexts.Get("The charge is too small for the rules"))];
        foreach (var task in Tasks(today))
        {
            var left = task.Due.DayNumber - today.DayNumber;
            found.Add(left < 0 ? new(Tone.Danger, UiTexts.Fill($"{task.Text}: was due on {Day(task.Due)}")) : new(left <= 30 ? Tone.Warning : Tone.Accent, UiTexts.Fill($"{task.Text}: until {Day(task.Due)}")));
        }
        foreach (var year in new[] { today.Year, today.Year - 1 })
        {
            if (Rules.Since is { } since && year < since.Year) continue;
            var lost = LostBetween(new(year, 1, 1), new(year, 12, 31)) / FullCharge * 100;
            if (lost < Rules.ReportFrom) continue;
            var due = new DateOnly(year + 1, 3, 1);
            if (due >= today) found.Add(new(Tone.Danger, UiTexts.Fill($"Lost {Percent(lost)} of the charge in {year}. A report is due until {Day(due)}")));
        }
        return [.. found.OrderByDescending(f => f.Tone)];
    }

    internal static string WorkText(RefrigerantWork work) => work switch
    {
        RefrigerantWork.Installation => UiTexts.Get("First charge"), RefrigerantWork.Addition => UiTexts.Get("Added"), RefrigerantWork.Removal => UiTexts.Get("Taken out"),
        RefrigerantWork.SeasonalRemoval => UiTexts.Get("Taken out for the season"), RefrigerantWork.SeasonalAddition => UiTexts.Get("Put in for the season"), RefrigerantWork.Retrofit => UiTexts.Get("Other refrigerant"),
        RefrigerantWork.Inspection => UiTexts.Get("Looked for leaks"), RefrigerantWork.Repair => UiTexts.Get("Repaired"), RefrigerantWork.FirstTest => UiTexts.Get("Repair tested"), _ => UiTexts.Get("Repair tested again"),
    };

    /// <summary>A row for each entry with its leak rate, for Excel or <see cref="ReportPages.Of"/>.</summary>
    public ReportTable ToTable(ChartUnits units = ChartUnits.Metric)
    {
        var (factor, unit) = MassOf(units);
        var rates = Rates().ToDictionary(r => r.Date);
        var last = _entries.Select((e, i) => (e, i)).Where(p => p.e.Work is RefrigerantWork.Addition or RefrigerantWork.SeasonalAddition).GroupBy(p => p.e.Date).ToDictionary(g => g.Key, g => g.Last().i);
        return new(Name, [UiTexts.Get("Date"), UiTexts.Get("Work"), $"{UiTexts.Get("Amount")}, {unit}", UiTexts.Get("Leak rate in % a year"), UiTexts.Get("Person"), UiTexts.Get("Remark")],
            [.. _entries.Select((e, i) => new object?[] { e.Date.ToDateTime(default), WorkText(e.Work), e.HasAmount ? Math.Round(e.Amount * factor, 2) : null, last.GetValueOrDefault(e.Date, -1) == i && rates.TryGetValue(e.Date, out var rate) ? Math.Round(rate.Percent, 1) : null, e.Person, e.Remark })]);
    }

    internal static (double Factor, string Unit) MassOf(ChartUnits units) => units == ChartUnits.UnitedStates ? (LeakRules.PoundsPerKilogram, "lb") : (1, "kg");
}
