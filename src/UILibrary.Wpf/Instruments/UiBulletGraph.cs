using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// A bar for the value on shaded ranges, such as poor, fair and good, with a line across at the target. It says more in less room than a dial.
/// The target is the <see cref="UiGauge.Setpoint"/>.
/// </summary>
public class UiBulletGraph : UiStraightGauge
{
    private protected override double Thickness(double room) => Math.Clamp(room, 8, 26);
    private protected override double ShownSetpoint => double.NaN; // the line stands for it
    private protected override bool HasRangeStrips => false;

    public override string Description => base.Description + (double.IsFinite(Setpoint) ? UiTexts.Fill($", target {Setpoint.ToString(Format, CultureInfo.CurrentCulture)} {Unit}").TrimEnd() : "");

    private protected override void DrawBody(DrawingContext context, Rect body, bool vertical)
    {
        Rect Part(double from, double to, double thickness)
        {
            var inset = (1 - thickness) / 2;
            return vertical ? new Rect(body.X + body.Width * inset, body.Bottom - to * body.Height, body.Width * thickness, Math.Max((to - from) * body.Height, 0))
                : new Rect(body.X + from * body.Width, body.Y + body.Height * inset, Math.Max((to - from) * body.Width, 0), body.Height * thickness);
        }

        context.DrawRectangle(TrackBrush, null, body);
        // Shades of one color, the lowest range darkest. The ranges have no colors of their own, so that the bar stands out.
        var ranges = RangeFractions().OrderBy(r => r.From).ToArray();
        for (var i = 0; i < ranges.Length; i++)
        {
            context.PushOpacity(0.34 * (ranges.Length - i) / ranges.Length);
            context.DrawRectangle(SecondaryBrush, null, Part(ranges[i].From, ranges[i].To, 1));
            context.Pop();
        }
        if (HasSignal)
        {
            // From zero when the scale has one, since the length is what one compares.
            var zero = Fraction(Math.Clamp(0, Math.Min(Minimum, Maximum), Math.Max(Minimum, Maximum)));
            var value = Fraction(Value);
            context.DrawRectangle(ValueBrush, null, Part(Math.Min(zero, value), Math.Max(zero, value), 0.36));
        }
        if (!double.IsFinite(Setpoint)) return;
        var line = Part(Fraction(Setpoint), Fraction(Setpoint), 0.74);
        var (a, b) = vertical ? (line.TopLeft, line.TopRight) : (line.TopLeft, line.BottomLeft);
        context.DrawLine(new Pen(Background ?? TrackBrush, 6), a, b);
        context.DrawLine(new Pen(Foreground, 3), a, b);
    }
}
