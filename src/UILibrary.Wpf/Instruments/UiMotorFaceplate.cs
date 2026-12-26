using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public enum MotorMode
{
    Off,
    /// <summary>The operator starts and stops it.</summary>
    Hand,
    /// <summary>The controller starts and stops it.</summary>
    Auto,
}

public enum MotorState
{
    /// <summary>The machine does not say whether it runs.</summary>
    NotKnown,
    Stopped,
    /// <summary>Stopped, and it cannot start because a condition is missing or not known.</summary>
    NotReady,
    Starting,
    Running,
    Stopping,
    /// <summary>Asked to run, but it did not within the <see cref="UiMotorFaceplate.ResponseTime"/>.</summary>
    DoesNotStart,
    /// <summary>Asked to stop, but it still runs.</summary>
    DoesNotStop,
    Tripped,
}

/// <summary>
/// Front of one motor, pump or fan: whether it runs, Off, Hand or Auto, its speed, its current against the rated one, and why it tripped. It shows and asks; starting, stopping and protecting is done by the controller.
/// </summary>
/// <remarks>Never use it for an emergency stop.</remarks>
public class UiMotorFaceplate : Control
{
    /// <summary>Asks the motor to run. Only in Hand.</summary>
    public static readonly RoutedCommand StartCommand = new(nameof(StartCommand), typeof(UiMotorFaceplate));
    /// <summary>Asks the motor to stop. Only in Hand; <see cref="MotorMode.Off"/> stops it always.</summary>
    public static readonly RoutedCommand StopCommand = new(nameof(StopCommand), typeof(UiMotorFaceplate));
    /// <summary>Asks the controller to reset the trip.</summary>
    public static readonly RoutedCommand ResetCommand = new(nameof(ResetCommand), typeof(UiMotorFaceplate));

    private static DependencyProperty Add<T>(string name, T value, bool isTwoWay = false) => DependencyProperty.Register(name, typeof(T), typeof(UiMotorFaceplate),
        new FrameworkPropertyMetadata(value, isTwoWay ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : FrameworkPropertyMetadataOptions.None, (d, _) => ((UiMotorFaceplate)d).Update()));

    private static DependencyProperty AddFinite(string name, double value) => DependencyProperty.Register(name, typeof(double), typeof(UiMotorFaceplate),
        new PropertyMetadata(value, (d, _) => ((UiMotorFaceplate)d).Update()), v => double.IsFinite((double)v));

    public static readonly DependencyProperty LabelProperty = Add<string?>(nameof(Label), null);
    public static readonly DependencyProperty IsRunningProperty = Add<bool?>(nameof(IsRunning), null);
    public static readonly DependencyProperty IsRequestedProperty = Add(nameof(IsRequested), false, true);
    public static readonly DependencyProperty ModeProperty = Add(nameof(Mode), MotorMode.Auto, true);
    public static readonly DependencyProperty TripProperty = Add<string?>(nameof(Trip), null);
    public static readonly DependencyProperty HasSpeedProperty = Add(nameof(HasSpeed), true);
    public static readonly DependencyProperty SpeedProperty = Add(nameof(Speed), double.NaN);
    public static readonly DependencyProperty SpeedSetpointProperty = Add(nameof(SpeedSetpoint), double.NaN, true);
    public static readonly DependencyProperty MinimumSpeedProperty = AddFinite(nameof(MinimumSpeed), 0.0);
    public static readonly DependencyProperty MaximumSpeedProperty = AddFinite(nameof(MaximumSpeed), 60.0);
    public static readonly DependencyProperty SpeedUnitProperty = Add<string?>(nameof(SpeedUnit), "Hz");
    public static readonly DependencyProperty CurrentProperty = Add(nameof(Current), double.NaN);
    public static readonly DependencyProperty RatedCurrentProperty = Add(nameof(RatedCurrent), double.NaN);
    public static readonly DependencyProperty IsReadOnlyProperty = Add(nameof(IsReadOnly), false);
    public static readonly DependencyProperty ResponseTimeProperty = DependencyProperty.Register(nameof(ResponseTime), typeof(TimeSpan), typeof(UiMotorFaceplate),
        new PropertyMetadata(TimeSpan.FromSeconds(5)), v => (TimeSpan)v >= TimeSpan.Zero && (TimeSpan)v < TimeSpan.FromDays(20));
    public static readonly DependencyProperty InterlocksProperty = DependencyProperty.Register(nameof(Interlocks), typeof(Interlocks), typeof(UiMotorFaceplate),
        new PropertyMetadata(null, (d, e) => ((UiMotorFaceplate)d).OnInterlocksReplaced((Interlocks?)e.OldValue)));

