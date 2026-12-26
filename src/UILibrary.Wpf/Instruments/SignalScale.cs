using System.Globalization;

namespace UILibrary.Wpf.Instruments;

public enum SignalState
{
    None,
    Good,
    /// <summary>A little below the range, but still a measured value.</summary>
    Below,
    /// <summary>A little above the range, but still a measured value.</summary>
    Above,
    /// <summary>So low that it says nothing about the value, such as 0 mA of a 4 to 20 mA signal.</summary>
    FailedLow,
    /// <summary>So high that it says nothing about the value.</summary>
    FailedHigh,
}

/// <param name="Value">In the unit of the value. NaN when the signal says nothing about it.</param>
public readonly record struct SignalReading(double Value, SignalState State)
{
    public bool HasValue => double.IsFinite(Value);
}

/// <summary>
/// What an electrical signal means, such as 4 to 20 mA for 0 to 10 bar, or the resistance of a Pt100 for a temperature. It works both ways, and does not change.
/// </summary>
public abstract class SignalScale
{
    private protected SignalScale(string name, string signalUnit, string? unit, double valueLow, double valueHigh)
    {
        if (!double.IsFinite(valueLow) || !double.IsFinite(valueHigh) || valueLow == valueHigh) throw new ArgumentException("The range needs two different ends.");
        (Name, SignalUnit, Unit, ValueLow, ValueHigh) = (name, signalUnit, unit, valueLow, valueHigh);
    }

    /// <summary>For the user, such as "4–20 mA" or "Pt100".</summary>
    public string Name { get; }
    public string SignalUnit { get; }
    public string? Unit { get; }
    /// <summary>The value at <see cref="SignalLow"/>. It can be the larger one, for a signal that falls when the value rises.</summary>
    public double ValueLow { get; }
    public double ValueHigh { get; }
    public double SignalLow { get; private protected init; }
    public double SignalHigh { get; private protected init; }
    /// <summary>.NET number format of the value.</summary>
    public string Format { get; private protected init; } = "0.##";
    public string SignalFormat { get; private protected init; } = "0.###";

    /// <summary>What an analog input makes of <see cref="SignalLow"/>, such as 0. NaN, the default, for no such number.</summary>
    public double RawLow { get; private protected init; } = double.NaN;
    /// <summary>What an analog input makes of <see cref="SignalHigh"/>, such as 27648.</summary>
    public double RawHigh { get; private protected init; } = double.NaN;
    public bool HasRaw => double.IsFinite(RawLow) && double.IsFinite(RawHigh) && RawLow != RawHigh;

    /// <summary>Whether the range can be any, as for a transmitter. A sensor has its own curve.</summary>
    public bool IsLinear => this is Line;

    // ---- Kinds ----

