using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.ObjectModel;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>What the machine says about a request.</summary>
public enum RequestState
{
    /// <summary>The control does not know what the machine does.</summary>
    NotChecked,
    /// <summary>Asked, and still within the <see cref="UiOperatorControl.ResponseTime"/>.</summary>
    Waiting,
    Confirmed,
    /// <summary>The machine does something else than what was asked.</summary>
    Failed,
}

/// <summary>Base of the switches and buttons that ask a machine for something, and check that it did it.</summary>
public abstract class UiOperatorControl : UiInstrument
{
    public static readonly DependencyProperty ResponseTimeProperty = DependencyProperty.Register(nameof(ResponseTime), typeof(TimeSpan), typeof(UiOperatorControl),
        new PropertyMetadata(TimeSpan.FromSeconds(3)), v => (TimeSpan)v >= TimeSpan.Zero && (TimeSpan)v < TimeSpan.FromDays(20));
    private static readonly DependencyPropertyKey StateKey = DependencyProperty.RegisterReadOnly(nameof(State), typeof(RequestState), typeof(UiOperatorControl),
        new FrameworkPropertyMetadata(RequestState.NotChecked, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiOperatorControl)d).StateChanged?.Invoke(d, EventArgs.Empty)));
    public static readonly DependencyProperty StateProperty = StateKey.DependencyProperty;

    private readonly DispatcherTimer _timer = new();
    private string _description = "";

    static UiOperatorControl()
    {
        FocusableProperty.OverrideMetadata(typeof(UiOperatorControl), new FrameworkPropertyMetadata(true));
        CursorProperty.OverrideMetadata(typeof(UiOperatorControl), new FrameworkPropertyMetadata(Cursors.Hand));
    }

    protected UiOperatorControl() => _timer.Tick += (_, _) =>
    {
        _timer.Stop();
        if (State == RequestState.Waiting) Show(RequestState.Failed);
    };

    /// <summary>How long the machine may take.</summary>
    public TimeSpan ResponseTime { get => (TimeSpan)GetValue(ResponseTimeProperty); set => SetValue(ResponseTimeProperty, value); }
    public RequestState State => (RequestState)GetValue(StateProperty);
    public event EventHandler? StateChanged;

    /// <summary>True when the machine does what is asked, false when it does not, null when it says nothing.</summary>
    private protected abstract bool? Answer { get; }

    private protected void Check(bool isNew)
    {
        if (Answer is not { } answer) { _timer.Stop(); Show(RequestState.NotChecked); return; }
        if (answer) { _timer.Stop(); Show(RequestState.Confirmed); return; }
        // Also when the machine changed by itself. It may be on its way, so there is time for that too.
        if (isNew || State is not (RequestState.Waiting or RequestState.Failed))
        {
            _timer.Stop();
            _timer.Interval = ResponseTime;
            _timer.Start();
            Show(RequestState.Waiting);
        }
        else Say();
    }

    private void Show(RequestState state)
    {
        SetValue(StateKey, state);
        Say();
        InvalidateVisual();
    }

    private void Say()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    /// <summary>The state in words, or empty.</summary>
    private protected abstract string StateWords { get; }

    private protected void DrawRequest(DrawingContext context, Size size, double top)
    {
        if (StateWords is not { Length: > 0 } words) return;
        var tone = State switch { RequestState.Failed => Tone.Danger, RequestState.Waiting => Tone.Warning, _ => Tone.Success };
        var width = Math.Min(StateWidth(words), size.Width);
        DrawState(context, tone, words, new Point((size.Width - width) / 2, top), size.Width);
    }
}

