using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Instruments;

/// <summary>A cause or an effect of a <see cref="CauseEffectMatrix"/>, such as "High pressure switch open" or "Compressor stopped". Use it on the UI thread.</summary>
public sealed class CauseEffectItem : INotifyPropertyChanged
{
    private bool? _isActive;

    /// <param name="name">Said as it is when it has happened.</param>
    /// <param name="tag">The device, such as "-B1".</param>
    public CauseEffectItem(string name, string? tag = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Tag) = (name, tag);
    }

    public string Name { get; }
    public string? Tag { get; }
    /// <summary>Whether it is so now. Null, the default, when nobody knows, or for a table without live values.</summary>
    public bool? IsActive { get => _isActive; set { if (_isActive != value) { _isActive = value; PropertyChanged?.Invoke(this, new(nameof(IsActive))); } } }
    public string Title => string.IsNullOrEmpty(Tag) ? Name : $"{Tag} {Name}";

    public event PropertyChangedEventHandler? PropertyChanged;
    public override string ToString() => Title;
}

/// <summary>Says that a cause leads to an effect.</summary>
public sealed class CauseEffectLink : INotifyPropertyChanged
{
    internal CauseEffectLink(CauseEffectItem cause, CauseEffectItem effect, string action, TimeSpan delay) => (Cause, Effect, Action, Delay) = (cause, effect, action, delay);

    public CauseEffectItem Cause { get; }
    public CauseEffectItem Effect { get; }
    /// <summary>One to three letters for the field, such as "X" or "S" for stop. Explain them next to the table.</summary>
    public string Action { get; }
    /// <summary>How long after the cause the effect comes.</summary>
    public TimeSpan Delay { get; }

    public TestResult Result { get; private set; }
    public string? TestedBy { get; private set; }
    public DateTime? TestedAt { get; private set; }

    /// <summary>Notes what a test showed. <see cref="TestResult.Open"/> forgets it.</summary>
    /// <param name="at">Now when left out. For a test that was stored.</param>
    public void SetResult(TestResult result, string? by = null, DateTime? at = null)
    {
        var isOpen = result == TestResult.Open;
        (Result, TestedBy, TestedAt) = (result, isOpen || string.IsNullOrWhiteSpace(by) ? null : by.Trim(), isOpen ? null : at ?? DateTime.Now);
        PropertyChanged?.Invoke(this, new(null));
    }

