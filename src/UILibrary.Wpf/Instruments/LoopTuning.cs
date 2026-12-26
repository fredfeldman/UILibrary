using System.Numerics;
using System.Windows;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// The settings of a PI or PID controller in the standard form: output = gain × (off + the sum of off over the integral time + the derivative time × the speed of the measured value). A controller with another form needs other numbers.
/// </summary>
/// <param name="Gain">Above zero, in units of the output for each unit measured.</param>
/// <param name="IntegralTime">In seconds.</param>
/// <param name="DerivativeTime">In seconds. 0 for a PI controller.</param>
/// <param name="IsDirect">More output when the measured value is too high, as for cooling. Otherwise more output when it is too low, as for heating.</param>
public sealed record PidSettings(double Gain, double IntegralTime, double DerivativeTime = 0, bool IsDirect = false)
{
    public bool IsValid => double.IsFinite(Gain) && Gain > 0 && double.IsFinite(IntegralTime) && IntegralTime > 0 && double.IsFinite(DerivativeTime) && DerivativeTime >= 0;
}

/// <summary>The published ways to get settings from a <see cref="ProcessModel"/>.</summary>
public enum TuningRule
{
    /// <summary>S. Skogestad, "Simple analytic rules for model reduction and PID controller tuning", Journal of Process Control 13, 2003. Calm, and quick enough for most loops. Gives no derivative time for these processes.</summary>
    Simc,
    /// <summary>Lambda tuning, also called IMC: D. E. Rivera, M. Morari and S. Skogestad, "Internal Model Control. 4. PID Controller Design", Industrial and Engineering Chemistry Process Design and Development 25, 1986. You choose how fast it is.</summary>
    Lambda,
    /// <summary>G. H. Cohen and G. A. Coon, "Theoretical Consideration of Retarded Control", Transactions of the ASME 75, 1953. Quick, and swings.</summary>
    CohenCoon,
    /// <summary>The reaction curve of J. G. Ziegler and N. B. Nichols, "Optimum Settings for Automatic Controllers", Transactions of the ASME 64, 1942. Quick, and swings.</summary>
    ZieglerNichols,
}

/// <summary>Works out settings for a controller.</summary>
public static class LoopTuning
{
    /// <summary>
    /// The settings that a rule gives, or null when it has none: <see cref="TuningRule.Simc"/> with a derivative time, or the two old rules without a dead time.
    /// </summary>
    /// <param name="closedLoopTime">
    /// For the first two rules, how fast the loop has to be, as a time constant in seconds: longer is calmer. NaN takes the dead time for <see cref="TuningRule.Simc"/>, and the longer one of the time constant and three
    /// dead times for <see cref="TuningRule.Lambda"/>. With hardly any dead time it is a tenth of the time constant at least.
    /// </param>
    public static PidSettings? Propose(TuningRule rule, ProcessModel model, bool withDerivative = false, double closedLoopTime = double.NaN)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!model.IsValid) return null;
        double k = Math.Abs(model.Gain), t = model.TimeConstant, d = model.DeadTime, r = d / t;
        var wanted = closedLoopTime > 0 ? closedLoopTime : rule == TuningRule.Simc ? Math.Max(d, t / 10) : Math.Max(t, 3 * d);
        (double Gain, double Integral, double Derivative)? found = (rule, withDerivative) switch
        {
            (TuningRule.Simc, false) => (t / (k * (wanted + d)), Math.Min(t, 4 * (wanted + d)), 0),
            (TuningRule.Lambda, false) => (t / (k * (wanted + d)), t, 0),
            (TuningRule.Lambda, true) => ((t + d / 2) / (k * (wanted + d / 2)), t + d / 2, t * d / (2 * t + d)),
            (TuningRule.ZieglerNichols, false) when d > 0 => (0.9 / (k * r), d / 0.3, 0),
            (TuningRule.ZieglerNichols, true) when d > 0 => (1.2 / (k * r), 2 * d, d / 2),
            (TuningRule.CohenCoon, false) when d > 0 => ((0.9 + r / 12) / (k * r), d * (30 + 3 * r) / (9 + 20 * r), 0),
            (TuningRule.CohenCoon, true) when d > 0 => ((4 / 3.0 + r / 4) / (k * r), d * (32 + 6 * r) / (13 + 8 * r), 4 * d / (11 + 2 * r)),
            _ => null,
        };
        return found is { } f && new PidSettings(f.Gain, f.Integral, f.Derivative, model.Gain < 0) is { IsValid: true } settings ? settings : null;
    }

    public static string NameOf(TuningRule rule) => rule switch
    {
        TuningRule.Simc => "SIMC (Skogestad)", TuningRule.Lambda => "Lambda (IMC)", TuningRule.CohenCoon => "Cohen-Coon", _ => "Ziegler-Nichols",
    };
}

