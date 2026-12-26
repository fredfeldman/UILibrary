using System.ComponentModel;
using System.Globalization;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum TestResult { Open, Passed, Failed }

/// <summary>One step of a <see cref="LoopTest"/>: what is put in, what should come out, and what came out.</summary>
public sealed class LoopPoint : INotifyPropertyChanged
{
    private readonly LoopTest _test;
    private double _measured = double.NaN;

    internal LoopPoint(LoopTest test, double percent)
    {
        (_test, Percent) = (test, percent);
        if (test.IsDigital) { Applied = Expected = percent == 0 ? 0 : 1; return; }
        var scale = test.Scale!;
        var value = scale.ValueLow + percent / 100 * (scale.ValueHigh - scale.ValueLow);
        (Applied, Expected) = test.IsOutput ? (value, scale.SignalFor(value)) : (scale.SignalFor(value), value);
    }

    /// <summary>Of the range of the value.</summary>
    public double Percent { get; }
    /// <summary>What the tester sets: the signal of an input, or the value of an output. 0 or 1 for a digital one.</summary>
    public double Applied { get; }
    /// <summary>What should be read then: the value of an input, or the signal of an output.</summary>
    public double Expected { get; }

    /// <summary>What was read, in the unit of <see cref="Expected"/>. NaN, the default, for not yet. A change takes away who signed the test.</summary>
    public double Measured
    {
        get => _measured;
        set
        {
            if (double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), value, "It is a number, or NaN for none.");
            if (_measured.Equals(value)) return;
            _measured = value;
            PropertyChanged?.Invoke(this, new(null));
            _test.OnMeasured();
        }
    }

    /// <summary>In percent of the range of what is read. NaN for a digital one, and while nothing was read.</summary>
    public double Error => _test.IsDigital ? double.NaN : (Measured - Expected) / _test.Span * 100;

    public TestResult Result => double.IsNaN(Measured) ? TestResult.Open
        : (_test.IsDigital ? Measured != 0 == (Expected != 0) : Math.Abs(Error) <= _test.Tolerance + 1e-9) ? TestResult.Passed : TestResult.Failed;

    public bool IsDigital => _test.IsDigital;
    /// <summary>The next one to be measured.</summary>
    public bool IsNext => _test.Next == this;
    public string Unit => _test.IsDigital ? "" : (_test.IsOutput ? _test.Scale!.SignalUnit : _test.Scale!.Unit) ?? "";
    public string AppliedText => _test.TextOf(Applied, !_test.IsOutput);
    public string ExpectedText => _test.TextOf(Expected, _test.IsOutput);
    public string MeasuredText => double.IsNaN(Measured) ? "" : _test.TextOf(Measured, _test.IsOutput);
    public string ErrorText => double.IsNaN(Error) ? "" : Error.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture) + " %";
    public string ResultText => LoopTest.TextOf(Result);
    public Tone Tone => LoopTest.ToneOf(Result);

    /// <summary>For a number field: empty while nothing was read.</summary>
    public decimal? MeasuredNumber
    {
        get => double.IsNaN(Measured) || Math.Abs(Measured) > 1e12 ? null : Math.Round((decimal)Measured, 6) / 1.000000m;
        set => Measured = value is { } number ? (double)number : double.NaN;
    }

    /// <summary>For a list of nothing, Off and On: 0, 1 or 2.</summary>
    public int MeasuredChoice
    {
        get => double.IsNaN(Measured) ? 0 : Measured == 0 ? 1 : 2;
        set => Measured = value is 1 or 2 ? value - 1 : double.NaN;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    internal void Tell() => PropertyChanged?.Invoke(this, new(null));

    public override string ToString() => string.Join(", ", new[] { AppliedText, UiTexts.Fill($"wanted {ExpectedText}"), MeasuredText.Length == 0 ? "" : UiTexts.Fill($"measured {MeasuredText}"), ResultText }.Where(t => t.Length > 0));
}

/// <summary>
/// The test of one input or output from the terminal to the screen: known signals go in at a few points, and what is read is compared. Use it on the UI thread.
/// </summary>
public sealed class LoopTest : INotifyPropertyChanged
{
    private double _reading = double.NaN, _tolerance = 0.5;
    private string? _note;
    private bool _isSilent;

