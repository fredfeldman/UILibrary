using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Instruments;

/// <summary>A needle meter for the strength of a received signal in dBm. The scale has S1 to S9 in steps of 6 dB, then up to 60 dB over S9 closer together. The part over S9 is red.</summary>
public class UiSignalMeter : UiGauge
{
    private const double Sweep = 100, SPart = 0.6, SUnit = 6;

    public static readonly DependencyProperty S9LevelProperty = DependencyProperty.Register(nameof(S9Level), typeof(double), typeof(UiSignalMeter),
        new FrameworkPropertyMetadata(-73.0, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiSignalMeter)d).FitScale()), v => double.IsFinite((double)v));
    public static readonly DependencyProperty PeakTimeProperty = DependencyProperty.Register(nameof(PeakTime), typeof(TimeSpan), typeof(UiSignalMeter),
        new FrameworkPropertyMetadata(TimeSpan.FromSeconds(2), FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiSignalMeter)d).ResetPeak()), v => (TimeSpan)v >= TimeSpan.Zero && (TimeSpan)v < TimeSpan.FromDays(1));

    private readonly DispatcherTimer _timer = new();
    private double _peak = double.NaN;

    static UiSignalMeter() => UnitProperty.OverrideMetadata(typeof(UiSignalMeter), new FrameworkPropertyMetadata("dBm"));

    public UiSignalMeter()
    {
        _timer.Tick += (_, _) => ResetPeak();
        FitScale();
    }

    /// <summary>The level of S9 in dBm: by convention -73 below 30 MHz and -93 above. The scale follows it.</summary>
    public double S9Level { get => (double)GetValue(S9LevelProperty); set => SetValue(S9LevelProperty, value); }
    /// <summary>How long the strongest level stays marked. Zero for no mark.</summary>
    public TimeSpan PeakTime { get => (TimeSpan)GetValue(PeakTimeProperty); set => SetValue(PeakTimeProperty, value); }
    /// <summary>The strongest level of the last moments, or NaN.</summary>
    public double Peak => _peak;

    /// <summary>The value as amateurs say it, such as S7 or S9+20.</summary>
    public string SignalText => !HasSignal ? "—" : Value >= S9Level
        ? "S9" + (Math.Round(Value - S9Level) is > 0 and var over ? "+" + over.ToString("0", CultureInfo.CurrentCulture) : "")
        : "S" + Math.Max(Math.Floor(9 + (Value - S9Level) / SUnit + 1e-9), 0).ToString("0", CultureInfo.CurrentCulture);

    public override string Description => HasSignal ? $"{SignalText}, {base.Description}" : base.Description;

    protected override Size NaturalSize => new(280, 150);

    public void ResetPeak()
    {
        _timer.Stop();
        _peak = double.NaN;
        InvalidateVisual();
    }

    private void FitScale()
    {
        SetCurrentValue(MinimumProperty, S9Level - 9 * SUnit);
        SetCurrentValue(MaximumProperty, S9Level + 60);
        Update();
    }

    protected override void Update()
    {
        base.Update();
        if (_timer is null || PeakTime == TimeSpan.Zero || !HasSignal || Value < _peak) return;
        _peak = Value;
        _timer.Interval = PeakTime;
        _timer.Stop();
        _timer.Start();
    }

    /// <summary>The place on the scale, 0 to 1.</summary>
    internal double Place(double level) => Math.Clamp(level <= S9Level ? (level - S9Level + 9 * SUnit) / (9 * SUnit) * SPart : SPart + (level - S9Level) / 60 * (1 - SPart), 0, 1);

    protected override void Draw(DrawingContext context, Size size)
    {
        var label = SmallSize;
        var half = Sweep / 2 * Math.PI / 180;
        var radius = Math.Min((size.Width - 2 * (label + 14)) / 2 / Math.Sin(half), (size.Height - label * 3.6) / 0.62);
        if (radius < 40) { DrawWords(context, size, size.Height / 2 - FontSize); return; }
        var center = new Point(size.Width / 2, label * 1.8 + radius);

        Arc(0, SPart, AccentBrush);
        Arc(SPart, 1, DangerBrush);
        for (var s = 0; s <= 9; s++) Tick(s / 9.0 * SPart, s % 2 == 1 ? s.ToString(CultureInfo.CurrentCulture) : "", AccentBrush, Foreground);
        for (var over = 10; over <= 60; over += 10) Tick(SPart + over / 60.0 * (1 - SPart), over % 20 == 0 ? "+" + over.ToString(CultureInfo.CurrentCulture) : "", DangerBrush, DangerBrush);

        DrawWords(context, size, Math.Min(center.Y - radius * 0.55, size.Height - FontSize * 2.6));
        if (HasSignal)
        {
            if (_peak > Value) context.DrawLine(new Pen(WarningBrush, 2), At(radius - 10, Place(_peak)), At(radius + 4, Place(_peak)));
            context.DrawLine(new Pen(Foreground, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, At(radius * 0.72, Place(Value)), At(radius + 2, Place(Value)));
        }

        Point At(double r, double place)
        {
            var angle = -Math.PI / 2 - half + 2 * half * place;
            return new Point(center.X + r * Math.Cos(angle), center.Y + r * Math.Sin(angle));
        }

        void Arc(double from, double to, Brush? brush)
        {
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(At(radius, from), false, false);
                g.ArcTo(At(radius, to), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
            context.DrawGeometry(null, new Pen(brush, 3), geometry);
        }

        void Tick(double place, string text, Brush? line, Brush? words)
        {
            context.DrawLine(new Pen(line, 1.5), At(radius, place), At(radius + (text.Length > 0 ? 6 : 4), place));
            if (text.Length == 0) return;
            var formatted = Text(text, label, words);
            var at = At(radius + 9 + formatted.Height / 2, place);
            context.DrawText(formatted, new Point(at.X - formatted.Width / 2, at.Y - formatted.Height / 2));
        }
    }

    private void DrawWords(DrawingContext context, Size size, double y)
    {
        var strength = Text(SignalText, FontSize * 1.5, Foreground, bold: true);
        context.DrawText(strength, new Point((size.Width - strength.Width) / 2, y));
        var words = Text(HasSignal ? $"{ValueText} {Unit}" : StateText, SmallSize, SecondaryBrush);
        context.DrawText(words, new Point((size.Width - words.Width) / 2, y + strength.Height));
        if (!string.IsNullOrEmpty(Label)) context.DrawText(Text(Label, SmallSize, SecondaryBrush, maxWidth: size.Width * 0.4), new Point(4, size.Height - SmallSize * 1.5));
    }
}
