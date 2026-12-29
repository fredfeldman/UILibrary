using System.ComponentModel;
using System.Globalization;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum IoKind { DigitalInput, DigitalOutput, AnalogInput, AnalogOutput }

/// <summary>One input or output of a controller or module, for a <see cref="UiIoModule"/>. The app sets it from its data, on the UI thread.</summary>
public sealed class IoChannel : INotifyPropertyChanged
{
    private double _value = double.NaN;
    private bool _isForced;
    private string? _fault, _unit;
    private string _format = "0.##";

    /// <param name="terminal">As it is written on the module, such as "DI1".</param>
    /// <param name="name">What is wired to it, such as "-S1, door switch". Null for a spare one.</param>
    public IoChannel(IoKind kind, string terminal, string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(terminal);
        (Kind, Terminal, Name) = (kind, terminal, name);
    }

    public IoKind Kind { get; }
    public string Terminal { get; }
    public string? Name { get; }
    public bool IsDigital => Kind is IoKind.DigitalInput or IoKind.DigitalOutput;

    /// <summary>For a digital channel 0 is off, and anything else is on. NaN, the default, is no signal.</summary>
    public double Value { get => _value; set { if (!_value.Equals(value)) { _value = value; Tell(); } } }
    public string? Unit { get => _unit; set { if (_unit != value) { _unit = value; Tell(); } } }
    /// <summary>.NET number format of an analog value.</summary>
    public string Format { get => _format; set { if (_format != value) { _format = value; Tell(); } } }
    /// <summary>The controller holds the channel at a value, whatever the program or the sensor says. Set it from what the controller reports.</summary>
    public bool IsForced { get => _isForced; set { if (_isForced != value) { _isForced = value; Tell(); } } }
    /// <summary>What is wrong with the channel, such as "Broken wire". Null or empty when all is well.</summary>
    public string? Fault { get => _fault; set { if (_fault != value) { _fault = value; Tell(); } } }

    public bool HasSignal => double.IsFinite(Value);
    public bool HasFault => !string.IsNullOrEmpty(Fault);
    public bool IsOn => HasSignal && Value != 0;
    public string ValueText => !HasSignal ? UiTexts.Get("No signal") : IsDigital ? IsOn ? UiTexts.Get("On") : UiTexts.Get("Off") : $"{Value.ToString(Format, CultureInfo.CurrentCulture)} {Unit}".TrimEnd();
    /// <summary>The name. A fault stands before it, so that it is read first and never cut off.</summary>
    public string Detail => HasFault ? string.IsNullOrEmpty(Name) ? Fault! : $"{Fault}: {Name}" : string.IsNullOrEmpty(Name) ? UiTexts.Get("Spare") : Name;
    public Tone Tone => HasFault ? Tone.Danger : IsForced ? Tone.Warning : Tone.Success;
    public string Description => $"{Terminal}, {Detail}, {ValueText}" + (IsForced ? ", " + UiTexts.Get("forced") : "");

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Tell() => PropertyChanged?.Invoke(this, new(null));

    public override string ToString() => Description;
}

/// <summary>The channels of one kind.</summary>
public sealed record IoChannelGroup(IoKind Kind, IReadOnlyList<IoChannel> Channels)
{
    public string Title => Kind switch
    {
        IoKind.DigitalInput => UiTexts.Get("Digital inputs"), IoKind.DigitalOutput => UiTexts.Get("Digital outputs"), IoKind.AnalogInput => UiTexts.Get("Analog inputs"), _ => UiTexts.Get("Analog outputs"),
    };

    public override string ToString() => Title;
}
