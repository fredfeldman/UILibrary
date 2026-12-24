namespace UILibrary.Wpf.Instruments;

/// <summary>One input of a <see cref="UiScope"/>. It keeps the newest samples. All channels of a scope start at the same moment. Use it on the UI thread.</summary>
public sealed class ScopeChannel
{
    private readonly float[] _samples;
    private double _perDivision = 1, _position;
    private bool _isShown = true;

    /// <param name="capacity">How many samples are kept. The scope needs those of at least two screens.</param>
    public ScopeChannel(string name, double samplesPerSecond, int capacity = 1_000_000)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!(samplesPerSecond > 0) || !double.IsFinite(samplesPerSecond)) throw new ArgumentOutOfRangeException(nameof(samplesPerSecond));
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        (Name, SamplesPerSecond, _samples) = (name, samplesPerSecond, new float[capacity]);
    }

    public string Name { get; }
    public double SamplesPerSecond { get; }
    public string Unit { get; init; } = "V";

    /// <summary>What one division of the screen stands for, from bottom to top.</summary>
    public double PerDivision
    {
        get => _perDivision;
        set => Set(ref _perDivision, value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), "It has to be above 0."));
    }

    /// <summary>Where 0 lies, in divisions above the middle.</summary>
    public double Position { get => _position; set => Set(ref _position, double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value))); }
    public bool IsShown { get => _isShown; set => Set(ref _isShown, value); }

    /// <summary>All samples since the start, also those that are no longer kept.</summary>
    public long Count { get; private set; }
    internal long First => Math.Max(Count - _samples.Length, 0);
    internal double End => Count / SamplesPerSecond;
    internal double Start => First / SamplesPerSecond;
    internal float this[long index] => _samples[index % _samples.Length];

    public event EventHandler? Changed;

    public void Add(ReadOnlySpan<float> samples)
    {
        foreach (var sample in samples) _samples[Count++ % _samples.Length] = sample;
        if (!samples.IsEmpty) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        Count = 0;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Set<T>(ref T field, T value)
    {
        if (Equals(field, value)) return;
        field = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