/// <summary>
/// What a loop would do, worked out from its model: the setpoint takes a step, and halfway the load does. Limits of the output, friction in the valve and noise are not in it, so a real loop does worse.
/// </summary>
public sealed class LoopResponse
{
    private const double DerivativeFilter = 0.1; // of the derivative time

    /// <param name="seconds">How long. NaN takes a time that suits the model, the same for all settings, so that they can be compared.</param>
    public LoopResponse(ProcessModel model, PidSettings settings, double seconds = double.NaN)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(settings);
        if (!model.IsValid || !settings.IsValid) throw new ArgumentException("The model and the settings need values.");
        Seconds = seconds > 0 ? seconds : 2 * (5 * model.TimeConstant + 12 * model.DeadTime);
        // More output has to bring the value back, and not further away.
        var fits = settings.IsDirect == model.Gain < 0;
        var isStable = Look(model, settings, out var sensitivity);
        IsStable = fits && isStable;
        Sensitivity = IsStable ? sensitivity : double.PositiveInfinity;
        Points = Run(model, settings, fits ? 1 : -1);
        if (!IsStable) return;
        var first = Points.Where(p => p.X <= Seconds / 2).ToList();
        Overshoot = Math.Max(first.Max(p => p.Y) - 100, 0);
        var last = first.FindLastIndex(p => Math.Abs(p.Y - 100) > 5);
        SettlingTime = last < first.Count - 1 ? first[last + 1].X : double.NaN;
    }

    public double Seconds { get; }
    /// <summary>The time in seconds, and the measured value in percent of the step. The load comes at half the time.</summary>
    public IReadOnlyList<Point> Points { get; }
    public bool IsStable { get; }
    /// <summary>How far it goes over the new setpoint, in percent of the step.</summary>
    public double Overshoot { get; } = double.NaN;
    /// <summary>Until the value stays within 5 % of the step, in seconds. NaN when it takes too long.</summary>
    public double SettlingTime { get; } = double.NaN;
    /// <summary>
    /// The maximum sensitivity Ms: how near the loop is to swinging on and on. From 1.2 to 2 is usual, and lower is calmer. The more of it, the less the process may change before the loop swings.
    /// </summary>
    public double Sensitivity { get; }

    /// <summary>Goes over the frequencies. The loop swings on when it still gives back as much as it gets, half a turn late.</summary>
    private static bool Look(ProcessModel model, PidSettings s, out double sensitivity)
    {
        double k = Math.Abs(model.Gain) * s.Gain, t = model.TimeConstant, d = model.DeadTime;
        sensitivity = 1;
        double slowest = 1e-3 / (t + d + s.IntegralTime), fastest = 1e3 / Math.Max(Math.Min(t, s.IntegralTime), d);
        if (d > 0) fastest = Math.Max(fastest, 30 / d);
        const int steps = 4000;
        for (var i = 0; i <= steps; i++)
        {
            var w = slowest * Math.Pow(fastest / slowest, i / (double)steps);
            var controller = 1 + 1 / new Complex(0, w * s.IntegralTime) + new Complex(0, w * s.DerivativeTime) / new Complex(1, w * s.DerivativeTime * DerivativeFilter);
            var size = k * controller.Magnitude / Math.Sqrt(1 + w * w * t * t);
            var turn = controller.Phase - w * d - Math.Atan(w * t);
            if (turn <= -Math.PI && size >= 1) return false;
            sensitivity = Math.Max(sensitivity, 1 / (1 + Complex.FromPolarCoordinates(size, turn)).Magnitude);
        }
        return true;
    }

    private List<Point> Run(ProcessModel model, PidSettings s, int sign)
    {
        double k = Math.Abs(model.Gain), t = model.TimeConstant, d = model.DeadTime;
        var step = new[] { t / 60, s.IntegralTime / 60, d > 0 ? d / 12 : double.MaxValue, s.DerivativeTime > 0 ? s.DerivativeTime * DerivativeFilter / 2 : double.MaxValue }.Min();
        var count = (int)Math.Clamp(Math.Ceiling(Seconds / step), 200, 40_000);
        step = Seconds / count;
        // The dead time is a queue of outputs.
        var late = new double[(int)Math.Round(d / step) + 1];
        double decay = Math.Exp(-step / t), filter = s.DerivativeTime > 0 ? 1 - Math.Exp(-step / (s.DerivativeTime * DerivativeFilter)) : 0;
        double value = 0, sum = 0, smooth = 0;
        var every = Math.Max(count / 400, 1);
        var points = new List<Point>(count / every + 2);
        for (var i = 0; i <= count; i++)
        {
            if (i % every == 0) points.Add(new(i * step, value * 100));
            var off = 1 - value;
            sum += off * step / s.IntegralTime;
            var speed = filter > 0 ? (value - smooth) / (s.DerivativeTime * DerivativeFilter) : 0;
            smooth += (value - smooth) * filter;
            late[i % late.Length] = sign * s.Gain * (off + sum - s.DerivativeTime * speed);
            var load = i > count / 2 ? 0.5 : 0;
            var target = k * late[(i + 1) % late.Length] + load;
            value = target + (value - target) * decay;
            if (Math.Abs(value) > 20) break; // it swings away
        }
        return points;
    }
}

