namespace UILibrary.Wpf.Instruments;

/// <summary>One on/off signal of a <see cref="LogicRecording"/>.</summary>
public sealed class LogicChannel
{
    /// <param name="detail">Such as what is wired to it.</param>
    public LogicChannel(string name, string? detail = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Detail) = (name, detail);
    }

    public string Name { get; }
    public string? Detail { get; }

    /// <summary>The changes that are kept, in order of time. Null is not known.</summary>
    internal List<(double Time, bool? IsOn)> Changes { get; } = [];

    /// <summary>Whether it was on at a time. Null when that is not known.</summary>
    public bool? StateAt(double seconds) => StateAt(Changes, seconds);

    internal static bool? StateAt(List<(double Time, bool? IsOn)> changes, double seconds) => IndexAt(changes, seconds) is >= 0 and var i ? changes[i].IsOn : null;

    /// <summary>The last change at or before a time, or -1.</summary>
    internal static int IndexAt(List<(double Time, bool? IsOn)> changes, double seconds)
    {
        int low = 0, high = changes.Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (changes[middle].Time <= seconds) low = middle + 1; else high = middle;
        }
        return low - 1;
    }

    public override string ToString() => Name;
}

/// <summary>
/// On/off signals that were recorded with one clock, for a <see cref="UiLogicAnalyzer"/>. It keeps only the changes, so that a long quiet time takes no memory. Times are in seconds from any start. Use it on the UI thread.
/// </summary>
public sealed class LogicRecording
{
    private readonly int _capacity;

    /// <param name="capacity">How many changes are kept for each channel, at least.</param>
    public LogicRecording(IEnumerable<LogicChannel> channels, int capacity = 100_000)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        Channels = [.. channels];
        if (Channels.Distinct().Count() != Channels.Count) throw new ArgumentException("A channel is there twice.", nameof(channels));
        _capacity = capacity;
    }

    public LogicRecording(params string[] names) : this(names.Select(n => new LogicChannel(n))) { }

    public IReadOnlyList<LogicChannel> Channels { get; }
    /// <summary>Until when all channels are known.</summary>
    public double End { get; private set; } = double.NegativeInfinity;
    public bool IsEmpty => double.IsNegativeInfinity(End);

    public event EventHandler? Changed;

    /// <summary>Notes the state of a channel from a time on. All others are taken to stay as they are until then, so add in order of time.</summary>
    /// <param name="isOn">Null when it is not known, such as after a lost connection.</param>
    public void Add(LogicChannel channel, double seconds, bool? isOn)
    {
        if (!Channels.Contains(channel)) throw new ArgumentException("The channel is not in this recording.", nameof(channel));
        CheckTime(seconds);
        Put(channel, seconds, isOn);
        End = seconds;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Says that nothing changed until a time.</summary>
    public void Advance(double seconds)
    {
        CheckTime(seconds);
        if (seconds == End) return;
        End = seconds;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Adds samples that were taken at a fixed pace, as from the trace of a controller. The lowest bit of each is the first channel.</summary>
    /// <param name="start">The time of the first sample.</param>
    public void AddSamples(double start, double samplesPerSecond, ReadOnlySpan<uint> samples)
    {
        if (!(samplesPerSecond > 0) || !double.IsFinite(samplesPerSecond)) throw new ArgumentOutOfRangeException(nameof(samplesPerSecond));
        if (Channels.Count > 32) throw new InvalidOperationException("A sample has room for 32 channels.");
        // The end of the last block, worked out in another way, can be a trace later.
        if (start < End && End - start < 0.01 / samplesPerSecond) start = End;
        CheckTime(start);
        if (samples.IsEmpty) return;
        for (var c = 0; c < Channels.Count; c++)
        {
            var channel = Channels[c];
            for (var i = 0; i < samples.Length; i++)
            {
                var isOn = (samples[i] >> c & 1) != 0;
                if (i == 0 || isOn != ((samples[i - 1] >> c & 1) != 0)) Put(channel, start + i / samplesPerSecond, isOn);
            }
        }
        End = start + samples.Length / samplesPerSecond;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        foreach (var channel in Channels) channel.Changes.Clear();
        End = double.NegativeInfinity;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void CheckTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < End) throw new ArgumentOutOfRangeException(nameof(seconds), seconds, $"The recording is already at {End} s. Add in order of time, or clear it first.");
    }

    private void Put(LogicChannel channel, double seconds, bool? isOn)
    {
        var changes = channel.Changes;
        // Two at the same moment: the last one counts.
        if (changes.Count > 0 && changes[^1].Time == seconds) changes.RemoveAt(changes.Count - 1);
        if (changes.Count > 0 && changes[^1].IsOn == isOn) return;
        changes.Add((seconds, isOn));
        // Seldom, as it moves all that stay.
        if (changes.Count >= 2 * _capacity) changes.RemoveRange(0, changes.Count - _capacity);
    }
}