    private static DependencyPropertyKey Shown<T>(string name, T value) => DependencyProperty.RegisterReadOnly(name, typeof(T), typeof(UiMotorFaceplate), new PropertyMetadata(value));
    private static readonly DependencyPropertyKey StateKey = Shown(nameof(State), MotorState.NotKnown);
    private static readonly DependencyPropertyKey StateTextKey = Shown(nameof(StateText), UiTexts.Get("No signal"));
    private static readonly DependencyPropertyKey StateToneKey = Shown(nameof(StateTone), Tone.Neutral);
    private static readonly DependencyPropertyKey LoadTextKey = Shown(nameof(LoadText), "");
    private static readonly DependencyPropertyKey HasRatingKey = Shown(nameof(HasRating), false);
    private static readonly DependencyPropertyKey CanSetSpeedKey = Shown(nameof(CanSetSpeed), false);
    public static readonly DependencyProperty StateProperty = StateKey.DependencyProperty;
    public static readonly DependencyProperty StateTextProperty = StateTextKey.DependencyProperty;
    public static readonly DependencyProperty StateToneProperty = StateToneKey.DependencyProperty;
    public static readonly DependencyProperty LoadTextProperty = LoadTextKey.DependencyProperty;
    public static readonly DependencyProperty HasRatingProperty = HasRatingKey.DependencyProperty;
    public static readonly DependencyProperty CanSetSpeedProperty = CanSetSpeedKey.DependencyProperty;

    private readonly DispatcherTimer _timer = new();
    private readonly InstrumentRange _over = new() { Tone = Tone.Warning, Name = UiTexts.Get("Above the rated current") };
    private readonly Dictionary<MotorMode, ToggleButton> _modes = [];
    private UiGauge? _load;
    private UiSetpointScale? _speed;
    private MotorState _waitsFor; // Starting or Stopping, while the time runs or is over
    private bool _isLate, _isUpdating;

