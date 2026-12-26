using System.Windows;
using System.Windows.Controls;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// Converts between an electrical signal and what it means: type the current, voltage or resistance, the value, the percent, or the number of the analog input, and the others follow. For commissioning, next to a multimeter.
/// </summary>
[TemplatePart(Name = "PART_Signal", Type = typeof(UiNumericField))]
[TemplatePart(Name = "PART_Value", Type = typeof(UiNumericField))]
[TemplatePart(Name = "PART_Percent", Type = typeof(UiNumericField))]
[TemplatePart(Name = "PART_Raw", Type = typeof(UiNumericField))]
[TemplatePart(Name = "PART_Low", Type = typeof(UiNumericField))]
[TemplatePart(Name = "PART_High", Type = typeof(UiNumericField))]
public class UiSignalConverter : Control
{
    private static readonly DependencyPropertyKey StateTextKey = DependencyProperty.RegisterReadOnly(nameof(StateText), typeof(string), typeof(UiSignalConverter), new PropertyMetadata(""));
    private static readonly DependencyPropertyKey StateToneKey = DependencyProperty.RegisterReadOnly(nameof(StateTone), typeof(Tone), typeof(UiSignalConverter), new PropertyMetadata(Tone.Neutral));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(UiSignalConverter), new PropertyMetadata(null));
    public static readonly DependencyProperty ScalesProperty = DependencyProperty.Register(nameof(Scales), typeof(IReadOnlyList<SignalScale>), typeof(UiSignalConverter), new PropertyMetadata(null, (d, _) => ((UiSignalConverter)d).OnScales()));
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(nameof(Scale), typeof(SignalScale), typeof(UiSignalConverter),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((UiSignalConverter)d).OnScale((SignalScale?)e.OldValue)));
    public static readonly DependencyProperty SignalProperty = DependencyProperty.Register(nameof(Signal), typeof(double), typeof(UiSignalConverter),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiSignalConverter)d).Show()));
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(UiSignalConverter), new PropertyMetadata(false));
    public static readonly DependencyProperty StateTextProperty = StateTextKey.DependencyProperty;
    public static readonly DependencyProperty StateToneProperty = StateToneKey.DependencyProperty;

    private UiNumericField? _signal, _value, _percent, _raw, _low, _high;
    private bool _isShowing;

    static UiSignalConverter()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiSignalConverter), new FrameworkPropertyMetadata(typeof(UiSignalConverter)));
        FocusableProperty.OverrideMetadata(typeof(UiSignalConverter), new FrameworkPropertyMetadata(false));
    }

    public UiSignalConverter()
    {
        Scales = Usual;
        // Not chosen by the app, so that a style or binding can still set it.
        SetCurrentValue(ScaleProperty, Scales[0]);
    }

    /// <summary>Common signals and sensors, with 0 to 100 % where the range is open.</summary>
    public static IReadOnlyList<SignalScale> Usual { get; } =
    [
        SignalScale.FourToTwenty(), SignalScale.Linear("mA", 0, 20), SignalScale.Linear("V", 0, 10), SignalScale.Linear("V", 2, 10), SignalScale.Linear("V", 0.5, 4.5),
        SignalScale.Platinum(), SignalScale.Platinum(1000), .. new[] { ThermocoupleType.K, ThermocoupleType.J, ThermocoupleType.T, ThermocoupleType.N, ThermocoupleType.E, ThermocoupleType.R, ThermocoupleType.S, ThermocoupleType.B }.Select(t => SignalScale.Thermocouple(t)),
    ];

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    /// <summary>What the user can choose from. <see cref="Usual"/> to begin with. With only one the choice is not shown.</summary>
    public IReadOnlyList<SignalScale> Scales { get => (IReadOnlyList<SignalScale>)GetValue(ScalesProperty); set => SetValue(ScalesProperty, value); }
    /// <summary>The range that the user sets for a linear signal is in here too.</summary>
    public SignalScale? Scale { get => (SignalScale?)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }
    /// <summary>In the unit of the signal. NaN, the default, for none. All other numbers follow from it.</summary>
    public double Signal { get => (double)GetValue(SignalProperty); set => SetValue(SignalProperty, value); }
    /// <summary>For a signal that the app measures.</summary>
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    public SignalReading Reading => Scale?.Read(Signal) ?? new(double.NaN, SignalState.None);
    public string StateText => (string)GetValue(StateTextProperty);
    public Tone StateTone => (Tone)GetValue(StateToneProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        foreach (var field in Fields) field!.ValueChanged -= OnTyped;
        (_signal, _value, _percent) = (Part("PART_Signal"), Part("PART_Value"), Part("PART_Percent"));
        (_raw, _low, _high) = (Part("PART_Raw"), Part("PART_Low"), Part("PART_High"));
        Show();
        foreach (var field in Fields) field!.ValueChanged += OnTyped;

        UiNumericField? Part(string name) => GetTemplateChild(name) as UiNumericField;
    }

    private IEnumerable<UiNumericField?> Fields => new[] { _signal, _value, _percent, _raw, _low, _high }.Where(f => f is not null);

    private void OnScales()
    {
        // The template shows the choice by its number, as the scale itself changes with its range.
        // What nobody set gives way to the first of the new ones, as that can have the same name but another range.
        var isOwn = DependencyPropertyHelper.GetValueSource(this, ScaleProperty).BaseValueSource != BaseValueSource.Default;
        if (Scales is { Count: > 0 } && (Scale is null || !(isOwn ? IndexOf(Scale) >= 0 : Scales.Contains(Scale)))) SetCurrentValue(ScaleProperty, Scales[0]);
        else SetValue(ChoiceProperty, Scale is null ? -1 : IndexOf(Scale));
    }

    internal static readonly DependencyProperty ChoiceProperty = DependencyProperty.Register("Choice", typeof(int), typeof(UiSignalConverter),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((UiSignalConverter)d).OnChoice((int)e.NewValue)));

    private int IndexOf(SignalScale scale)
    {
        var all = Scales ?? [];
        for (var i = 0; i < all.Count; i++) if (all[i] == scale) return i;
        for (var i = 0; i < all.Count; i++) if (all[i].IsLinear && scale.IsLinear && all[i].Name == scale.Name) return i;
        return -1;
    }

    private void OnChoice(int index)
    {
        if (index < 0 || Scale is not null && IndexOf(Scale) == index || index >= Scales.Count) return;
        var chosen = Scales[index];
        // The range of the last signal is most likely that of the next one.
        if (chosen.IsLinear && Scale is { IsLinear: true } last) chosen = chosen.WithValues(last.ValueLow, last.ValueHigh, last.Unit);
        SetCurrentValue(ScaleProperty, chosen);
    }

    private void OnScale(SignalScale? old)
    {
        SetValue(ChoiceProperty, Scale is null ? -1 : IndexOf(Scale));
        // 12 mA says nothing in ohms.
        if (old is not null && Scale is not null && (old.SignalUnit != Scale.SignalUnit || old.Name != Scale.Name && !Scale.IsLinear)) SetCurrentValue(SignalProperty, double.NaN);
        Show();
    }

    private void Show()
    {
        var (scale, reading) = (Scale, Reading);
        SetValue(StateTextKey, scale?.StateText(reading.State) ?? "");
        SetValue(StateToneKey, reading.State switch { SignalState.Good => Tone.Success, SignalState.Below or SignalState.Above => Tone.Warning, SignalState.None => Tone.Neutral, _ => Tone.Danger });
        if (_isShowing) return;
        _isShowing = true;
        Set(_signal, Signal, scale?.SignalUnit);
        Set(_value, reading.Value, scale?.Unit);
        Set(_percent, scale?.PercentOf(Signal) ?? double.NaN, "%");
        Set(_raw, scale?.RawFor(Signal) ?? double.NaN, null);
        Set(_low, scale?.ValueLow ?? double.NaN, scale?.Unit);
        Set(_high, scale?.ValueHigh ?? double.NaN, scale?.Unit);
        _isShowing = false;

        static void Set(UiNumericField? field, double value, string? unit)
        {
            if (field is null) return;
            field.SetCurrentValue(UiNumericField.SuffixProperty, unit);
            field.SetCurrentValue(UiNumericField.ValueProperty, Math.Abs(value) < 1e12 ? Math.Round((decimal)value, 4) / 1.0000m : (decimal?)null);
        }
    }

    private void OnTyped(object sender, RoutedPropertyChangedEventArgs<decimal?> e)
    {
        if (_isShowing || Scale is not { } scale) return;
        var typed = e.NewValue is { } number ? (double)number : double.NaN;
        if (sender == _low || sender == _high)
        {
            double low = sender == _low ? typed : scale.ValueLow, high = sender == _high ? typed : scale.ValueHigh;
            if (scale.IsLinear && double.IsFinite(low) && double.IsFinite(high) && low != high) SetCurrentValue(ScaleProperty, scale.WithValues(low, high, scale.Unit));
            Show(); // also puts back what cannot be
            return;
        }
        SetCurrentValue(SignalProperty, sender == _signal ? typed : sender == _value ? scale.SignalFor(typed) : sender == _raw ? scale.SignalForRaw(typed)
            : scale.SignalLow + typed / 100 * (scale.SignalHigh - scale.SignalLow));
        Show();
    }
}
