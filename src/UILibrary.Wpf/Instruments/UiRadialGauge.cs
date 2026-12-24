using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Dial over three quarters of a circle, with ranges, ticks and an optional setpoint.</summary>
public class UiRadialGauge : UiGauge
{
    private const double Start = 135, Sweep = 270;

    protected override Size NaturalSize => new(200, 200);

    protected override void Draw(DrawingContext context, Size size)
    {
        var center = new Point(size.Width / 2, size.Height / 2);
        var radius = Math.Min(size.Width, size.Height) / 2 - 2;
        if (radius < 20) return;
        var thickness = Math.Max(radius * 0.1, 5);
        var track = radius - 6 - thickness / 2;

        foreach (var (from, to, tone) in RangeFractions()) Arc(radius - 1.5, from, to, 3, BrushFor(tone), round: false);
        Arc(track, 0, 1, thickness, TrackBrush, round: true);
        var fraction = Fraction(Value);
        if (HasSignal && fraction > 0) Arc(track, 0, fraction, thickness, ValueBrush, round: true);

        var inner = track - thickness / 2;
        if (radius >= 70)
        {
            var step = Scale.Step(Maximum - Minimum, 5);
            foreach (var tick in Scale.Ticks(Minimum, Maximum, 5))
            {
                context.DrawLine(new Pen(LineBrush, 1), At(inner - 3, Fraction(tick)), At(inner - 8, Fraction(tick)));
                var text = Text(Scale.Text(tick, step), SmallSize - 1, SecondaryBrush);
                var at = At(inner - 12 - Math.Max(text.Width, text.Height) / 2, Fraction(tick));
                context.DrawText(text, new Point(at.X - text.Width / 2, at.Y - text.Height / 2));
            }
        }
        if (HasSignal) context.DrawLine(new Pen(Foreground, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, At(inner - 2, fraction), At(radius - 5, fraction));
        if (double.IsFinite(Setpoint))
        {
            var f = Fraction(Setpoint);
            var tip = At(track + thickness / 2 - 1, f);
            var along = At(1, f) - center;
            var across = new Vector(-along.Y, along.X) * 5;
            context.DrawGeometry(Foreground, new Pen(Background, 1), Polygon(tip, tip + along * 9 + across, tip + along * 9 - across));
        }

        var room = radius * 0.95;
        var valueSize = radius * 0.34;
        var width = DrawValue(null, default, valueSize, room);
        DrawValue(context, new Point(center.X - width / 2, center.Y - valueSize * 0.72), valueSize, room);
        var y = center.Y + valueSize * 0.62;
        if (StateText.Length > 0)
        {
            var state = Math.Min(StateWidth(StateText), room);
            DrawState(context, Tone, StateText, new Point(center.X - state / 2, y), room);
        }
        if (!string.IsNullOrEmpty(Label))
        {
            var label = Text(Label, FontSize, SecondaryBrush, maxWidth: radius * 1.25);
            context.DrawText(label, new Point(center.X - label.Width / 2, center.Y + radius - label.Height - 1));
        }

        Point At(double r, double f)
        {
            var angle = (Start + Sweep * f) * Math.PI / 180;
            return new Point(center.X + r * Math.Cos(angle), center.Y + r * Math.Sin(angle));
        }

        void Arc(double r, double from, double to, double width, Brush? brush, bool round)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(At(r, from), false, false);
                g.ArcTo(At(r, to), new Size(r, r), 0, (to - from) * Sweep > 180, SweepDirection.Clockwise, true, false);
            }
            var cap = round ? PenLineCap.Round : PenLineCap.Flat;
            context.DrawGeometry(null, new Pen(brush, width) { StartLineCap = cap, EndLineCap = cap }, geometry);
        }
    }
}