    static UiMotorFaceplate()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiMotorFaceplate), new FrameworkPropertyMetadata(typeof(UiMotorFaceplate)));
        FocusableProperty.OverrideMetadata(typeof(UiMotorFaceplate), new FrameworkPropertyMetadata(false));
    }

    public UiMotorFaceplate()
    {
        _timer.Tick += (_, _) => { _timer.Stop(); _isLate = true; Update(); };
        CommandBindings.Add(new CommandBinding(StartCommand, (_, _) => Ask(true), (_, e) => e.CanExecute = CanStart));
        CommandBindings.Add(new CommandBinding(StopCommand, (_, _) => Ask(false), (_, e) => e.CanExecute = CanStop));
        CommandBindings.Add(new CommandBinding(ResetCommand, (_, _) => ResetRequested?.Invoke(this, EventArgs.Empty), (_, e) => e.CanExecute = IsTripped && !IsReadOnly));
    }

    /// <summary>The name of the motor, such as "Condenser fan 1".</summary>
    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    /// <summary>What the machine reports. Null, the default, when it does not say.</summary>
    public bool? IsRunning { get => (bool?)GetValue(IsRunningProperty); set => SetValue(IsRunningProperty, value); }
    /// <summary>
    /// In Hand, whether the operator wants it to run. Bind it to the command of the machine. It goes back to false when the motor trips or a condition goes missing, so that nothing starts by itself when that is over.
    /// </summary>
    public bool IsRequested { get => (bool)GetValue(IsRequestedProperty); set => SetValue(IsRequestedProperty, value); }
    /// <summary>When the operator changes it to Hand, a motor that runs is asked to go on.</summary>
    public MotorMode Mode { get => (MotorMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    /// <summary>Why the motor tripped, such as "Overload". Null or empty when it did not.</summary>
    public string? Trip { get => (string?)GetValue(TripProperty); set => SetValue(TripProperty, value); }
    /// <summary>False for a motor without a drive.</summary>
    public bool HasSpeed { get => (bool)GetValue(HasSpeedProperty); set => SetValue(HasSpeedProperty, value); }
    /// <summary>NaN for no signal.</summary>
    public double Speed { get => (double)GetValue(SpeedProperty); set => SetValue(SpeedProperty, value); }
    /// <summary>NaN for none. In Hand the operator can drag it.</summary>
    public double SpeedSetpoint { get => (double)GetValue(SpeedSetpointProperty); set => SetValue(SpeedSetpointProperty, value); }
    /// <summary>The lowest speed the operator can ask for. The scale starts at 0 all the same, because a motor that stands still is there.</summary>
    public double MinimumSpeed { get => (double)GetValue(MinimumSpeedProperty); set => SetValue(MinimumSpeedProperty, value); }
    public double MaximumSpeed { get => (double)GetValue(MaximumSpeedProperty); set => SetValue(MaximumSpeedProperty, value); }
    public string? SpeedUnit { get => (string?)GetValue(SpeedUnitProperty); set => SetValue(SpeedUnitProperty, value); }
    /// <summary>In amperes. NaN for no signal.</summary>
    public double Current { get => (double)GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }
    /// <summary>In amperes, from the nameplate. NaN, the default, shows the current without a scale.</summary>
    public double RatedCurrent { get => (double)GetValue(RatedCurrentProperty); set => SetValue(RatedCurrentProperty, value); }
    /// <summary>What the motor needs before it starts. Start is not possible while one is missing or not known. The controller has to check them too.</summary>
    public Interlocks? Interlocks { get => (Interlocks?)GetValue(InterlocksProperty); set => SetValue(InterlocksProperty, value); }
    /// <summary>How long the machine may take to start or stop.</summary>
    public TimeSpan ResponseTime { get => (TimeSpan)GetValue(ResponseTimeProperty); set => SetValue(ResponseTimeProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    public MotorState State => (MotorState)GetValue(StateProperty);
    public string StateText => (string)GetValue(StateTextProperty);
    public Tone StateTone => (Tone)GetValue(StateToneProperty);
    /// <summary>The current in words, with its share of the rated one.</summary>
    public string LoadText => (string)GetValue(LoadTextProperty);
    public bool HasRating => (bool)GetValue(HasRatingProperty);
    public bool CanSetSpeed => (bool)GetValue(CanSetSpeedProperty);

    /// <summary>The operator wants to reset the trip. Clear <see cref="Trip"/> when the controller says that it is gone.</summary>
    public event EventHandler? ResetRequested;

    private bool IsTripped => !string.IsNullOrEmpty(Trip);
    private bool CanStart => !IsReadOnly && Mode == MotorMode.Hand && !IsRequested && !IsTripped && !IsHeld;
    /// <summary>A condition that is not known holds the motor back too.</summary>
    private bool IsHeld => Interlocks is { Count: > 0, IsReady: not true };
    private bool CanStop => !IsReadOnly && Mode == MotorMode.Hand && (IsRequested || IsRunning == true);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _modes.Clear();
        foreach (var mode in Enum.GetValues<MotorMode>())
        {
            if (GetTemplateChild("PART_" + mode) is not ToggleButton button) continue;
            _modes[mode] = button;
            // Not Click, which does not come when an assistive tool pushes the button.
            button.Checked += (_, _) => Switch(mode);
            button.Unchecked += (_, _) => ShowMode(); // pushed again: it stays on
        }
        _load = GetTemplateChild("PART_Load") as UiGauge;
        _load?.Ranges.Add(_over);
        _speed = GetTemplateChild("PART_Speed") as UiSetpointScale;
        Update();
    }

    private void Ask(bool run) => SetCurrentValue(IsRequestedProperty, run);

    private void Switch(MotorMode mode)
    {
        if (!IsReadOnly && Mode != mode)
        {
            // Before the mode, so that the machine never sees Hand with an old request.
            Ask(mode == MotorMode.Hand && IsRunning == true);
            SetCurrentValue(ModeProperty, mode);
        }
        ShowMode();
    }

    private void ShowMode()
    {
        foreach (var (mode, button) in _modes) button.IsChecked = mode == Mode;
    }

    private void OnInterlocksReplaced(Interlocks? old)
    {
        // Weak, because an app keeps its conditions longer than its pages.
        if (old is not null) PropertyChangedEventManager.RemoveHandler(old, OnInterlocksChanged, nameof(Instruments.Interlocks.Summary));
        if (Interlocks is not null) PropertyChangedEventManager.AddHandler(Interlocks, OnInterlocksChanged, nameof(Instruments.Interlocks.Summary));
        Update();
    }

    private void OnInterlocksChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        if (_isUpdating) return;
        _isUpdating = true;
        if (IsRequested && (IsTripped || Interlocks?.IsReady == false)) Ask(false);
        _isUpdating = false;

        // In Auto only the controller knows what is wanted.
        bool? wanted = Mode switch { MotorMode.Off => false, MotorMode.Hand => IsRequested, _ => null };
        var waits = IsTripped ? default : (wanted, IsRunning) switch { (true, false) => MotorState.Starting, (false, true) => MotorState.Stopping, _ => default };
        if (waits != _waitsFor)
        {
            (_waitsFor, _isLate) = (waits, false);
            _timer.Stop();
            if (waits != default)
            {
                _timer.Interval = ResponseTime;
                _timer.Start();
            }
        }
        var state = IsTripped ? MotorState.Tripped
            : IsRunning is not { } runs ? MotorState.NotKnown
            : waits == MotorState.Starting ? _isLate ? MotorState.DoesNotStart : waits
            : waits == MotorState.Stopping ? _isLate ? MotorState.DoesNotStop : waits
            : runs ? MotorState.Running
            : IsHeld ? MotorState.NotReady : MotorState.Stopped;
        SetValue(StateKey, state);
        SetValue(StateTextKey, state switch
        {
            MotorState.Tripped => UiTexts.Fill($"Tripped: {Trip}"),
            MotorState.Starting => UiTexts.Get("Starting"),
            MotorState.Stopping => UiTexts.Get("Stopping"),
            MotorState.DoesNotStart => UiTexts.Get("Does not start"),
            MotorState.DoesNotStop => UiTexts.Get("Does not stop"),
            MotorState.Running => UiTexts.Get("Running"),
            MotorState.NotReady when Interlocks!.IsReady is null => UiTexts.Get("Not ready: a condition is not known"),
            MotorState.NotReady => UiTexts.Fill($"Not ready: {Interlocks!.Summary}"),
            MotorState.Stopped => UiTexts.Get("Stopped"),
            _ => UiTexts.Get("No signal"),
        });
        SetValue(StateToneKey, state switch
        {
            MotorState.Tripped or MotorState.DoesNotStart or MotorState.DoesNotStop => Tone.Danger,
            MotorState.Starting or MotorState.Stopping or MotorState.NotReady => Tone.Warning,
            MotorState.Running => Tone.Success,
            _ => Tone.Neutral,
        });

        var hasRating = double.IsFinite(RatedCurrent) && RatedCurrent > 0;
        SetValue(HasRatingKey, hasRating);
        SetValue(LoadTextKey, !double.IsFinite(Current) ? UiTexts.Get("No signal")
            : Current.ToString("0.0", CultureInfo.CurrentCulture) + " A" + (hasRating ? ", " + UiTexts.Fill($"{Current / RatedCurrent * 100:0} % of the rated {RatedCurrent:0.##} A") : ""));
        if (_load is not null && hasRating)
        {
            // A border belongs to the upper range, and the rated current itself is fine.
            (_load.Maximum, _over.From) = (Math.Round(RatedCurrent * 1.25, 2), Math.BitIncrement(RatedCurrent));
        }
        if (_speed is not null) (_speed.Minimum, _speed.LeastSetpoint) = (Math.Min(0, MinimumSpeed), MinimumSpeed);
        SetValue(CanSetSpeedKey, !IsReadOnly && Mode == MotorMode.Hand);
        ShowMode();
        CommandManager.InvalidateRequerySuggested();
    }
}
