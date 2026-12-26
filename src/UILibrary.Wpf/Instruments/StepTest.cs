namespace UILibrary.Wpf.Instruments;

/// <summary>One moment of a step test.</summary>
/// <param name="Seconds">From any start.</param>
/// <param name="Output">Of the controller, such as the valve in percent. It keeps this value until the next sample.</param>
/// <param name="Measured">Such as the room temperature.</param>
public readonly record struct TuningSample(double Seconds, double Output, double Measured);

/// <summary>
/// How a process answers: after the dead time it goes to its new value, fast at first and then slower. Many heating, cooling, flow and pressure loops are close to this. A tank level that rises on and on is not.
/// </summary>
/// <param name="Gain">How much the measured value changes in the end, for each unit of the output. Below zero for cooling: more output, less temperature.</param>
/// <param name="TimeConstant">In seconds: after it, 63 % of the change is done.</param>
/// <param name="DeadTime">In seconds, before anything happens.</param>
public sealed record ProcessModel(double Gain, double TimeConstant, double DeadTime)
{
    public bool IsValid => double.IsFinite(Gain) && Gain != 0 && double.IsFinite(TimeConstant) && TimeConstant > 0 && double.IsFinite(DeadTime) && DeadTime >= 0;
}

/// <summary>
/// A test in which the controller is in manual, everything stands still, and the output takes one step. It finds the <see cref="ProcessModel"/> that comes closest to what was measured, by least squares.
/// </summary>
public sealed class StepTest
{
    private const int MostSamples = 400;
    private readonly (double At, double Change)[] _changes = [];

    /// <param name="samples">In the order of their time, from a little before the step until the value stands still again. Those without a signal are left out.</param>
    public StepTest(IEnumerable<TuningSample> samples)
    {
        Samples = [.. samples.Where(s => double.IsFinite(s.Seconds) && double.IsFinite(s.Output) && double.IsFinite(s.Measured))];
        if (Samples.Zip(Samples.Skip(1)).Any(p => p.Second.Seconds < p.First.Seconds)) throw new ArgumentException("The samples are not in the order of their time.", nameof(samples));
        _changes = [.. Samples.Zip(Samples.Skip(1)).Where(p => p.Second.Output != p.First.Output).Select(p => (p.Second.Seconds, p.Second.Output - p.First.Output))];
        if (Samples.Count < 10 || _changes.Length == 0) return;
        var every = (Samples.Count + MostSamples - 1) / MostSamples;
        TuningSample[] used = [.. Samples.Where((_, i) => i % every == 0)];
        var span = used[^1].Seconds - _changes[0].At;
        var mean = used.Average(s => s.Measured);
        var spread = used.Sum(s => (s.Measured - mean) * (s.Measured - mean));
        if (!(span > 0) || !(spread > 0)) return;

        // A wide search first, and then closer and closer around the best.
        double least = span / 1000, most = span * 3;
        var best = (Error: double.PositiveInfinity, Gain: 0.0, Start: 0.0, Time: 0.0, Dead: 0.0);
        const int wide = 24;
        for (var i = 0; i <= wide; i++)
            for (var j = 0; j <= wide; j++) Try(least * Math.Pow(most / least, i / (double)wide), span * 0.8 * j / wide);
        double factor = Math.Pow(most / least, 1.0 / wide), reach = span * 0.8 / wide;
        for (var round = 0; round < 14; round++)
        {
            var (time, dead) = (best.Time, best.Dead);
            for (var i = -2; i <= 2; i++)
                for (var j = -2; j <= 2; j++) Try(Math.Clamp(time * Math.Pow(factor, i / 2.0), least, most), Math.Clamp(dead + reach * j / 2, 0, span * 0.9));
            (factor, reach) = (Math.Pow(factor, 0.6), reach * 0.6);
        }
        var model = new ProcessModel(best.Gain, best.Time, best.Dead);
        if (!model.IsValid) return;
        (Model, StartValue, Fit) = (model, best.Start, Math.Max(1 - best.Error / spread, 0));
        IsLongEnough = span >= best.Dead + 2 * best.Time;

        // For each pair of times, the gain and the start follow from a straight line.
        void Try(double time, double dead)
        {
            var shape = Shape(used, time, dead);
            double n = used.Length, sx = 0, sy = 0, sxx = 0, sxy = 0;
            for (var i = 0; i < shape.Length; i++)
            {
                var (x, y) = (shape[i], used[i].Measured - mean);
                (sx, sy, sxx, sxy) = (sx + x, sy + y, sxx + x * x, sxy + x * y);
            }
            var under = n * sxx - sx * sx;
            if (!(under > 1e-12 * n * sxx)) return;
            var gain = (n * sxy - sx * sy) / under;
            var start = (sy - gain * sx) / n;
            double error = 0;
            for (var i = 0; i < shape.Length; i++) error += Math.Pow(used[i].Measured - mean - start - gain * shape[i], 2);
            if (error < best.Error) best = (error, gain, start + mean, time, dead);
        }
    }

    public IReadOnlyList<TuningSample> Samples { get; }
    /// <summary>Null when the output did not change, or nothing came of it.</summary>
    public ProcessModel? Model { get; }
    /// <summary>The measured value before the step.</summary>
    public double StartValue { get; } = double.NaN;
    /// <summary>From 0 to 1: how much of what happened the model explains. Below 0.9 the test is not good enough: something else moved the value, or the process is of another kind.</summary>
    public double Fit { get; }
    /// <summary>Whether the test went on until the value had nearly reached its end. Before that, the gain and the time constant are guesses.</summary>
    public bool IsLongEnough { get; }
    /// <summary>Whether proposals from this test are worth trying.</summary>
    public bool IsGood => Model is not null && IsLongEnough && Fit >= 0.9;

    /// <summary>What the model says at the time of each sample.</summary>
    public IReadOnlyList<double> Modelled() => Model is { } m ? [.. Shape([.. Samples], m.TimeConstant, m.DeadTime).Select(x => StartValue + m.Gain * x)] : [];

    /// <summary>The answer to the changes of the output, for a gain of 1.</summary>
    private double[] Shape(TuningSample[] samples, double time, double dead)
    {
        var result = new double[samples.Length];
        double state = 0, target = 0, now = double.NegativeInfinity;
        var next = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            for (; next < _changes.Length && _changes[next].At + dead <= samples[i].Seconds; next++)
            {
                Go(_changes[next].At + dead);
                target += _changes[next].Change;
            }
            Go(samples[i].Seconds);
            result[i] = state;
        }
        return result;

        void Go(double to)
        {
            if (to > now) state = target + (state - target) * Math.Exp((now - to) / time);
            now = to;
        }
    }
}

/// <summary>Collects the samples of a step test while it runs. Use it on the UI thread.</summary>
public sealed class StepRecorder
{
    private readonly List<TuningSample> _samples = [];
    private DateTime _start;

    public IReadOnlyList<TuningSample> Samples => _samples;

    /// <summary>Values without a signal, and a time that goes back, are left out.</summary>
    public void Add(DateTime time, double output, double measured)
    {
        if (!double.IsFinite(output) || !double.IsFinite(measured)) return;
        if (_samples.Count == 0) _start = time;
        var seconds = (time - _start).TotalSeconds;
        if (_samples.Count == 0 || seconds > _samples[^1].Seconds) _samples.Add(new(seconds, output, measured));
    }

    public void Clear() => _samples.Clear();
    /// <summary>What is known so far.</summary>
    public StepTest ToTest() => new(_samples);
}