/// <summary>Settings from one rule, or those the controller has now, with what the loop would do with them.</summary>
public sealed record TuningProposal(string Name, PidSettings Settings, LoopResponse Response, TuningRule? Rule = null)
{
    public string GainText => Settings.Gain.ToString("G3", System.Globalization.CultureInfo.CurrentCulture);
    public string IntegralText => Time(Settings.IntegralTime);
    public string DerivativeText => Settings.DerivativeTime > 0 ? Time(Settings.DerivativeTime) : "—";
    public string OvershootText => double.IsFinite(Response.Overshoot) ? $"{Response.Overshoot:0} %" : "—";
    public string SettlingText => double.IsFinite(Response.SettlingTime) ? Time(Response.SettlingTime) : "—";
    public string BehaviorText => !Response.IsStable ? UiTexts.Get("Swings on and on") : Response.Sensitivity <= 1.7 ? UiTexts.Get("Calm") : Response.Sensitivity <= 2 ? UiTexts.Get("Lively") : UiTexts.Get("Nervous");
    public Controls.Tone Tone => !Response.IsStable ? Controls.Tone.Danger : Response.Sensitivity <= 2 ? Controls.Tone.Success : Controls.Tone.Warning;
    public string Description => UiTexts.Fill($"{Name}: gain {GainText}, integral time {IntegralText}, derivative time {DerivativeText}, overshoot {OvershootText}, settled after {SettlingText}, {BehaviorText}");

    internal static string Time(double seconds) => seconds < 600 ? $"{(seconds < 10 ? Math.Round(seconds, 1) : Math.Round(seconds)).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)} s" : $"{(seconds / 60).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)} min";

    public override string ToString() => Description;
}
