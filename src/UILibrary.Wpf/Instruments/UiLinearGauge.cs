using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Base of the straight instruments: label, value and state around a horizontal or vertical scale.</summary>
public abstract class UiStraightGauge : UiGauge
{
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(UiStraightGauge),
        new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    protected override Size NaturalSize => Orientation == Orientation.Horizontal ? new(260, 72) : new(110, 220);

    /// <summary>The body's thickness across the scale.</summary>
    private protected abstract double Thickness(double room);

    /// <summary>The scale, as last drawn.</summary>
    internal Rect Body { get; private set; }

    private protected virtual double ShownSetpoint => Setpoint;
    /// <summary>Has the ranges as colored strips along the scale.</summary>
    private protected virtual bool HasRangeStrips => true;

    private protected abstract void DrawBody(DrawingContext context, Rect body, bool vertical);

    protected override void Draw(DrawingContext context, Size size)
    {
        var small = Text("0", SmallSize, SecondaryBrush);
        var step = Scale.Step(Maximum - Minimum, 5);
        var ticks = Scale.Ticks(Minimum, Maximum, 5);
        if (Orientation == Orientation.Horizontal)
        {
            // One line on top: label, state, value.
            var valueWidth = DrawValue(null, default, FontSize + 4, size.Width * 0.6);
            DrawValue(context, new Point(size.Width - valueWidth, 0), FontSize + 4, size.Width * 0.6);
            var label = Text(Label ?? "", FontSize, SecondaryBrush, maxWidth: size.Width - valueWidth - 12);
            context.DrawText(label, new Point(0, 3));
            var left = label.Width > 0 ? label.Width + 12 : 0;
            if (StateText.Length > 0 && size.Width - valueWidth - 12 - left > 40) DrawState(context, Tone, StateText, new Point(left, 4), size.Width - valueWidth - 12 - left);

            var top = (FontSize + 4) * 1.5;
            var body = new Rect(0, top, size.Width, Thickness(size.Height - top - 8 - small.Height));
            Body = body;
            DrawBody(context, body, false);
            foreach (var (from, to, tone) in HasRangeStrips ? RangeFractions() : [])
                context.DrawRectangle(BrushFor(tone), null, new Rect(body.X + from * body.Width, body.Bottom + 3, (to - from) * body.Width, 3));
            foreach (var tick in ticks)
            {
                var text = Text(Scale.Text(tick, step), SmallSize - 1, SecondaryBrush);
                var x = body.X + Fraction(tick) * body.Width;
                context.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, Math.Max(0, size.Width - text.Width)), body.Bottom + 8));
            }
            if (double.IsFinite(ShownSetpoint))
            {
                var x = body.X + Fraction(ShownSetpoint) * body.Width;
                context.DrawGeometry(Foreground, new Pen(Background, 1), Polygon(new(x, body.Top + 2), new(x + 5, body.Top - 7), new(x - 5, body.Top - 7)));
            }
        }
        else
        {
            // Label on top, value and state below.
            var label = Text(Label ?? "", FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(label, new Point((size.Width - label.Width) / 2, 0));
            var valueHeight = (FontSize + 6) * 1.35;
            var bottom = size.Height - valueHeight - small.Height - 4;
            var tickWidth = ticks.Count == 0 ? 0 : ticks.Max(t => Text(Scale.Text(t, step), SmallSize - 1, SecondaryBrush).Width);
            var thickness = Thickness(size.Width - tickWidth - 20);
            var total = thickness + 8 + tickWidth;
            var top = label.Height + 8;
            var body = new Rect((size.Width - total) / 2, top, thickness, Math.Max(bottom - top - 4, 4));
            Body = body;
            DrawBody(context, body, true);
            foreach (var (from, to, tone) in HasRangeStrips ? RangeFractions() : [])
                context.DrawRectangle(BrushFor(tone), null, new Rect(body.Right + 3, body.Bottom - to * body.Height, 3, (to - from) * body.Height));
            foreach (var tick in ticks)
            {
                var text = Text(Scale.Text(tick, step), SmallSize - 1, SecondaryBrush);
                context.DrawText(text, new Point(body.Right + 9, body.Bottom - Fraction(tick) * body.Height - text.Height / 2));
            }
            if (double.IsFinite(ShownSetpoint))
            {
                var y = body.Bottom - Fraction(ShownSetpoint) * body.Height;
                context.DrawGeometry(Foreground, new Pen(Background, 1), Polygon(new(body.Left + 2, y), new(body.Left - 7, y - 5), new(body.Left - 7, y + 5)));
            }
            var width = DrawValue(null, default, FontSize + 6, size.Width);
            DrawValue(context, new Point((size.Width - width) / 2, bottom), FontSize + 6, size.Width);
            if (StateText.Length > 0)
            {
                var state = Math.Min(StateWidth(StateText), size.Width);
                DrawState(context, Tone, StateText, new Point((size.Width - state) / 2, bottom + valueHeight), size.Width);
            }
        }
    }
}

/// <summary>Bar on a straight scale.</summary>
public class UiLinearGauge : UiStraightGauge
{
    private protected override double Thickness(double room) => Math.Clamp(room, 4, 14);

