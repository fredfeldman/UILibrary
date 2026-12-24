using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace UILibrary.Wpf.Instruments;

/// <summary>The levels of one measurement over a range of frequencies. They are copied, so the caller can use its array again.</summary>
public sealed class SpectrumSweep
{
    private readonly float[] _levels;

    /// <param name="low">Where the first level begins, in Hz.</param>
    /// <param name="high">Where the last level ends, in Hz.</param>
    /// <param name="levels">In dB or dBm, evenly spread from low to high.</param>
    /// <param name="time">When it was measured. Leave out for now.</param>
    public SpectrumSweep(double low, double high, ReadOnlySpan<float> levels, DateTime? time = null)
    {
        if (!(high > low) || !double.IsFinite(high - low)) throw new ArgumentException("The high frequency has to be above the low one.", nameof(high));
        if (levels.IsEmpty) throw new ArgumentException("A sweep needs at least one level.", nameof(levels));
        (Low, High, _levels, Time) = (low, high, levels.ToArray(), time ?? DateTime.Now);
    }

    public double Low { get; }
    public double High { get; }
    public DateTime Time { get; }
    public ReadOnlySpan<float> Levels => _levels;

    internal bool HasSameBins(SpectrumSweep other) => (Low, High, _levels.Length) == (other.Low, other.High, other._levels.Length);

    /// <summary>The level at a frequency, or NaN outside the sweep.</summary>
    public double LevelAt(double frequency) => frequency >= Low && frequency <= High
        ? _levels[Math.Min((int)((frequency - Low) / (High - Low) * _levels.Length), _levels.Length - 1)] : double.NaN;

    internal void Sample(double low, double high, Span<float> to) => Sample(_levels, low, high, to);

    /// <summary>One level per picture point. Where several fall on one point the strongest counts, so that no narrow signal is lost.</summary>
    internal void Sample(float[] levels, double low, double high, Span<float> to)
    {
        var perHz = levels.Length / (High - Low);
        var first = (low - Low) * perHz;
        var width = (high - low) * perHz / to.Length;
        for (var i = 0; i < to.Length; i++)
        {
            double from = first + i * width, until = from + width;
            if (!(until > 0) || !(from < levels.Length)) { to[i] = float.NaN; continue; }
            if (width <= 1)
            {
                // Fewer levels than points: a line from the middle of one to the middle of the next.
                var at = Math.Clamp((from + until) / 2 - 0.5, 0, levels.Length - 1);
                var left = (int)at;
                var right = Math.Min(left + 1, levels.Length - 1);
                to[i] = left == at || right == left ? levels[left] : (float)(levels[left] + (levels[right] - levels[left]) * (at - left));
                continue;
            }
            var strongest = float.NegativeInfinity;
            var end = Math.Min((int)Math.Ceiling(until), levels.Length);
            for (var bin = Math.Max((int)from, 0); bin < end; bin++) if (levels[bin] > strongest) strongest = levels[bin];
            to[i] = strongest;
        }
    }
}

/// <summary>What a receiver screen shares: the range in view, the tuned frequency, the filter and the sweeps. Give the same one to a <see cref="UiSpectrum"/>
/// and a <see cref="UiWaterfall"/>, and bind a <see cref="UiFrequencyReadout"/> or a <see cref="UiKnob"/> to <see cref="Frequency"/>. All frequencies are in Hz. Use it on the UI thread.</summary>
public sealed class SpectrumBand : INotifyPropertyChanged
{
    private double _center = 7_100_000, _span = 200_000, _frequency = 7_100_000, _step = 100, _filterLow = -3000, _filterHigh = 3000;
    private double _minimumFrequency, _maximumFrequency = 9_999_999_999, _minimumSpan = 100, _maximumSpan = double.PositiveInfinity;

    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary><see cref="Newest"/> has it.</summary>
    public event EventHandler? SweepAdded;

    /// <summary>The middle of the range in view.</summary>
    public double Center { get => _center; set => Set(ref _center, Math.Clamp(Finite(value), MinimumFrequency, MaximumFrequency)); }
    /// <summary>How wide the range in view is.</summary>
    public double Span { get => _span; set => Set(ref _span, Math.Clamp(Finite(value), MinimumSpan, Math.Max(MinimumSpan, MaximumSpan))); }
    public double Low => Center - Span / 2;
    public double High => Center + Span / 2;