/// <summary>A turning switch with two to five positions, such as Hand, Off and Auto.</summary>
[ContentProperty(nameof(Positions))]
public class UiSelectorSwitch : UiOperatorControl
{
    private static PropertyChangedCallback Changed(bool isNew) => (d, _) => ((UiSelectorSwitch)d).Check(isNew);

    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(nameof(Position), typeof(int), typeof(UiSelectorSwitch),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, Changed(true)), v => (int)v >= 0);
    public static readonly DependencyProperty ConfirmedPositionProperty = DependencyProperty.Register(nameof(ConfirmedPosition), typeof(int?), typeof(UiSelectorSwitch),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, Changed(false)));

    public const int MaxPositions = 5;
    /// <summary>Where the names are, as last drawn.</summary>
    internal List<Rect> Names { get; } = [];

    public UiSelectorSwitch()
    {
        Positions.CollectionChanged += (_, _) =>
        {
            if (Positions.Count > MaxPositions) throw new InvalidOperationException($"A switch has at most {MaxPositions} positions. Use a list for more.");
            InvalidateVisual();
        };
    }

    /// <summary>Their names, from left to right.</summary>
    public ObservableCollection<string> Positions { get; } = [];
    /// <summary>The position asked for, from 0.</summary>
    public int Position { get => (int)GetValue(PositionProperty); set => SetValue(PositionProperty, value); }
    /// <summary>The position in which the machine says it is. Null when it does not say.</summary>
    public int? ConfirmedPosition { get => (int?)GetValue(ConfirmedPositionProperty); set => SetValue(ConfirmedPositionProperty, value); }

    private string NameOf(int position) => position >= 0 && position < Positions.Count ? Positions[position] : (position + 1).ToString();
    private protected override bool? Answer => ConfirmedPosition is { } confirmed ? confirmed == Position : null;
    private protected override string StateWords => State switch { RequestState.Waiting => UiTexts.Get("Waiting"), RequestState.Failed => UiTexts.Fill($"Machine in {NameOf(ConfirmedPosition ?? 0)}"), RequestState.Confirmed => UiTexts.Get("Confirmed"), _ => "" };
    public override string Description => NameOf(Position) + (StateWords.Length > 0 ? ", " + StateWords : "");
    protected override Size NaturalSize => new(170, 150);

    // Evenly over the top, in degrees clockwise from straight up.
    internal double Angle(int position) => Positions.Count < 2 ? 0 : (Math.Clamp(position, 0, Positions.Count - 1) / (Positions.Count - 1.0) - 0.5) * (Positions.Count == 2 ? 90 : 120);

    protected override void Draw(DrawingContext context, Size size)
    {
        Names.Clear();
        var line = Text("0", SmallSize, Foreground).Height;
        var top = 0.0;
        if (!string.IsNullOrEmpty(Label))
        {
            var label = Text(Label, FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(label, new Point((size.Width - label.Width) / 2, 0));
            top = label.Height + 4;
        }
        var bottom = size.Height - line - 4;
        var radius = Math.Min((bottom - top - line - 14) / 2, size.Width / 4);
        if (radius < 8) return;
        var center = new Point(size.Width / 2, bottom - radius - 4 - Math.Max(bottom - top - line - 14 - 2 * radius, 0) / 2);
        for (var i = 0; i < Positions.Count; i++)
        {
            var (sin, cos) = Math.SinCos(Angle(i) * Math.PI / 180);
            Point At(double r) => new(center.X + r * sin, center.Y - r * cos);
            var isAsked = i == Position;
            context.DrawLine(new Pen(isAsked ? AccentBrush : LineBrush, isAsked ? 2.5 : 1.5), At(radius + 3), At(radius + 8));
            var text = Text(Positions[i], SmallSize, isAsked ? Foreground : SecondaryBrush, bold: isAsked, maxWidth: size.Width / 2 - 4);
            var at = At(radius + 12);
            // Beside its mark: to the left on the left, to the right on the right.
            var place = new Rect(Math.Clamp(at.X - text.Width * (1 - sin) / 2, 0, Math.Max(size.Width - text.Width, 0)), at.Y - text.Height * (1 + cos) / 2, text.Width, text.Height);
            context.DrawText(text, place.TopLeft);
            Names.Add(Rect.Inflate(place, 4, 3));
            // Where the machine is, when that is somewhere else.
            if (i == ConfirmedPosition && !isAsked) context.DrawEllipse(null, new Pen(State == RequestState.Failed ? DangerBrush : WarningBrush, 2), At(radius + 5), 4, 4);
        }
        context.DrawEllipse(TrackBrush, new Pen(LineBrush, 1), center, radius, radius);
        context.PushTransform(new RotateTransform(Angle(Position), center.X, center.Y));
        var grip = new Rect(center.X - radius * 0.24, center.Y - radius * 0.94, radius * 0.48, radius * 1.88);
        context.DrawRoundedRectangle(Background, new Pen(LineBrush, 1), grip, radius * 0.15, radius * 0.15);
        context.DrawLine(new Pen(AccentBrush, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(center.X, grip.Y + 5), new Point(center.X, center.Y - radius * 0.35));
        context.Pop();
        DrawRequest(context, size, bottom);
    }

    /// <summary>The position whose name is there, or else one more to the side of the mouse.</summary>
    internal int PositionAt(Point at)
    {
        var name = Names.FindIndex(r => r.Contains(at));
        return name >= 0 ? name : Math.Clamp(Position + (at.X < ActualWidth / 2 ? -1 : 1), 0, Math.Max(Positions.Count - 1, 0));
    }

    private void Set(int position)
    {
        if (position >= 0 && position < Positions.Count) SetCurrentValue(PositionProperty, position);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        Set(PositionAt(e.GetPosition(this)));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key is not (Key.Left or Key.Down or Key.Right or Key.Up)) return;
        Set(Position + (e.Key is Key.Left or Key.Down ? -1 : 1));
        e.Handled = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SwitchPeer(this);

    private sealed class SwitchPeer(UiSelectorSwitch owner) : FrameworkElementAutomationPeer(owner), IValueProvider
    {
        private UiSelectorSwitch Switch => (UiSelectorSwitch)Owner;
        public bool IsReadOnly => !Switch.IsEnabled;
        public string Value => Switch.Description;
        public void SetValue(string value)
        {
            if (!Switch.IsEnabled) throw new ElementNotEnabledException();
            if (Switch.Positions.IndexOf(value) is var position && position < 0) throw new ArgumentException($"There is no position '{value}'.");
            Switch.Set(position);
        }
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Value ? this : base.GetPattern(pattern);
        protected override string GetClassNameCore() => nameof(UiSelectorSwitch);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
        protected override string GetLocalizedControlTypeCore() => UiTexts.Get("selector switch");
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : Switch.Label ?? "";
    }
}

public enum PushButtonAction
{
    /// <summary>On only while it is held, such as Start or Jog.</summary>
    Momentary,
    /// <summary>One push for on, the next for off.</summary>
    Maintained,
}

/// <summary>A round push button with a lamp. The lamp shows what the machine reports, not what was pushed. Never use it for an emergency stop.</summary>
public class UiPushButton : UiOperatorControl
{
    private static PropertyChangedCallback Changed(bool isNew) => (d, _) => ((UiPushButton)d).Check(isNew);

    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(UiPushButton),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsOnChanged));
    public static readonly DependencyProperty IsConfirmedProperty = DependencyProperty.Register(nameof(IsConfirmed), typeof(bool?), typeof(UiPushButton),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, Changed(false)));
    public static readonly DependencyProperty ActionProperty = DependencyProperty.Register(nameof(Action), typeof(PushButtonAction), typeof(UiPushButton),
        new FrameworkPropertyMetadata(PushButtonAction.Momentary, Changed(true)));
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(UiPushButton),
        new FrameworkPropertyMetadata(Tone.Success, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TextOnButtonProperty = DependencyProperty.Register(nameof(TextOnButton), typeof(string), typeof(UiPushButton),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isAsked; // a momentary button was pushed, and the machine has not answered yet

    /// <summary>True while the button asks. Bind it to the command of the machine.</summary>
    public bool IsOn { get => (bool)GetValue(IsOnProperty); set => SetValue(IsOnProperty, value); }
    /// <summary>What the machine reports: true when it does what this button asks for. Null when it does not say.</summary>
    public bool? IsConfirmed { get => (bool?)GetValue(IsConfirmedProperty); set => SetValue(IsConfirmedProperty, value); }
    public PushButtonAction Action { get => (PushButtonAction)GetValue(ActionProperty); set => SetValue(ActionProperty, value); }
    /// <summary>The color of the lamp.</summary>
    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    /// <summary>Short, such as "Start" or "I".</summary>
    public string? TextOnButton { get => (string?)GetValue(TextOnButtonProperty); set => SetValue(TextOnButtonProperty, value); }

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var button = (UiPushButton)d;
        if ((bool)e.NewValue) button._isAsked = true;
        // Letting go of a momentary button is not a new request.
        button.Check(button.Action == PushButtonAction.Maintained || (bool)e.NewValue);
    }

    internal bool IsLit => IsConfirmed ?? IsOn;
    private protected override bool? Answer
    {
        get
        {
            if (IsConfirmed is not { } confirmed) return null;
            if (Action == PushButtonAction.Maintained) return confirmed == IsOn;
            if (confirmed) _isAsked = false;
            // Without a push, the machine may do as it likes.
            return confirmed || !_isAsked ? confirmed ? true : null : false;
        }
    }
    private protected override string StateWords => State switch
    {
        RequestState.Waiting => UiTexts.Get("Waiting"), RequestState.Confirmed => IsLit ? UiTexts.Get("On") : UiTexts.Get("Off"),
        RequestState.Failed => Action == PushButtonAction.Momentary ? UiTexts.Get("No answer") : IsLit ? UiTexts.Get("Still on") : UiTexts.Get("Still off"), _ => IsConfirmed == false ? UiTexts.Get("Off") : "",
    };
    public override string Description => StateWords.Length > 0 ? StateWords : IsOn ? UiTexts.Get("On") : UiTexts.Get("Off");
    protected override Size NaturalSize => new(110, 130);

    protected override void Draw(DrawingContext context, Size size)
    {
        var line = Text("0", SmallSize, Foreground).Height;
        var top = 0.0;
        if (!string.IsNullOrEmpty(Label))
        {
            var label = Text(Label, FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(label, new Point((size.Width - label.Width) / 2, 0));
            top = label.Height + 4;
        }
        var bottom = size.Height - line - 4;
        var radius = Math.Min(bottom - top - 4, size.Width) / 2 - 1;
        if (radius < 6) return;
        var center = new Point(size.Width / 2, (top + bottom) / 2);
        var brush = BrushFor(Tone);
        context.DrawEllipse(TrackBrush, new Pen(LineBrush, 1), center, radius, radius);
        var cap = radius * (IsOn ? 0.76 : 0.82); // pushed in
        if (IsLit) context.DrawEllipse(brush, new Pen(LineBrush, 1), center, cap, cap);
        else context.DrawEllipse(Background, new Pen(brush, 3), center, cap - 1, cap - 1);
        if (!string.IsNullOrEmpty(TextOnButton))
        {
            var ink = IsLit && brush is SolidColorBrush solid ? InkOn(solid.Color) : Foreground;
            var text = Text(TextOnButton, FontSize, ink, bold: true, maxWidth: cap * 1.8);
            context.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
        }
        DrawRequest(context, size, bottom);
    }

    internal void Push() => SetCurrentValue(IsOnProperty, Action == PushButtonAction.Momentary || !IsOn);
    internal void LetGo() { if (Action == PushButtonAction.Momentary) SetCurrentValue(IsOnProperty, false); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        e.Handled = true;
        // Without the capture nothing would tell that it was let go.
        if (CaptureMouse()) Push();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        LetGo();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key is not (Key.Space or Key.Enter)) return;
        if (!e.IsRepeat) Push();
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Handled || e.Key is not (Key.Space or Key.Enter)) return;
        LetGo();
        e.Handled = true;
    }

    // Whatever takes the button away also lets it go. A machine must not keep running because a page was closed.
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (!IsMouseCaptured) LetGo();
    }

    public UiPushButton()
    {
        Unloaded += (_, _) => LetGo();
        IsEnabledChanged += (_, _) => { if (!IsEnabled) LetGo(); };
        IsVisibleChanged += (_, _) => { if (!IsVisible) LetGo(); };
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ButtonPeer(this);

    private sealed class ButtonPeer(UiPushButton owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider, IValueProvider
    {
        private UiPushButton Button => (UiPushButton)Owner;
        public void Invoke()
        {
            if (!Button.IsEnabled) throw new ElementNotEnabledException();
            Button.Dispatcher.BeginInvoke(() => { Button.Push(); Button.LetGo(); });
        }
        public bool IsReadOnly => true;
        public string Value => Button.Description;
        public void SetValue(string value) => throw new InvalidOperationException("Push the button instead.");
        public override object? GetPattern(PatternInterface pattern) => pattern is PatternInterface.Invoke or PatternInterface.Value ? this : base.GetPattern(pattern);
        protected override string GetClassNameCore() => nameof(UiPushButton);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : string.Join(" ", new[] { Button.Label, Button.TextOnButton }.Where(t => !string.IsNullOrEmpty(t)));
    }
}