    /// <param name="name">The tag of the loop, such as "PT-101".</param>
    /// <param name="scale">For an analog one. Not for a digital one.</param>
    /// <param name="percents">Where to test. 0, 25, 50, 75 and 100 when left out. For hysteresis go down again too: 0, 50, 100, 50, 0.</param>
    public LoopTest(IoKind kind, string name, SignalScale? scale = null, IEnumerable<double>? percents = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Kind, Name, Scale) = (kind, name, scale);
        if (IsDigital != scale is null) throw new ArgumentException(IsDigital ? "A digital signal has no scale." : "An analog signal needs a scale.", nameof(scale));
        var steps = IsDigital ? percents ?? [0, 100] : percents ?? [0, 25, 50, 75, 100];
        Points = [.. steps.Select(p => double.IsFinite(p) && p is >= 0 and <= 100 ? new LoopPoint(this, p) : throw new ArgumentOutOfRangeException(nameof(percents), p, "The points are from 0 to 100 %."))];
        if (Points.Count == 0) throw new ArgumentException("A test needs a point.", nameof(percents));
    }

    public IoKind Kind { get; }
    public string Name { get; }
    /// <summary>More about it, such as "Suction pressure, -A1 AI3".</summary>
    public string? Detail { get; init; }
    public SignalScale? Scale { get; }
    public bool IsDigital => Kind is IoKind.DigitalInput or IoKind.DigitalOutput;
    public bool IsOutput => Kind is IoKind.DigitalOutput or IoKind.AnalogOutput;
    public IReadOnlyList<LoopPoint> Points { get; }

    /// <summary>How far a reading may be off, in percent of the range. 0.5 by default. Use what the maker of the sensor and the module promise together.</summary>
    public double Tolerance
    {
        get => _tolerance;
        set
        {
            if (!(value >= 0) || !double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), value, "The tolerance is not negative.");
            if (_tolerance == value) return;
            _tolerance = value;
            OnMeasured();
            foreach (var point in Points) point.Tell();
        }
    }

    public string? Note { get => _note; set { if (_note != value) { _note = value; Tell(); } } }

    /// <summary>What is read now, for <see cref="Take"/>. NaN, the default, when the app does not know: the tester types it then.</summary>
    public double Reading { get => _reading; set { if (!_reading.Equals(value)) { _reading = value; Tell(); } } }
    public bool HasReading => double.IsFinite(Reading);
    public string ReadingText => HasReading ? TextOf(Reading, IsOutput) : "";

    /// <summary>The first point without a reading. Null when all have one.</summary>
    public LoopPoint? Next => Points.FirstOrDefault(p => p.Result == TestResult.Open);

    /// <summary>Failed as soon as one point failed. Passed when all did.</summary>
    public TestResult Result => Points.Any(p => p.Result == TestResult.Failed) ? TestResult.Failed : Next is null ? TestResult.Passed : TestResult.Open;
    public string ResultText => Result == TestResult.Open ? UiTexts.Fill($"{Points.Count(p => p.Result != TestResult.Open)} of {Points.Count} tested") : TextOf(Result);
    public Tone Tone => ToneOf(Result);

    /// <summary>Who signed the test. Null while nobody did.</summary>
    public string? TestedBy { get; private set; }
    public DateTime? TestedAt { get; private set; }
    public bool IsFinished => TestedBy is not null;
    public string FinishedText => IsFinished ? $"{TestedBy}, {TestedAt!.Value.ToString("g", CultureInfo.CurrentCulture)}" : "";

    /// <summary>Takes <see cref="Reading"/> for the next point. False without a reading, or when all points have one.</summary>
    public bool Take()
    {
        if (!HasReading || Next is not { } next) return false;
        next.Measured = Reading;
        return true;
    }

    /// <summary>Signs the test. Every point has to have a reading; a failed test can be signed too.</summary>
    /// <param name="at">Now when left out. For a test that was stored.</param>
    public void Finish(string by, DateTime? at = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(by);
        if (Next is not null) throw new InvalidOperationException("Some points have no reading yet.");
        (TestedBy, TestedAt) = (by.Trim(), at ?? DateTime.Now);
        Tell();
    }

    /// <summary>Forgets all readings, to test again.</summary>
    public void Clear()
    {
        _isSilent = true;
        try { foreach (var point in Points) point.Measured = double.NaN; }
        finally { _isSilent = false; }
        OnMeasured();
    }

    internal double Span => IsOutput ? Math.Abs(Scale!.SignalFor(Scale.ValueHigh) - Scale.SignalFor(Scale.ValueLow)) : Math.Abs(Scale!.ValueHigh - Scale.ValueLow);

    internal string TextOf(double number, bool isSignal) => IsDigital ? number == 0 ? UiTexts.Get("Off") : UiTexts.Get("On") : isSignal ? Scale!.SignalText(number) : Scale!.ValueText(number);
    internal static string TextOf(TestResult result) => result switch { TestResult.Passed => UiTexts.Get("Passed"), TestResult.Failed => UiTexts.Get("Failed"), _ => UiTexts.Get("Not tested") };
    internal static Tone ToneOf(TestResult result) => result switch { TestResult.Passed => Tone.Success, TestResult.Failed => Tone.Danger, _ => Tone.Neutral };

    internal void OnMeasured()
    {
        // What somebody signed was another result.
        (TestedBy, TestedAt) = (null, null);
        if (_isSilent) return;
        foreach (var point in Points) point.Tell(); // which one is next
        Tell();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Tell() => PropertyChanged?.Invoke(this, new(null));

    public override string ToString() => $"{Name}, {ResultText}";
}
