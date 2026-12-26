using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum ControllerMode
{
    /// <summary>The operator sets the output.</summary>
    Manual,
    /// <summary>The controller sets the output, to bring the measured value to the setpoint.</summary>
    Auto,
}

/// <summary>Front of one control loop: measured value with setpoint, output, and Auto or Manual. It shows and asks; the controlling is done elsewhere.</summary>
[TemplatePart(Name = "PART_Auto", Type = typeof(ToggleButton))]
[TemplatePart(Name = "PART_Manual", Type = typeof(ToggleButton))]
[TemplatePart(Name = "PART_Setpoint", Type = typeof(UiNumericField))]
public class UiFaceplate : Control
{
    static UiFaceplate() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiFaceplate), new FrameworkPropertyMetadata(typeof(UiFaceplate)));

    private static DependencyProperty Add<T>(string name, T value, bool twoWay = false) => DependencyProperty.Register(name, typeof(T), typeof(UiFaceplate),
        new FrameworkPropertyMetadata(value, twoWay ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : 0, (d, _) => ((UiFaceplate)d).Update()));

    public static readonly DependencyProperty LabelProperty = Add<string?>(nameof(Label), null);
    public static readonly DependencyProperty MeasuredProperty = Add(nameof(Measured), double.NaN);
    public static readonly DependencyProperty SetpointProperty = Add(nameof(Setpoint), 0.0, true);
    public static readonly DependencyProperty OutputProperty = Add(nameof(Output), 0.0, true);
    public static readonly DependencyProperty ModeProperty = Add(nameof(Mode), ControllerMode.Auto, true);
    public static readonly DependencyProperty MinimumProperty = Add(nameof(Minimum), 0.0);
    public static readonly DependencyProperty MaximumProperty = Add(nameof(Maximum), 100.0);
    public static readonly DependencyProperty LowLimitProperty = Add(nameof(LowLimit), double.NaN, true);
    public static readonly DependencyProperty HighLimitProperty = Add(nameof(HighLimit), double.NaN, true);
    public static readonly DependencyProperty StepProperty = Add(nameof(Step), 1.0);
    public static readonly DependencyProperty UnitProperty = Add<string?>(nameof(Unit), null);
    public static readonly DependencyProperty FormatProperty = Add(nameof(Format), "0.0");
    public static readonly DependencyProperty IsReadOnlyProperty = Add(nameof(IsReadOnly), false);

    private static readonly DependencyPropertyKey DeviationTextKey = DependencyProperty.RegisterReadOnly(nameof(DeviationText), typeof(string), typeof(UiFaceplate), new PropertyMetadata(""));
    public static readonly DependencyProperty DeviationTextProperty = DeviationTextKey.DependencyProperty;

    private ToggleButton? _auto, _manual;
    private UiNumericField? _setpoint;

    /// <summary>The name of the loop, such as "Cold room 1".</summary>
    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    /// <summary>NaN for no signal.</summary>
    public double Measured { get => (double)GetValue(MeasuredProperty); set => SetValue(MeasuredProperty, value); }
    public double Setpoint { get => (double)GetValue(SetpointProperty); set => SetValue(SetpointProperty, value); }
    /// <summary>In percent. Only in Manual can it be changed here.</summary>
    public double Output { get => (double)GetValue(OutputProperty); set => SetValue(OutputProperty, value); }
    public ControllerMode Mode { get => (ControllerMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    /// <summary>Start of the scale of the measured value.</summary>
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double LowLimit { get => (double)GetValue(LowLimitProperty); set => SetValue(LowLimitProperty, value); }
    public double HighLimit { get => (double)GetValue(HighLimitProperty); set => SetValue(HighLimitProperty, value); }
    /// <summary>What a drag of the setpoint rounds to.</summary>
    public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    /// <summary>The measured value less the setpoint, in words.</summary>
    public string DeviationText => (string)GetValue(DeviationTextProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        (_auto, _manual) = (GetTemplateChild("PART_Auto") as ToggleButton, GetTemplateChild("PART_Manual") as ToggleButton);
        _setpoint = GetTemplateChild("PART_Setpoint") as UiNumericField;
        // Not Click, which does not come when an assistive tool pushes the button.
        foreach (var (button, mode) in new[] { (_auto, ControllerMode.Auto), (_manual, ControllerMode.Manual) })
        {
            if (button is null) continue;
            button.Checked += (_, _) => Switch(mode);
            button.Unchecked += (_, _) => Update(); // pushed again: it stays on
        }
        Update();
    }

    private void Switch(ControllerMode mode)
    {
        if (!IsReadOnly && Mode != mode) SetCurrentValue(ModeProperty, mode);
        Update();
    }

    private void Update()
    {
        if (_auto is not null) _auto.IsChecked = Mode == ControllerMode.Auto;
        if (_manual is not null) _manual.IsChecked = Mode == ControllerMode.Manual;
        if (_setpoint is not null)
        {
            double low = double.IsNaN(LowLimit) ? Minimum : Math.Max(LowLimit, Minimum), high = double.IsNaN(HighLimit) ? Maximum : Math.Min(HighLimit, Maximum);
            // A setpoint that the machine has outside the limits is shown as it is.
            if (double.IsFinite(Setpoint)) (low, high) = (Math.Min(low, Setpoint), Math.Max(high, Setpoint));
            (_setpoint.Minimum, _setpoint.Maximum) = (Number(low), Number(high));
        }
        var off = Measured - Setpoint;
        SetValue(DeviationTextKey, double.IsFinite(off) ? $"{off.ToString($"+{Format};−{Format};{Format}", CultureInfo.CurrentCulture)} {Unit}".Trim() : UiTexts.Get("No signal"));

        static decimal? Number(double value) => (decimal?)DoubleToDecimal.Instance.Convert(value, typeof(decimal?), null, CultureInfo.InvariantCulture);
    }
}

/// <summary>Between the double of an instrument and the decimal of a number field.</summary>
internal sealed class DoubleToDecimal : IValueConverter
{
    public static DoubleToDecimal Instance { get; } = new();
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is double d && Math.Abs(d) < 1e15 ? (decimal)d : null;
    // An emptied field changes nothing.
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is decimal d ? (double)d : Binding.DoNothing;
}
