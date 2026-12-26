using System.ComponentModel;
using System.Numerics;

namespace UILibrary.Wpf.Instruments;

/// <summary>A voltage or a current as an arrow: its size, and its angle in degrees, counterclockwise from the right. NaN means no signal.</summary>
public sealed class Phasor(string name, double magnitude = double.NaN, double angle = double.NaN, bool isCurrent = false) : INotifyPropertyChanged
{
    private double _magnitude = magnitude, _angle = angle;

    public string Name { get; } = name;
    /// <summary>Currents have a scale of their own.</summary>
    public bool IsCurrent { get; } = isCurrent;
    public double Magnitude { get => _magnitude; set => Set(value, _angle); }
    public double Angle { get => _angle; set => Set(_magnitude, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets both in one step.</summary>
    public void Set(double magnitude, double angle)
    {
        if (_magnitude.Equals(magnitude) && _angle.Equals(angle)) return;
        (_magnitude, _angle) = (magnitude, angle);
        PropertyChanged?.Invoke(this, new(null));
    }

    internal bool HasSignal => double.IsFinite(_magnitude) && double.IsFinite(_angle) && _magnitude >= 0;
    internal Complex Value => Complex.FromPolarCoordinates(_magnitude, _angle * Math.PI / 180);

    /// <summary>More than -180 degrees, up to 180.</summary>
    internal static double Turn(double angle) => 180 - ((180 - angle) % 360 + 360) % 360;
}

/// <summary>Which phase comes after the first one.</summary>
public enum PhaseOrder { Unknown, Forward, Reverse }

/// <summary>What three phasors of a three-phase supply say together.</summary>
public static class ThreePhase
{
    private static readonly Complex Third = Complex.FromPolarCoordinates(1, 2 * Math.PI / 3);

    private static (double Positive, double Negative) Parts(Phasor a, Phasor b, Phasor c) =>
        ((a.Value + Third * b.Value + Third * Third * c.Value).Magnitude / 3, (a.Value + Third * Third * b.Value + Third * c.Value).Magnitude / 3);

    /// <summary>Forward when the second phase comes a third of a turn after the first. Unknown without a signal, or when neither order is clear.</summary>
    public static PhaseOrder Order(Phasor a, Phasor b, Phasor c)
    {
        if (!a.HasSignal || !b.HasSignal || !c.HasSignal) return PhaseOrder.Unknown;
        var (positive, negative) = Parts(a, b, c);
        return positive > negative * 1.5 ? PhaseOrder.Forward : negative > positive * 1.5 ? PhaseOrder.Reverse : PhaseOrder.Unknown;
    }

    /// <summary>The unbalance in percent: the negative-sequence part over the positive one, or the other way around in the reverse order. NaN when it is unknown.</summary>
    public static double Unbalance(Phasor a, Phasor b, Phasor c)
    {
        if (Order(a, b, c) is var order && order == PhaseOrder.Unknown) return double.NaN;
        var (positive, negative) = Parts(a, b, c);
        return order == PhaseOrder.Forward ? negative / positive * 100 : positive / negative * 100;
    }

    /// <summary>The cosine of the angle between a voltage and its current. Harmonics are not in it, and it is negative when the power flows back.</summary>
    public static double PowerFactor(Phasor voltage, Phasor current) =>
        voltage.HasSignal && current.HasSignal && voltage.Magnitude > 0 && current.Magnitude > 0 ? Math.Cos((voltage.Angle - current.Angle) * Math.PI / 180) : double.NaN;
}