    internal string DelayText => Delay == TimeSpan.Zero ? "" : UiTexts.Fill($"after {Delay.TotalSeconds.ToString("0.###", CultureInfo.CurrentCulture)} s");
    public string Description
    {
        get
        {
            var test = LoopTest.TextOf(Result) + (TestedAt is { } at ? $" {at.ToString("g", CultureInfo.CurrentCulture)}" : "") + (TestedBy is null ? "" : $" {TestedBy}");
            return string.Join(", ", new[] { $"{Cause.Title} → {Effect.Title}: {Action}", DelayText, test }.Where(t => t.Length > 0));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public override string ToString() => Description;
}

/// <summary>
/// Which causes lead to which effects, as planned, as tested, and as it is now. One cause is enough for an effect. For "two of three" make the vote a cause of its own.
/// </summary>
public sealed class CauseEffectMatrix
{
    private readonly Dictionary<(CauseEffectItem, CauseEffectItem), CauseEffectLink> _links = [];
    private readonly Dictionary<CauseEffectItem, DateTimeOffset> _since = [];
    private readonly HashSet<CauseEffectItem> _watched = [];
    private readonly TimeProvider _clock;

    public CauseEffectMatrix() : this(null) { }
    public CauseEffectMatrix(TimeProvider? clock)
    {
        _clock = clock ?? TimeProvider.System;
        Causes.CollectionChanged += (_, _) => OnItems();
        Effects.CollectionChanged += (_, _) => OnItems();
    }

    public ObservableCollection<CauseEffectItem> Causes { get; } = [];
    public ObservableCollection<CauseEffectItem> Effects { get; } = [];
    public IReadOnlyCollection<CauseEffectLink> Links => _links.Values;
    public CauseEffectLink? this[CauseEffectItem cause, CauseEffectItem effect] => _links.GetValueOrDefault((cause, effect));

    /// <summary>
    /// How much later than planned an effect may be seen, as values from a controller arrive in rounds. 2 seconds by default.
    /// </summary>
    public TimeSpan Grace { get; set => field = value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The time is not negative."); } = TimeSpan.FromSeconds(2);

    /// <summary>After any change of the table, its tests or its live values.</summary>
    public event EventHandler? Changed;

    public CauseEffectItem AddCause(string name, string? tag = null) { var item = new CauseEffectItem(name, tag); Causes.Add(item); return item; }
    public CauseEffectItem AddEffect(string name, string? tag = null) { var item = new CauseEffectItem(name, tag); Effects.Add(item); return item; }

    /// <summary>Links a cause to an effect. A link that was there before is replaced, and its test with it.</summary>
    public CauseEffectLink Link(CauseEffectItem cause, CauseEffectItem effect, string action = "X", TimeSpan delay = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
        if (!Causes.Contains(cause)) throw new ArgumentException("The cause is not in this table.", nameof(cause));
        if (!Effects.Contains(effect)) throw new ArgumentException("The effect is not in this table.", nameof(effect));
        var link = new CauseEffectLink(cause, effect, action.Trim(), delay);
        link.PropertyChanged += (_, _) => Tell();
        _links[(cause, effect)] = link;
        Tell();
        return link;
    }

    /// <summary>False when there was no link.</summary>
    public bool Unlink(CauseEffectItem cause, CauseEffectItem effect)
    {
        if (!_links.Remove((cause, effect))) return false;
        Tell();
        return true;
    }

    // ---- Live values ----

    /// <summary>The links that should have worked by now: their cause is active for longer than the delay, but their effect did not come.</summary>
    public IReadOnlyList<CauseEffectLink> Missing => [.. Overdue().Where(l => l.Left <= TimeSpan.Zero).Select(l => l.Link)];

    /// <summary>When <see cref="Missing"/> can change by itself. Null when it cannot.</summary>
    internal TimeSpan? NextLook => Overdue().Where(l => l.Left > TimeSpan.Zero).Select(l => (TimeSpan?)l.Left).Min();

    private IEnumerable<(CauseEffectLink Link, TimeSpan Left)> Overdue()
    {
        var now = _clock.GetUtcNow();
        return _links.Values.Where(l => l.Cause.IsActive == true && l.Effect.IsActive == false && _since.ContainsKey(l.Cause)).Select(l => (l, _since[l.Cause] + l.Delay + Grace - now));
    }

    // ---- In words ----

    /// <summary>One line, such as "12 links, 5 passed, 1 failed".</summary>
    public string Summary
    {
        get
        {
            int passed = _links.Values.Count(l => l.Result == TestResult.Passed), failed = _links.Values.Count(l => l.Result == TestResult.Failed), missing = Missing.Count;
            var parts = new List<string> { _links.Count == 1 ? UiTexts.Get("1 link") : UiTexts.Fill($"{_links.Count} links") };
            if (passed > 0) parts.Add(UiTexts.Fill($"{passed} passed"));
            if (failed > 0) parts.Add(UiTexts.Fill($"{failed} failed"));
            if (missing > 0) parts.Add(missing == 1 ? UiTexts.Get("1 effect did not come") : UiTexts.Fill($"{missing} effects did not come"));
            return string.Join(", ", parts);
        }
    }

    /// <summary>The table for Excel or <see cref="ReportPages.Of"/>: a row for each cause and a column for each effect. A passed test is a "+" and a failed one a "-" after the letters.</summary>
    public ReportTable ToTable(string? name = null) => new(name ?? UiTexts.Get("Causes and effects"), [UiTexts.Get("Cause"), .. Effects.Select(e => e.Title)],
        [.. Causes.Select(c => new object?[] { c.Title }.Concat(Effects.Select(e => this[c, e] is not { } link ? null
            : (object)(string.Join(" ", new[] { link.Action, link.DelayText }.Where(t => t.Length > 0)) + link.Result switch { TestResult.Passed => " +", TestResult.Failed => " -", _ => "" }))).ToArray())]);

    private void OnItems()
    {
        var all = Causes.Concat(Effects).ToHashSet();
        foreach (var gone in _watched.Except(all).ToArray())
        {
            _watched.Remove(gone);
            _since.Remove(gone);
            gone.PropertyChanged -= OnItem;
        }
        foreach (var item in all)
            if (_watched.Add(item))
            {
                if (item.IsActive == true) _since[item] = _clock.GetUtcNow();
                item.PropertyChanged += OnItem;
            }
        foreach (var key in _links.Keys.Where(k => !Causes.Contains(k.Item1) || !Effects.Contains(k.Item2)).ToArray()) _links.Remove(key);
        Tell();
    }

    private void OnItem(object? sender, PropertyChangedEventArgs e)
    {
        var item = (CauseEffectItem)sender!;
        // A lost connection does not start the time again.
        if (item.IsActive == true) _since.TryAdd(item, _clock.GetUtcNow()); else if (item.IsActive == false) _since.Remove(item);
        Tell();
    }

    private void Tell() => Changed?.Invoke(this, EventArgs.Empty);
}