    private protected override void DrawBody(DrawingContext context, Rect body, bool vertical)
    {
        context.DrawRoundedRectangle(TrackBrush, null, body, 4, 4);
        if (!HasSignal) return;
        var f = Fraction(Value);
        var fill = vertical ? new Rect(body.X, body.Bottom - f * body.Height, body.Width, f * body.Height) : new Rect(body.X, body.Y, f * body.Width, body.Height);
        // Clipped, so that a short bar follows the track's round end.
        context.PushClip(new RectangleGeometry(body, 4, 4));
        context.DrawRectangle(ValueBrush, null, fill);
        context.Pop();
    }
}

/// <summary>Vessel filled to the value, for levels.</summary>
public class UiTankGauge : UiStraightGauge
{
    static UiTankGauge() => OrientationProperty.OverrideMetadata(typeof(UiTankGauge), new FrameworkPropertyMetadata(Orientation.Vertical));

    protected override Size NaturalSize => Orientation == Orientation.Vertical ? new(130, 220) : new(260, 110);

    private protected override double Thickness(double room) => Math.Clamp(room, 10, 90);

    private protected override void DrawBody(DrawingContext context, Rect body, bool vertical)
    {
        var round = Math.Min(Math.Min(body.Width, body.Height) / 3, 16);
        var inside = Rect.Inflate(body, -3, -3);
        if (HasSignal && inside is { Width: > 0, Height: > 0 })
        {
            // The level is measured on the full body, to agree with the ticks.
            var level = body.Bottom - Fraction(Value) * body.Height;
            context.PushClip(new RectangleGeometry(inside, round - 3, round - 3));
            context.PushOpacity(0.75);
            // A level is a height, so a lying vessel fills along its scale instead.
            context.DrawRectangle(ValueBrush, null, vertical ? new Rect(body.X, level, body.Width, body.Bottom - level) : new Rect(body.X, body.Y, Fraction(Value) * body.Width, body.Height));
            context.Pop();
            context.Pop();
        }
        context.DrawRoundedRectangle(null, new Pen(LineBrush, 1.5), body, round, round);
    }
}

/// <summary>Row of lamps that light up to the value. Each lamp has the color of its own range.</summary>
public class UiLedBar : UiStraightGauge
{
    public static readonly DependencyProperty SegmentsProperty = DependencyProperty.Register(nameof(Segments), typeof(int), typeof(UiLedBar),
        new FrameworkPropertyMetadata(20, FrameworkPropertyMetadataOptions.AffectsRender), v => (int)v is >= 1 and <= 200);
    public static readonly DependencyProperty HoldPeakProperty = DependencyProperty.Register(nameof(HoldPeak), typeof(bool), typeof(UiLedBar),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiLedBar)d).ResetPeak()));
    private static readonly DependencyPropertyKey PeakKey = DependencyProperty.RegisterReadOnly(nameof(Peak), typeof(double), typeof(UiLedBar),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PeakProperty = PeakKey.DependencyProperty;

    public int Segments { get => (int)GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }
    /// <summary>Keeps the lamp of the highest value lit until <see cref="ResetPeak"/>.</summary>
    public bool HoldPeak { get => (bool)GetValue(HoldPeakProperty); set => SetValue(HoldPeakProperty, value); }
    public double Peak => (double)GetValue(PeakProperty);
    public void ResetPeak() => SetValue(PeakKey, HoldPeak && HasSignal ? Value : double.NaN);

    /// <summary>Lamps lit now. Any value above the minimum lights the first.</summary>
    public int LitSegments => HasSignal ? LampsFor(Value) : 0;

    private int LampsFor(double value) => Fraction(value) is > 0 and var f ? Math.Max(1, (int)Math.Round(f * Segments, MidpointRounding.AwayFromZero)) : 0;

    protected override void Update()
    {
        base.Update();
        if (HoldPeak && HasSignal && !(Value <= Peak)) SetValue(PeakKey, Value);
    }

    private protected override double Thickness(double room) => Math.Clamp(room, 4, 20);

    private protected override void DrawBody(DrawingContext context, Rect body, bool vertical)
    {
        var pitch = (vertical ? body.Height : body.Width) / Segments;
        var gap = Math.Min(2, pitch / 3);
        var lit = LitSegments;
        var peak = HoldPeak && double.IsFinite(Peak) ? LampsFor(Peak) : 0;
        for (var i = 0; i < Segments; i++)
        {
            var tone = RangeAt(Minimum + (i + 0.5) / Segments * (Maximum - Minimum))?.Tone ?? Controls.Tone.Accent;
            var lamp = vertical ? new Rect(body.X, body.Bottom - (i + 1) * pitch + gap / 2, body.Width, pitch - gap) : new Rect(body.X + i * pitch + gap / 2, body.Y, pitch - gap, body.Height);
            context.PushOpacity(i < lit || i + 1 == peak ? 1 : 0.18);
            context.DrawRoundedRectangle(BrushFor(tone), null, lamp, 1.5, 1.5);
            context.Pop();
        }
    }
}

/// <summary>One large number with its unit and state.</summary>
public class UiReadout : UiGauge
{
    protected override Size NaturalSize => new(170, 84);

    protected override void Draw(DrawingContext context, Size size)
    {
        var label = Text(Label ?? "", FontSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(label, default);
        var stateHeight = Text("0", SmallSize, Foreground).Height;
        var top = label.Height;
        var valueSize = Math.Clamp((size.Height - top - stateHeight - 2) / 1.35, 10, 72);
        DrawValue(context, new Point(0, top), valueSize, size.Width);
        if (StateText.Length > 0) DrawState(context, Tone, StateText, new Point(0, top + valueSize * 1.35), size.Width);
    }
}
