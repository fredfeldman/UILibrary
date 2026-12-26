using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A straight gauge on which the setpoint and two limits can be dragged. A drag gives one new value, when the mouse is let go; Escape gives none.</summary>
public class UiSetpointScale : UiLinearGauge
{
    internal enum Part { None, Setpoint, Low, High }

    private static FrameworkPropertyMetadata Meta(object value, bool twoWay = false) => new(value,
        FrameworkPropertyMetadataOptions.AffectsRender | (twoWay ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : 0), (d, _) => ((UiSetpointScale)d).Update());

    public static readonly DependencyProperty LowLimitProperty = DependencyProperty.Register(nameof(LowLimit), typeof(double), typeof(UiSetpointScale), Meta(double.NaN, true));
    public static readonly DependencyProperty HighLimitProperty = DependencyProperty.Register(nameof(HighLimit), typeof(double), typeof(UiSetpointScale), Meta(double.NaN, true));
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(double), typeof(UiSetpointScale), new PropertyMetadata(1.0), v => (double)v is > 0 and < double.PositiveInfinity);
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(UiSetpointScale), Meta(false));

    private Part _drag, _part = Part.Setpoint;
    private double _new = double.NaN, _grip;

    static UiSetpointScale()
    {
        FocusableProperty.OverrideMetadata(typeof(UiSetpointScale), new FrameworkPropertyMetadata(true));
        SetpointProperty.OverrideMetadata(typeof(UiSetpointScale), new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, e) => (UIElementAutomationPeer.FromElement((UIElement)d) as Peer)?.RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, e.OldValue, e.NewValue)));
    }

    /// <summary>The value should not go below this. The setpoint cannot. NaN for none.</summary>
    public double LowLimit { get => (double)GetValue(LowLimitProperty); set => SetValue(LowLimitProperty, value); }
    /// <summary>The value should not go above this. The setpoint cannot. NaN for none.</summary>
    public double HighLimit { get => (double)GetValue(HighLimitProperty); set => SetValue(HighLimitProperty, value); }
    /// <summary>What a drag rounds to and an arrow key adds.</summary>
    public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    /// <summary>True shows the setpoint and the limits, but nobody can change them.</summary>
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    public override string Description
    {
        get
        {
            var words = base.Description;
            foreach (var (name, value) in new[] { ("setpoint", Setpoint), (UiTexts.Get("low limit"), LowLimit), (UiTexts.Get("high limit"), HighLimit) })
                if (double.IsFinite(value)) words += $", {name} {Words(value)}";
            return words;
        }
    }

    private string Words(double value) => $"{value.ToString(Format, CultureInfo.CurrentCulture)} {Unit}".Trim();

    internal override InstrumentRange? RangeAt(double value) =>
        value > HighLimit ? new() { Name = UiTexts.Get("Above the limit"), Tone = Controls.Tone.Danger } : value < LowLimit ? new() { Name = UiTexts.Get("Below the limit"), Tone = Controls.Tone.Danger } : base.RangeAt(value);

    private protected override double ShownSetpoint => Of(Part.Setpoint);

    /// <summary>The number of a mark, or the one it is being dragged to.</summary>
    private double Of(Part part) => _drag == part ? _new : part switch { Part.Setpoint => Setpoint, Part.Low => LowLimit, Part.High => HighLimit, _ => double.NaN };

    private protected override void DrawBody(DrawingContext context, Rect body, bool vertical)
    {
        base.DrawBody(context, body, vertical);
        foreach (var part in new[] { Part.Low, Part.High })
        {
            if (Of(part) is var limit && !double.IsFinite(limit)) continue;
            var at = Fraction(limit);
            // A bracket that opens to the allowed side, so that low and high look different.
            var side = part == Part.Low ? 5 : -5;
            var pen = new Pen(DangerBrush, 2.5);
            Point P(double along, double across) => vertical ? new(body.X + across, body.Bottom - at * body.Height - along) : new(body.X + at * body.Width + along, body.Y + across);
            var end = (vertical ? body.Width : body.Height) + 2;
            context.DrawLine(pen, P(0, -3), P(0, end));
            context.DrawLine(pen, P(0, -3), P(side, -3));
            context.DrawLine(pen, P(0, end), P(side, end));
        }
        if (_drag == Part.None) return;
        // The new number beside the mark, until the mouse is let go.
        var text = Text(Words(_new), SmallSize, Background, bold: true);
        var f = Fraction(_new);
        var box = new Rect(0, 0, text.Width + 10, text.Height + 2);
        box.Location = vertical ? new Point(Math.Max(body.X - 12 - box.Width, 0), body.Bottom - f * body.Height - box.Height / 2) : new Point(Math.Clamp(body.X + f * body.Width - box.Width / 2, 0, Math.Max(body.Right - box.Width, 0)), body.Y - 9 - box.Height);
        context.DrawRoundedRectangle(Foreground, null, box, 3, 3);
        context.DrawText(text, new Point(box.X + 5, box.Y + 1));
    }

    // ---- Changing ----

    private double Along(Point at) => Body.Width <= 0 || Body.Height <= 0 ? 0 : Orientation == Orientation.Vertical ? (Body.Bottom - at.Y) / Body.Height : (at.X - Body.X) / Body.Width;

    internal Part PartAt(Point at)
    {
        var length = Orientation == Orientation.Vertical ? Body.Height : Body.Width;
        if (IsReadOnly || length <= 0 || !Rect.Inflate(Body, 14, 14).Contains(at)) return Part.None;
        // Of marks in the same place, the setpoint comes first.
        var nearest = new[] { Part.Setpoint, Part.Low, Part.High }.Where(p => double.IsFinite(Of(p))).Select(p => (Part: p, Away: Math.Abs(Fraction(Of(p)) - Along(at)) * length)).OrderBy(p => p.Away).FirstOrDefault();
        return nearest.Part != Part.None && nearest.Away <= 8 ? nearest.Part : Part.None;
    }

    internal bool StartDrag(Point at)
    {
        if (PartAt(at) is var part && part == Part.None) return false;
        _part = part;
        _new = Of(part);
        _grip = Fraction(_new) - Along(at);
        _drag = part;
        InvalidateVisual();
        return true;
    }

    internal void DragTo(Point at)
    {
        if (_drag == Part.None) return;
        _new = Allowed(_drag, Minimum + (Along(at) + _grip) * (Maximum - Minimum));
        InvalidateVisual();
    }

    internal void EndDrag(bool takes)
    {
        var (part, value) = (_drag, _new);
        _drag = Part.None;
        InvalidateVisual();
        if (takes && part != Part.None) Set(part, value);
    }

    /// <summary>The smallest setpoint that can be chosen, when the scale starts lower. NaN for none.</summary>
    internal double LeastSetpoint { get; set; } = double.NaN;

    /// <summary>On a step, on the scale, and with the setpoint between the limits.</summary>
    private double Allowed(Part part, double value)
    {
        value = (double)Math.Round((decimal)Math.Clamp(Math.Round(value / Step) * Step, -1e15, 1e15), 9); // 0.1 × 3 is not quite 0.3
        double low = Minimum, high = Maximum;
        if (part == Part.Setpoint) (low, high) = (new[] { low, LowLimit, LeastSetpoint }.Where(double.IsFinite).Max(), Math.Min(high, double.IsNaN(HighLimit) ? high : HighLimit));
        else if (part == Part.Low) high = new[] { high, Setpoint, HighLimit }.Where(double.IsFinite).Min();
        else low = new[] { low, Setpoint, LowLimit }.Where(double.IsFinite).Max();
        return Math.Max(low, Math.Min(high, value));
    }

    private void Set(Part part, double value) =>
        SetCurrentValue(part switch { Part.Low => LowLimitProperty, Part.High => HighLimitProperty, _ => SetpointProperty }, value);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (IsReadOnly) return;
        Focus();
        if (StartDrag(e.GetPosition(this)) && !CaptureMouse()) EndDrag(false);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) DragTo(e.GetPosition(this));
        else Cursor = PartAt(e.GetPosition(this)) == Part.None ? null : Orientation == Orientation.Vertical ? Cursors.SizeNS : Cursors.SizeWE;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        EndDrag(true);
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag(false); // taken away, not let go
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || IsReadOnly) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape when _drag != Part.None: EndDrag(false); ReleaseMouseCapture(); break;
            case Key.Up or Key.Right: By(1); break;
            case Key.Down or Key.Left: By(-1); break;
            case Key.PageUp: By(10); break;
            case Key.PageDown: By(-10); break;
            case Key.S: _part = Part.Setpoint; break;
            case Key.L: _part = Part.Low; break;
            case Key.H: _part = Part.High; break;
            default: e.Handled = false; break;
        }

        void By(int steps) { if (_drag == Part.None && double.IsFinite(Of(_part))) Set(_part, Allowed(_part, Of(_part) + steps * Step)); }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiSetpointScale owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider, IValueProvider
    {
        private UiSetpointScale Scale => (UiSetpointScale)Owner;
        public bool IsReadOnly => Scale.IsReadOnly;
        public double Value => Scale.Setpoint;
        public double Minimum => Scale.Minimum;
        public double Maximum => Scale.Maximum;
        public double SmallChange => Scale.Step;
        public double LargeChange => Scale.Step * 10;
        public void SetValue(double value)
        {
            if (IsReadOnly) throw new InvalidOperationException("This scale only shows values.");
            Scale.Set(Part.Setpoint, Scale.Allowed(Part.Setpoint, value));
        }
        // The reading, which nobody can set.
        bool IValueProvider.IsReadOnly => true;
        string IValueProvider.Value => Scale.Description;
        void IValueProvider.SetValue(string value) => throw new InvalidOperationException("Set the setpoint instead.");
        public override object? GetPattern(PatternInterface pattern) => pattern is PatternInterface.RangeValue or PatternInterface.Value ? this : base.GetPattern(pattern);
        protected override string GetClassNameCore() => nameof(UiSetpointScale);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : Scale.Label ?? "";
    }
}