    /// <param name="low">The value at the lower end of the signal, such as 0 bar.</param>
    public static SignalScale Linear(string signalUnit, double signalLow, double signalHigh, double low = 0, double high = 100, string? unit = "%", double rawLow = double.NaN, double rawHigh = double.NaN)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signalUnit);
        if (!(signalLow < signalHigh) || !double.IsFinite(signalLow) || !double.IsFinite(signalHigh)) throw new ArgumentException("The signal needs a lower and a higher end.");
        return new Line($"{Number(signalLow)}–{Number(signalHigh)} {signalUnit}", signalUnit, unit, low, high, signalLow, signalHigh, null) { RawLow = rawLow, RawHigh = rawHigh };
    }

    /// <summary>4 to 20 mA. From 3.8 to 20.5 mA it is a measured value, and at 3.6 mA and below or 21 mA and above it is a failure, as in NAMUR NE 43.</summary>
    /// <param name="rawLow">See <see cref="RawLow"/>.</param>
    public static SignalScale FourToTwenty(double low = 0, double high = 100, string? unit = "%", double rawLow = double.NaN, double rawHigh = double.NaN) =>
        new Line("4–20 mA", "mA", unit, low, high, 4, 20, (3.6, 3.8, 20.5, 21)) { RawLow = rawLow, RawHigh = rawHigh };

    /// <summary>A platinum sensor by the equation of IEC 60751, from -200 to 850 °C.</summary>
    /// <param name="ohmsAtZero">At 0 °C: 100 for a Pt100, 1000 for a Pt1000.</param>
    /// <param name="low">Where the range that is of interest begins. NaN for the lowest there is.</param>
    public static SignalScale Platinum(double ohmsAtZero = 100, double low = double.NaN, double high = double.NaN, bool fahrenheit = false)
    {
        if (!(ohmsAtZero > 0) || !double.IsFinite(ohmsAtZero)) throw new ArgumentOutOfRangeException(nameof(ohmsAtZero), ohmsAtZero, "The resistance has to be above 0.");
        return new Sensor("Pt" + Number(ohmsAtZero), "Ω", c => ohmsAtZero * PlatinumRatio(c), -200, 850, low, high, fahrenheit, true);
    }

    /// <summary>A thermocouple of the given type. See <see cref="Instruments.Thermocouple"/>.</summary>
    /// <param name="coldEnd">The temperature where its wires end, in the unit of the scale. NaN for 0 °C.</param>
    public static SignalScale Thermocouple(ThermocoupleType type, double low = double.NaN, double high = double.NaN, double coldEnd = double.NaN, bool fahrenheit = false)
    {
        var cold = Instruments.Thermocouple.Millivolts(type, double.IsNaN(coldEnd) ? 0 : fahrenheit ? ToCelsius(coldEnd) : coldEnd);
        if (double.IsNaN(cold)) throw new ArgumentOutOfRangeException(nameof(coldEnd), coldEnd, "The thermocouple does not go so far.");
        return new Sensor(UiTexts.Fill($"Type {type.ToString()}"), "mV", c => Instruments.Thermocouple.Millivolts(type, c) - cold,
            Instruments.Thermocouple.LowestClear(type), Instruments.Thermocouple.Maximum(type), low, high, fahrenheit, false);
    }

    /// <summary>The same signal for another range. Only for a linear scale.</summary>
    public SignalScale WithValues(double low, double high, string? unit) => this is Line line ? line.With(low, high, unit) : throw new InvalidOperationException("A sensor has its own curve.");

    // ---- Conversion ----

    public abstract SignalReading Read(double signal);
    /// <summary>The signal for a value. NaN for one that a sensor cannot have.</summary>
    public abstract double SignalFor(double value);

    /// <summary>Where a signal lies between its ends, in percent.</summary>
    public double PercentOf(double signal) => (signal - SignalLow) / (SignalHigh - SignalLow) * 100;
    /// <summary>What the analog input makes of a signal. NaN without <see cref="RawLow"/> and <see cref="RawHigh"/>.</summary>
    public double RawFor(double signal) => RawLow + (signal - SignalLow) / (SignalHigh - SignalLow) * (RawHigh - RawLow);
    public double SignalForRaw(double raw) => HasRaw ? SignalLow + (raw - RawLow) / (RawHigh - RawLow) * (SignalHigh - SignalLow) : double.NaN;

    public string ValueText(double value) => Words(value, Format, Unit);
    public string SignalText(double signal) => Words(signal, SignalFormat, SignalUnit);

    /// <summary>The state in words, such as "Broken wire".</summary>
    public string StateText(SignalState state) => state switch
    {
        SignalState.Good => UiTexts.Get("In the range"), SignalState.Below => UiTexts.Get("Below the range"), SignalState.Above => UiTexts.Get("Above the range"),
        SignalState.FailedLow => FailureText(false), SignalState.FailedHigh => FailureText(true), _ => UiTexts.Get("No signal"),
    };

    private protected abstract string FailureText(bool isHigh);

    public override string ToString() => IsLinear ? $"{Name}, {Number(ValueLow)}–{ValueText(ValueHigh)}" : Name;

    private static string Number(double value) => value.ToString("0.####", CultureInfo.CurrentCulture);
    private static string Words(double value, string format, string? unit) => double.IsFinite(value) ? $"{value.ToString(format, CultureInfo.CurrentCulture)} {unit}".TrimEnd() : "–";

    internal static double ToCelsius(double fahrenheit) => (fahrenheit - 32) / 1.8;

    /// <summary>The equation of Callendar and Van Dusen with the numbers of IEC 60751.</summary>
    private static double PlatinumRatio(double t) => 1 + t * (3.9083E-3 - 5.775E-7 * t) + (t < 0 ? -4.183E-12 * (t - 100) * t * t * t : 0);

    /// <summary>Where a rising function has a value. NaN when it is not between its ends.</summary>
    internal static double Solve(Func<double, double> rising, double low, double high, double wanted)
    {
        if (!(wanted >= rising(low) && wanted <= rising(high))) return double.NaN;
        // Each round halves what is left, so 60 are as exact as a number can be.
        for (var i = 0; i < 60; i++)
        {
            var middle = (low + high) / 2;
            if (rising(middle) < wanted) low = middle; else high = middle;
        }
        return (low + high) / 2;
    }

    private sealed class Line : SignalScale
    {
        private readonly (double FailLow, double Low, double High, double FailHigh)? _limits;

        public Line(string name, string signalUnit, string? unit, double low, double high, double signalLow, double signalHigh, (double, double, double, double)? limits) : base(name, signalUnit, unit, low, high) =>
            (SignalLow, SignalHigh, _limits) = (signalLow, signalHigh, limits);

        public Line With(double low, double high, string? unit) =>
            new(Name, SignalUnit, unit, low, high, SignalLow, SignalHigh, _limits) { Format = Format, SignalFormat = SignalFormat, RawLow = RawLow, RawHigh = RawHigh };

        public override SignalReading Read(double signal)
        {
            if (!double.IsFinite(signal)) return new(double.NaN, SignalState.None);
            if (signal <= _limits?.FailLow) return new(double.NaN, SignalState.FailedLow);
            if (signal >= _limits?.FailHigh) return new(double.NaN, SignalState.FailedHigh);
            // Without limits of its own a signal that is off by a trace is still good.
            var slack = (SignalHigh - SignalLow) / 200;
            return new(ValueLow + PercentOf(signal) / 100 * (ValueHigh - ValueLow),
                signal < (_limits?.Low ?? SignalLow - slack) ? SignalState.Below : signal > (_limits?.High ?? SignalHigh + slack) ? SignalState.Above : SignalState.Good);
        }

        public override double SignalFor(double value) => SignalLow + (value - ValueLow) / (ValueHigh - ValueLow) * (SignalHigh - SignalLow);

        private protected override string FailureText(bool isHigh) => isHigh ? UiTexts.Get("Failure, or a short circuit") : UiTexts.Get("Failure, or a broken wire");
    }

    private sealed class Sensor : SignalScale
    {
        private readonly Func<double, double> _signal; // for degrees Celsius
        private readonly double _lowest, _highest;
        private readonly bool _isFahrenheit, _isResistor;

        public Sensor(string name, string signalUnit, Func<double, double> signal, double lowest, double highest, double low, double high, bool fahrenheit, bool isResistor)
            : base(name, signalUnit, fahrenheit ? "°F" : "°C", double.IsNaN(low) ? Shown(lowest, fahrenheit) : low, double.IsNaN(high) ? Shown(highest, fahrenheit) : high)
        {
            (_signal, _lowest, _highest, _isFahrenheit, _isResistor) = (signal, lowest, highest, fahrenheit, isResistor);
            (SignalLow, SignalHigh) = (SignalFor(ValueLow), SignalFor(ValueHigh));
            if (!(ValueLow < ValueHigh) || double.IsNaN(SignalLow) || double.IsNaN(SignalHigh)) throw new ArgumentException($"{name} goes from {Shown(lowest, fahrenheit)} to {Shown(highest, fahrenheit)} {Unit}.");
            Format = "0.0";
        }

        private static double Shown(double celsius, bool fahrenheit) => fahrenheit ? celsius * 1.8 + 32 : celsius;

        public override SignalReading Read(double signal)
        {
            // An open resistor reads as infinite.
            if (double.IsNaN(signal)) return new(double.NaN, SignalState.None);
            var celsius = Solve(_signal, _lowest, _highest, signal);
            if (double.IsNaN(celsius)) return new(double.NaN, signal > _signal(_highest) ? SignalState.FailedHigh : SignalState.FailedLow);
            // A trace beyond the ends of the range comes from rounding.
            return new(Shown(celsius, _isFahrenheit), signal < SignalLow - 1e-6 ? SignalState.Below : signal > SignalHigh + 1e-6 ? SignalState.Above : SignalState.Good);
        }

        public override double SignalFor(double value)
        {
            var celsius = _isFahrenheit ? ToCelsius(value) : value;
            return celsius >= _lowest - 1e-9 && celsius <= _highest + 1e-9 ? _signal(Math.Clamp(celsius, _lowest, _highest)) : double.NaN;
        }

        private protected override string FailureText(bool isHigh) => _isResistor ? isHigh ? UiTexts.Get("Broken wire") : UiTexts.Get("Short circuit") : UiTexts.Get("Outside of what the sensor can have");
    }
}