    /// <summary>The tuned frequency. The view follows when it leaves the range.</summary>
    public double Frequency
    {
        get => _frequency;
        set
        {
            var next = Math.Clamp(Finite(value), MinimumFrequency, MaximumFrequency);
            if (next == _frequency) return;
            // Both are in place before anyone hears of either.
            var moves = next < Low || next > High;
            _frequency = next;
            if (moves) _center = next;
            Raise(nameof(Frequency));
            if (moves) Raise(nameof(Center));
        }
    }

    /// <summary>How far the wheel and the arrow keys tune, and what a click rounds to.</summary>
    public double Step { get => _step; set => Set(ref _step, Finite(value) > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), "The step has to be above 0.")); }

    /// <summary>The lower edge of the filter, from the tuned frequency. Below 0 for AM and the lower sideband.</summary>
    public double FilterLow => _filterLow;
    /// <summary>The upper edge of the filter, from the tuned frequency.</summary>
    public double FilterHigh => _filterHigh;

    public double MinimumFrequency { get => _minimumFrequency; set { Set(ref _minimumFrequency, Finite(value)); KeepInside(); } }
    public double MaximumFrequency { get => _maximumFrequency; set { Set(ref _maximumFrequency, Finite(value)); KeepInside(); } }
    public double MinimumSpan { get => _minimumSpan; set { Set(ref _minimumSpan, Finite(value) > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), "The span has to be above 0.")); KeepInside(); } }
    /// <summary>How far one can zoom out, such as the sample rate of the receiver.</summary>
    public double MaximumSpan { get => _maximumSpan; set { Set(ref _maximumSpan, value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), "The span has to be above 0.")); KeepInside(); } }

    /// <summary>The sweep that came last.</summary>
    public SpectrumSweep? Newest { get; private set; }

    /// <summary>Shows a new measurement. Several times a second is usual.</summary>
    public void Add(SpectrumSweep sweep)
    {
        ArgumentNullException.ThrowIfNull(sweep);
        Newest = sweep;
        SweepAdded?.Invoke(this, EventArgs.Empty);
    }

    public void SetFilter(double low, double high)
    {
        if (!(Finite(high) > Finite(low))) throw new ArgumentException("The upper edge has to be above the lower one.", nameof(high));
        if ((low, high) == (_filterLow, _filterHigh)) return;
        (_filterLow, _filterHigh) = (low, high);
        Raise(nameof(FilterLow));
        Raise(nameof(FilterHigh));
    }

    /// <summary>Tunes to the nearest whole step.</summary>
    public void TuneTo(double frequency) => Frequency = Math.Round(Finite(frequency) / Step) * Step;

    /// <summary>Tunes up, or down with a number below 0.</summary>
    public void TuneBy(int steps) => Frequency += steps * Step;

    /// <summary>Shows a smaller range with a factor above 1. The frequency given stays in its place on the screen.</summary>
    public void ZoomBy(double factor, double? around = null)
    {
        if (!(Finite(factor) > 0)) throw new ArgumentOutOfRangeException(nameof(factor), "The factor has to be above 0.");
        var at = around ?? Center;
        var old = Span;
        Span = old / factor;
        Center = at + (Center - at) * (Span / old);
    }

    /// <summary>A frequency as receivers show it, such as 7.100.000.</summary>
    public static string Text(double frequency) => Math.Round(frequency).ToString("#,0", Dots);

    private static readonly NumberFormatInfo Dots = new() { NumberGroupSeparator = "." };

    private void KeepInside()
    {
        if (MaximumFrequency < MinimumFrequency) return; // the other limit is still to come
        Span = Span;
        Center = Center;
        Frequency = Frequency;
    }

    private static double Finite(double value) => double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), "It has to be a number.");

    private void Set(ref double field, double value, [CallerMemberName] string? name = null)
    {
        if (field == value) return;
        field = value;
        Raise(name);
    }

    private void Raise(string? name) => PropertyChanged?.Invoke(this, new(name));
}
