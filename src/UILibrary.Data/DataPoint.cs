using System.ComponentModel;
using System.Globalization;

namespace UILibrary.Data;

/// <summary>A live value of a <see cref="PointSource"/>. It says when there is no signal, and never keeps showing an old value as if it were new.</summary>
public sealed class DataPoint : INotifyPropertyChanged
{
    internal const string NotRead = "Not read yet";

    internal DataPoint(PointDefinition definition, object target) => (Definition, Target) = (definition, target);

    /// <summary>The address as the connection understands it.</summary>
    internal object Target { get; }

    /// <summary>Set after a write, so that the new value shows soon also when the point is seldom read.</summary>
    internal volatile bool ReadSoon;

    public PointDefinition Definition { get; }
    public string Name => Definition.Name;
    public string? Unit => Definition.Unit;

    /// <summary>The value now. <see cref="double.NaN"/> without a signal.</summary>
    public double Value { get; private set; } = double.NaN;
    public bool HasSignal => !double.IsNaN(Value);
    /// <summary>For a state: whether it is anything but 0. False without a signal, so look at <see cref="HasSignal"/> too.</summary>
    public bool IsOn => HasSignal && Value != 0;
    /// <summary>Why there is no signal, or null.</summary>
    public string? Error { get; private set; } = NotRead;
    /// <summary>Local time of the last good value, or null.</summary>
    public DateTime? Time { get; private set; }

    /// <summary>The name of the value among the <see cref="PointDefinition.States"/>. Null when it has none.</summary>
    public string? StateName => Definition.States is { } states && Value == Math.Round(Value) && Math.Abs(Value) <= int.MaxValue ? states.GetValueOrDefault((int)Value) : null;

    /// <summary>The value with its unit, the name of the state, or "No signal".</summary>
    public string ValueText => StateName is { Length: > 0 } state ? state : HasSignal ? $"{Value.ToString(Definition.Format, CultureInfo.CurrentCulture)} {Unit}".TrimEnd() : "No signal";

    public event PropertyChangedEventHandler? PropertyChanged;

    public override string ToString() => $"{Name}: {ValueText}";

    internal void Set(PointReading reading, DateTime time)
    {
        var value = reading.Error is null ? reading.Value * Definition.Scale + Definition.Offset : double.NaN;
        var error = reading.Error;
        if (error is null && !double.IsFinite(value)) (value, error) = (double.NaN, "The device sends no number");
        var changed = !value.Equals(Value);
        var newError = error != Error;
        (Value, Error) = (value, error);
        if (changed) foreach (var name in new[] { nameof(Value), nameof(StateName), nameof(ValueText), nameof(HasSignal), nameof(IsOn) }) Raise(name);
        if (newError) Raise(nameof(Error));
        if (error is not null) return;
        Time = time;
        Raise(nameof(Time));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new(name));
}
