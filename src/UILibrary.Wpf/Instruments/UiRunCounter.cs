using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>How long a machine has run and how often it started, with the time left until its next service. It shows what it is told, and counts nothing itself.</summary>
public class UiRunCounter : UiInstrument
{
    private static DependencyProperty Add(string name) => DependencyProperty.Register(name, typeof(double), typeof(UiRunCounter),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiRunCounter)d).Update()));

    public static readonly DependencyProperty HoursProperty = Add(nameof(Hours));
    public static readonly DependencyProperty StartsProperty = Add(nameof(Starts));
    public static readonly DependencyProperty LastServiceProperty = Add(nameof(LastService));
    public static readonly DependencyProperty ServiceIntervalProperty = Add(nameof(ServiceInterval));
    public static readonly DependencyProperty WarnBeforeProperty = Add(nameof(WarnBefore));

    private string _description;

    public UiRunCounter() => _description = Description;

    /// <summary>The running hours. NaN has no signal.</summary>
    public double Hours { get => (double)GetValue(HoursProperty); set => SetValue(HoursProperty, value); }
    /// <summary>NaN, the default, leaves the starts out.</summary>
    public double Starts { get => (double)GetValue(StartsProperty); set => SetValue(StartsProperty, value); }
    /// <summary>The running hours at the last service. NaN, the default, is 0.</summary>
    public double LastService { get => (double)GetValue(LastServiceProperty); set => SetValue(LastServiceProperty, value); }
    /// <summary>The running hours from one service to the next. NaN, the default, shows no service.</summary>
    public double ServiceInterval { get => (double)GetValue(ServiceIntervalProperty); set => SetValue(ServiceIntervalProperty, value); }
    /// <summary>With how many hours left it warns. NaN, the default, is a tenth of the interval.</summary>
    public double WarnBefore { get => (double)GetValue(WarnBeforeProperty); set => SetValue(WarnBeforeProperty, value); }

    /// <summary>The hours until the next service, below zero when it is overdue. NaN without a signal or an interval.</summary>
    public double HoursLeft => double.IsFinite(Hours) && ServiceInterval is > 0 and < double.PositiveInfinity ? (double.IsFinite(LastService) ? LastService : 0) + ServiceInterval - Hours : double.NaN;
    /// <summary>Such as "Service in 320 h", "Service due" or "Service overdue by 40 h". Empty without an interval.</summary>
    public string ServiceText => !double.IsFinite(HoursLeft) ? "" : HoursLeft <= -1 ? UiTexts.Fill($"Service overdue by {Number(Math.Floor(-HoursLeft))} h") : HoursLeft < 1 ? UiTexts.Get("Service due") : UiTexts.Fill($"Service in {Number(Math.Floor(HoursLeft))} h");
    public Tone Tone => !double.IsFinite(HoursLeft) ? Tone.Neutral : HoursLeft < 1 ? Tone.Danger : HoursLeft <= (double.IsFinite(WarnBefore) ? WarnBefore : ServiceInterval / 10) ? Tone.Warning : Tone.Success;

    private static string Number(double value) => value.ToString("#,0", CultureInfo.CurrentCulture);
    /// <summary>Rounded down, as a counter shows them.</summary>
    private string HoursText => double.IsFinite(Hours) ? Number(Math.Floor(Hours)) : "—";

    public override string Description => (double.IsFinite(Hours) ? $"{HoursText} h" : UiTexts.Get("No signal")) + (double.IsFinite(Starts) ? UiTexts.Fill($", {Number(Starts)} starts") : "") + (ServiceText.Length > 0 ? $", {char.ToLowerInvariant(ServiceText[0])}{ServiceText[1..]}" : "");

    protected override Size NaturalSize => new(240, double.IsNaN(ServiceInterval) ? FontSize * 4.2 + 6 : FontSize * 5.5 + 22);

    private void Update()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateMeasure();
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        double y = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var label = Text(Label, FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(label, default);
            y = label.Height + 2;
        }
        var number = FontSize * 1.9;
        var hours = Text(HoursText, number, Foreground, bold: true);
        for (; hours.Width > size.Width - 20 && number > 9; number *= 0.9) hours = Text(HoursText, number, Foreground, bold: true);
        context.DrawText(hours, new Point(0, y));
        var unit = Text(double.IsFinite(Hours) ? "h" : "", FontSize, SecondaryBrush);
        context.DrawText(unit, new Point(hours.Width + 5, y + hours.Baseline - unit.Baseline));
        if (double.IsFinite(Starts))
        {
            var starts = Text(UiTexts.Fill($"{Number(Starts)} starts"), FontSize, SecondaryBrush);
            if (hours.Width + unit.Width + 24 + starts.Width <= size.Width) context.DrawText(starts, new Point(size.Width - starts.Width, y + hours.Baseline - starts.Baseline));
        }
        y += hours.Height + 4;
        if (!double.IsFinite(HoursLeft) || y + 8 > size.Height) return;
        // The bar fills up to the service.
        var bar = new Rect(0, y, size.Width, 8);
        context.DrawRoundedRectangle(TrackBrush, null, bar, 4, 4);
        context.PushClip(new RectangleGeometry(bar, 4, 4));
        context.DrawRectangle(BrushFor(Tone), null, new Rect(0, y, size.Width * Math.Clamp(1 - HoursLeft / ServiceInterval, 0, 1), 8));
        context.Pop();
        DrawState(context, Tone, ServiceText, new Point(0, y + 13), size.Width);
    }
}
