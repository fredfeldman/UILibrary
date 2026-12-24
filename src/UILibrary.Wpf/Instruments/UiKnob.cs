using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A round knob that is turned by dragging, with the wheel or with the arrow keys, in steps of <see cref="RangeBase.SmallChange"/>. It goes from the minimum to the maximum
/// like that of a volume, or with <see cref="ChangePerTurn"/> round and round like that of a tuning dial.</summary>
public class UiKnob : RangeBase
{
    private const double Start = 135, Sweep = 270;

    private double _grip, _turned, _from;
    private int _wheel;

    static UiKnob()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata(typeof(UiKnob)));
        ValueProperty.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
        MinimumProperty.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        MaximumProperty.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));
        SmallChangeProperty.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata(1.0));
        LargeChangeProperty.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata(10.0));
        foreach (var property in new[] { ForegroundProperty, BackgroundProperty, BorderBrushProperty }) property.OverrideMetadata(typeof(UiKnob), new FrameworkPropertyMetadata { AffectsRender = true });
    }

    public static readonly DependencyProperty TrackBrushProperty = UiInstrument.TrackBrushProperty.AddOwner(typeof(UiKnob));
    public static readonly DependencyProperty AccentBrushProperty = UiInstrument.AccentBrushProperty.AddOwner(typeof(UiKnob));
    public static readonly DependencyProperty ChangePerTurnProperty = DependencyProperty.Register(nameof(ChangePerTurn), typeof(double), typeof(UiKnob),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender), v => (double)v is >= 0 and < double.PositiveInfinity);

    public Brush? TrackBrush { get => (Brush?)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public Brush? AccentBrush { get => (Brush?)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    /// <summary>How much one whole turn changes the value, for a knob without a start and an end. 0 for one that has them.</summary>
    public double ChangePerTurn { get => (double)GetValue(ChangePerTurnProperty); set => SetValue(ChangePerTurnProperty, value); }

    private bool IsEndless => ChangePerTurn > 0;

    /// <summary>Where the mark is, in degrees clockwise from the right.</summary>
    internal double Angle => IsEndless ? Value / ChangePerTurn % 1 * 360 - 90
        : Start + (Maximum > Minimum ? (Value - Minimum) / (Maximum - Minimum) : 0) * Sweep;

    private double AngleOf(Point at) => Math.Atan2(at.Y - ActualHeight / 2, at.X - ActualWidth / 2) * 180 / Math.PI;

    internal void StartTurn(Point at) => (_grip, _turned, _from) = (AngleOf(at), 0, Value);

    internal void TurnTo(Point at)
    {
        // Too near the middle, a small move would be half a turn.
        if ((at - new Point(ActualWidth / 2, ActualHeight / 2)).Length < 4) return;
        var angle = AngleOf(at);
        var by = angle - _grip;
        by -= Math.Round(by / 360) * 360; // the short way round
        _grip = angle;
        _turned += by;
        var change = IsEndless ? _turned / 360 * ChangePerTurn : _turned / Sweep * (Maximum - Minimum);
        if (!IsEndless) _turned = Math.Clamp(_turned, (Minimum - _from) / Math.Max(Maximum - Minimum, 1e-300) * Sweep, (Maximum - _from) / Math.Max(Maximum - Minimum, 1e-300) * Sweep);
        Set(_from + (SmallChange > 0 ? Math.Round(change / SmallChange) * SmallChange : change));
    }

    private void Set(double value) => SetCurrentValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));

    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        return new Size(Math.Min(72, constraint.Width), Math.Min(72, constraint.Height));
    }

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // the corners take the mouse too
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radius = Math.Min(ActualWidth, ActualHeight) / 2 - 2;
        if (radius < 8) return;
        var body = radius;
        if (!IsEndless)
        {
            var track = radius - 1.5;
            Arc(track, Start, Start + Sweep, TrackBrush);
            if (Angle > Start) Arc(track, Start, Angle, AccentBrush);
            body = radius - 7;
        }
        context.DrawEllipse(Background, new Pen(BorderBrush, 1), center, body, body);
        if (IsEndless)
        {
            context.DrawEllipse(null, new Pen(BorderBrush, 1), center, body * 0.86, body * 0.86);
            context.DrawEllipse(AccentBrush, null, At(body * 0.62, Angle), Math.Max(body * 0.11, 2), Math.Max(body * 0.11, 2));
        }
        else context.DrawLine(new Pen(Foreground, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, At(body * 0.45, Angle), At(body * 0.82, Angle));

        Point At(double r, double angle) => new(center.X + r * Math.Cos(angle * Math.PI / 180), center.Y + r * Math.Sin(angle * Math.PI / 180));

        void Arc(double r, double from, double to, Brush? brush)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(At(r, from), false, false);
                g.ArcTo(At(r, to), new Size(r, r), 0, to - from > 180, SweepDirection.Clockwise, true, false);
            }
            context.DrawGeometry(null, new Pen(brush, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geometry);
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (CaptureMouse()) StartTurn(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) TurnTo(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Handled) return;
        _wheel += e.Delta;
        var steps = _wheel / 120;
        _wheel -= steps * 120;
        if (steps != 0) Set(Value + steps * SmallChange);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Up or Key.Right: Set(Value + SmallChange); break;
            case Key.Down or Key.Left: Set(Value - SmallChange); break;
            case Key.PageUp: Set(Value + LargeChange); break;
            case Key.PageDown: Set(Value - LargeChange); break;
            case Key.Home when !IsEndless: Set(Minimum); break;
            case Key.End when !IsEndless: Set(Maximum); break;
            default: e.Handled = false; break;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiKnob owner) : RangeBaseAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiKnob);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
    }
}
