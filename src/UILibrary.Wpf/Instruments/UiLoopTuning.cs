using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public sealed class TuningEventArgs(TuningProposal proposal) : EventArgs
{
    public TuningProposal Proposal { get; } = proposal;
}

/// <summary>
/// Settings for a PI or PID controller from a step test: the test with the model found from it, the settings that known rules give, and what the loop would do with each. It writes nothing to a controller.
/// </summary>
public class UiLoopTuning : Control
{
    /// <summary>Raises <see cref="UseRequested"/> for the selected proposal.</summary>
    public static readonly RoutedCommand UseCommand = new(nameof(UseCommand), typeof(UiLoopTuning));

    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiLoopTuning),
        new PropertyMetadata(value, (d, _) => ((UiLoopTuning)d).Work()), isValid);
    private static DependencyPropertyKey Shown<T>(string name, T value) => DependencyProperty.RegisterReadOnly(name, typeof(T), typeof(UiLoopTuning), new PropertyMetadata(value));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(UiLoopTuning), new PropertyMetadata(null));
    public static readonly DependencyProperty TestProperty = Add<StepTest?>(nameof(Test), null);
    public static readonly DependencyProperty KnownModelProperty = Add<ProcessModel?>(nameof(KnownModel), null);
    public static readonly DependencyProperty CurrentProperty = Add<PidSettings?>(nameof(Current), null);
    public static readonly DependencyProperty WithDerivativeProperty = Add(nameof(WithDerivative), false);
    public static readonly DependencyProperty ClosedLoopTimeProperty = Add(nameof(ClosedLoopTime), double.NaN, v => !double.IsInfinity((double)v));
    public static readonly DependencyProperty UnitProperty = Add<string?>(nameof(Unit), null);
    public static readonly DependencyProperty OutputUnitProperty = Add<string?>(nameof(OutputUnit), "%");
    public static readonly DependencyProperty CanUseProperty = DependencyProperty.Register(nameof(CanUse), typeof(bool), typeof(UiLoopTuning), new PropertyMetadata(true, (_, _) => CommandManager.InvalidateRequerySuggested()));
    public static readonly DependencyProperty SelectedProperty = DependencyProperty.Register(nameof(Selected), typeof(TuningProposal), typeof(UiLoopTuning),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiLoopTuning)d).ShowResponse()));

    private static readonly DependencyPropertyKey ProposalsKey = Shown<IReadOnlyList<TuningProposal>>(nameof(Proposals), []);
    private static readonly DependencyPropertyKey ModelTextKey = Shown(nameof(ModelText), "");
    private static readonly DependencyPropertyKey AdviceKey = Shown(nameof(Advice), "");
    private static readonly DependencyPropertyKey AdviceToneKey = Shown(nameof(AdviceTone), Tone.Neutral);
    public static readonly DependencyProperty ProposalsProperty = ProposalsKey.DependencyProperty;
    public static readonly DependencyProperty ModelTextProperty = ModelTextKey.DependencyProperty;
    public static readonly DependencyProperty AdviceProperty = AdviceKey.DependencyProperty;
    public static readonly DependencyProperty AdviceToneProperty = AdviceToneKey.DependencyProperty;

    private UiXYChart? _test, _response;

    static UiLoopTuning()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiLoopTuning), new FrameworkPropertyMetadata(typeof(UiLoopTuning)));
        FocusableProperty.OverrideMetadata(typeof(UiLoopTuning), new FrameworkPropertyMetadata(false));
    }

    public UiLoopTuning()
    {
        CommandBindings.Add(new CommandBinding(UseCommand, (_, _) => UseRequested?.Invoke(this, new(Selected!)), (_, e) => e.CanExecute = CanUse && Selected is { Rule: not null, Response.IsStable: true }));
        Work();
    }

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public StepTest? Test { get => (StepTest?)GetValue(TestProperty); set => SetValue(TestProperty, value); }
    /// <summary>Used instead of the model from the test.</summary>
    public ProcessModel? KnownModel { get => (ProcessModel?)GetValue(KnownModelProperty); set => SetValue(KnownModelProperty, value); }
    /// <summary>What the controller has now, to compare with.</summary>
    public PidSettings? Current { get => (PidSettings?)GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }
    /// <summary>PID instead of PI. Noise in the measured value makes the output of a PID controller restless.</summary>
    public bool WithDerivative { get => (bool)GetValue(WithDerivativeProperty); set => SetValue(WithDerivativeProperty, value); }
    /// <summary>In seconds, how fast the loop has to be. See <see cref="LoopTuning.Propose"/>. NaN, the default, leaves it to the rules.</summary>
    public double ClosedLoopTime { get => (double)GetValue(ClosedLoopTimeProperty); set => SetValue(ClosedLoopTimeProperty, value); }
    /// <summary>Of the measured value.</summary>
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string? OutputUnit { get => (string?)GetValue(OutputUnitProperty); set => SetValue(OutputUnitProperty, value); }
    /// <summary>Whether the user may ask for settings to be used.</summary>
    public bool CanUse { get => (bool)GetValue(CanUseProperty); set => SetValue(CanUseProperty, value); }
    public TuningProposal? Selected { get => (TuningProposal?)GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }

    public ProcessModel? Model => KnownModel ?? Test?.Model;
    /// <summary>Those of the rules, and the current settings first when there are any.</summary>
    public IReadOnlyList<TuningProposal> Proposals => (IReadOnlyList<TuningProposal>)GetValue(ProposalsProperty);
    public string ModelText => (string)GetValue(ModelTextProperty);
    /// <summary>What to think of the test, in words.</summary>
    public string Advice => (string)GetValue(AdviceProperty);
    public Tone AdviceTone => (Tone)GetValue(AdviceToneProperty);

    /// <summary>The user wants the controller to have these settings. Ask first, and write them to the controller.</summary>
    public event EventHandler<TuningEventArgs>? UseRequested;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _test = GetTemplateChild("PART_Test") as UiXYChart;
        _response = GetTemplateChild("PART_Response") as UiXYChart;
        ShowTest();
        ShowResponse();
    }

    private void Work()
    {
        var chosen = Selected;
        var proposals = new List<TuningProposal>();
        if (Model is { IsValid: true } model)
        {
            if (Current is { IsValid: true } now) proposals.Add(new(UiTexts.Get("Now"), now, new(model, now)));
            foreach (var rule in Enum.GetValues<TuningRule>())
                if (LoopTuning.Propose(rule, model, WithDerivative, ClosedLoopTime) is { } settings) proposals.Add(new(LoopTuning.NameOf(rule), settings, new(model, settings), rule));
            string Number(double value) => value.ToString("G3", CultureInfo.CurrentCulture);
            // Without a unit of the value it is "per %", and not a share.
            var unit = string.IsNullOrEmpty(OutputUnit) ? Unit : string.IsNullOrEmpty(Unit) ? "1/" + OutputUnit : $"{Unit}/{OutputUnit}";
            SetValue(ModelTextKey, UiTexts.Fill($"Gain {$"{Number(model.Gain)} {unit}".TrimEnd()}, time constant {TuningProposal.Time(model.TimeConstant)}, dead time {TuningProposal.Time(model.DeadTime)}")
                + (KnownModel is null && Test is { } t ? ", " + UiTexts.Fill($"fit {Math.Floor(t.Fit * 100):0} %") : ""));
        }
        else SetValue(ModelTextKey, "");

        var (tone, advice) = KnownModel is not null ? (Tone.Neutral, "")
            : Test is null ? (Tone.Neutral, UiTexts.Get("No step test yet. Put the controller in manual, wait until the value stands still, and change the output by one step."))
            : Test.Model is null ? (Tone.Danger, UiTexts.Get("The test shows no answer to a step of the output."))
            : Test.Fit < 0.9 ? (Tone.Warning, UiTexts.Get("The model does not fit well. Something else moved the value, or the process is of another kind. Repeat the test."))
            : !Test.IsLongEnough ? (Tone.Warning, UiTexts.Get("The test ended too early. Wait until the value stands still again."))
            : (Tone.Success, UiTexts.Get("The test is good."));
        SetValue(AdviceKey, advice);
        SetValue(AdviceToneKey, tone);
        SetValue(ProposalsKey, proposals);
        // The same rule stays selected when the numbers change.
        SetCurrentValue(SelectedProperty, proposals.FirstOrDefault(p => chosen is not null && p.Rule == chosen.Rule) ?? proposals.FirstOrDefault(p => p.Rule is not null));
        ShowTest();
        ShowResponse();
    }

    private void ShowTest()
    {
        if (_test is null) return;
        _test.Series.Clear();
        if (Test is not { Samples.Count: > 1 } test) return;
        var start = test.Samples[0].Seconds;
        _test.Series.Add(new XYSeries(UiTexts.Get("Measured"), test.Samples.Select(s => new Point(s.Seconds - start, s.Measured)), Math.Max(test.Samples.Count, 2)) { ColorSlot = 0 });
        if (KnownModel is null && test.Model is not null)
            _test.Series.Add(new XYSeries(UiTexts.Get("Model"), test.Modelled().Zip(test.Samples, (y, s) => new Point(s.Seconds - start, y)), Math.Max(test.Samples.Count, 2)) { ColorSlot = 1 });
    }

    private void ShowResponse()
    {
        CommandManager.InvalidateRequerySuggested();
        if (_response is null) return;
        _response.Series.Clear();
        var now = Proposals.FirstOrDefault(p => p.Rule is null);
        if (now is not null) _response.Series.Add(new XYSeries(now.Name, now.Response.Points) { ColorSlot = 1 });
        if (Selected is { } selected && selected != now) _response.Series.Add(new XYSeries(selected.Name, selected.Response.Points) { ColorSlot = 0 });
    }
}
