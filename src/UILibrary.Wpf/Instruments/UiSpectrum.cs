using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A named frequency on a spectrum, such as a station.</summary>
public class SpectrumMarker : Freezable
{
    public static readonly DependencyProperty FrequencyProperty = DependencyProperty.Register(nameof(Frequency), typeof(double), typeof(SpectrumMarker), new PropertyMetadata(double.NaN));
    public static readonly DependencyProperty NameProperty = DependencyProperty.Register(nameof(Name), typeof(string), typeof(SpectrumMarker), new PropertyMetadata(""));

    /// <summary>In Hz.</summary>
    public double Frequency { get => (double)GetValue(FrequencyProperty); set => SetValue(FrequencyProperty, value); }
    public string Name { get => (string)GetValue(NameProperty); set => SetValue(NameProperty, value); }

    protected override Freezable CreateInstanceCore() => new SpectrumMarker();
}

/// <summary>Live spectrum of a receiver: the level at each frequency, with an average, held peaks, markers and the filter. Click or drag the filter to tune, drag elsewhere to
/// move the range, and zoom with Ctrl+wheel.</summary>
public class UiSpectrum : UiSpectrumBase
{
    private const double AxisHeight = 22;

    public static readonly DependencyProperty AveragingProperty = DependencyProperty.Register(nameof(Averaging), typeof(int), typeof(UiSpectrum), Meta(1, (d, _) => ((UiSpectrum)d)._averaged = 0), v => (int)v >= 1);
    public static readonly DependencyProperty HoldPeakProperty = DependencyProperty.Register(nameof(HoldPeak), typeof(bool), typeof(UiSpectrum), Meta(false, (d, _) => ((UiSpectrum)d).ResetPeak()));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(UiSpectrum), Meta("dBm"));
    public static readonly DependencyProperty MarkersProperty = DependencyProperty.Register(nameof(Markers), typeof(FreezableCollection<SpectrumMarker>), typeof(UiSpectrum), Meta(null));

    private SpectrumSweep? _sweep;
    private float[] _trace = [], _power = [];
    private float[]? _peak;
    private int _averaged;

    public UiSpectrum() => Markers = [];

    /// <summary>Over how many sweeps the line is averaged. 1 shows each as it comes.</summary>
    public int Averaging { get => (int)GetValue(AveragingProperty); set => SetValue(AveragingProperty, value); }
    /// <summary>Adds a line at the strongest level since the last <see cref="ResetPeak"/>.</summary>
    public bool HoldPeak { get => (bool)GetValue(HoldPeakProperty); set => SetValue(HoldPeakProperty, value); }
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public FreezableCollection<SpectrumMarker> Markers { get => (FreezableCollection<SpectrumMarker>)GetValue(MarkersProperty); set => SetValue(MarkersProperty, value); }

    protected override Size NaturalSize => new(640, 260);
    private protected override Rect Plot => new(ScaleWidth, 0, Math.Max(ActualWidth - ScaleWidth, 1), Math.Max(ActualHeight - AxisHeight, 1));

    public void ResetPeak()
    {
        _peak = null;
        InvalidateVisual();
    }

    /// <summary>The averaged level, or NaN outside the sweep.</summary>
    internal double TraceAt(double frequency) => At(_trace, frequency);
    internal double PeakAt(double frequency) => _peak is null ? double.NaN : At(_peak, frequency);
    private double At(float[] levels, double frequency) => _sweep is { } s && frequency >= s.Low && frequency <= s.High
        ? levels[Math.Min((int)((frequency - s.Low) / (s.High - s.Low) * levels.Length), levels.Length - 1)] : double.NaN;

    private protected override void Forget() => (_sweep, _peak, _averaged) = (null, null, 0);

    private protected override void Take(SpectrumSweep sweep)
    {
        // Levels of other frequencies have nothing to do with these.
        if (_sweep is null || !_sweep.HasSameBins(sweep)) Forget();
        _sweep = sweep;
        var levels = sweep.Levels;
        if (_trace.Length != levels.Length) (_trace, _power) = (new float[levels.Length], new float[levels.Length]);
        if (Averaging == 1) levels.CopyTo(_trace);
        else
        {
            // Of the power, not of the decibels: those would give noise 2.5 dB too low.
            _averaged = Math.Min(_averaged + 1, Averaging);
            for (var i = 0; i < levels.Length; i++)
            {
                var power = MathF.Pow(10, levels[i] / 10);
                if (!float.IsFinite(power)) power = 0;
                _power[i] = _averaged == 1 ? power : _power[i] + (power - _power[i]) / _averaged;
                _trace[i] = 10 * MathF.Log10(_power[i]);
            }
        }
        if (!HoldPeak) return;
        if (_peak is null) _peak = [.. levels];
        else for (var i = 0; i < levels.Length; i++) if (levels[i] > _peak[i] || float.IsNaN(_peak[i])) _peak[i] = levels[i];
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        var plot = Plot;
        if (plot.Width < 20 || plot.Height < 20) return;
        context.DrawRectangle(DisplayBrush, null, plot);
        DrawLevels(context, plot);
        if (Band is not { } band) return;
        DrawFrequencies(context, plot, band);

        context.PushClip(new RectangleGeometry(plot));
        DrawTuning(context, plot, shade: 0.22, line: 1);
        if (_sweep is { } sweep)
        {
            var points = new float[(int)Math.Max(plot.Width, 1)];
            if (_peak is not null)
            {
                sweep.Sample(_peak, band.Low, band.High, points);
                context.DrawGeometry(null, new Pen(WarningBrush, 1), Line(points, plot, closed: false));
            }
            sweep.Sample(_trace, band.Low, band.High, points);
            context.PushOpacity(0.2);
            context.DrawGeometry(AccentBrush, null, Line(points, plot, closed: true));
            context.Pop();
            context.DrawGeometry(null, new Pen(Foreground, 1), Line(points, plot, closed: false));
        }
        DrawMarkers(context, plot, band);
        if (!string.IsNullOrEmpty(Label)) context.DrawText(Text(Label, SmallSize, SecondaryBrush, maxWidth: plot.Width / 3), new Point(plot.Left + 8, plot.Top + 5));
        if (Pointer is { } pointer) DrawPointer(context, plot, pointer);
        context.Pop();
    }

    private double YOf(double level, Rect plot) => plot.Bottom - ToFraction(level) * plot.Height;

    private void DrawLevels(DrawingContext context, Rect plot)
    {
        if (!(Maximum > Minimum)) return;
        var count = Math.Max((int)(plot.Height / 34), 2);
        var step = Scale.Step(Maximum - Minimum, count);
        foreach (var tick in Scale.Ticks(Minimum, Maximum, count))
        {
            var y = Math.Round(YOf(tick, plot)) + 0.5;
            Grid(context, new Point(plot.Left, y), new Point(plot.Right, y));
            var text = Text(Scale.Text(tick, step), SmallSize - 1, SecondaryBrush);
            context.DrawText(text, new Point(ScaleWidth - 6 - text.Width, Math.Clamp(y - text.Height / 2, 0, plot.Bottom - text.Height)));
        }
    }

    private void DrawFrequencies(DrawingContext context, Rect plot, SpectrumBand band)
    {
        var (unit, name) = band.High >= 1e6 ? (1e6, "MHz") : band.High >= 1e3 ? (1e3, "kHz") : (1.0, "Hz");
        var count = Math.Max((int)(plot.Width / 90), 1);
        var step = Scale.Step(band.Span / unit, count);
        foreach (var tick in Scale.Ticks(band.Low / unit, band.High / unit, count))
        {
            var x = Math.Round(XOf(tick * unit)) + 0.5;
            Grid(context, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var text = Text(Scale.Text(tick, step), SmallSize - 1, SecondaryBrush);
            if (x - text.Width / 2 >= plot.Left - 4 && x + text.Width / 2 <= plot.Right) context.DrawText(text, new Point(x - text.Width / 2, plot.Bottom + 4));
        }
        var label = Text(name, SmallSize - 1, SecondaryBrush);
        context.DrawText(label, new Point(Math.Max(ScaleWidth - 6 - label.Width, 0), plot.Bottom + 4));
    }

    private void Grid(DrawingContext context, Point from, Point to)
    {
        context.PushOpacity(0.3);
        context.DrawLine(new Pen(LineBrush, 1), from, to);
        context.Pop();
    }

    private StreamGeometry Line(float[] levels, Rect plot, bool closed)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var isOpen = false;
            var x = plot.Left;
            var wide = plot.Width / levels.Length;
            for (var i = 0; i < levels.Length; i++, x += wide)
            {
                if (float.IsNaN(levels[i]))
                {
                    if (isOpen && closed) g.LineTo(new Point(x - wide / 2, plot.Bottom), false, false);
                    isOpen = false;
                    continue;
                }
                var point = new Point(x + wide / 2, YOf(levels[i], plot));
                if (isOpen) { g.LineTo(point, true, false); continue; }
                g.BeginFigure(closed ? new Point(point.X, plot.Bottom) : point, closed, closed);
                if (closed) g.LineTo(point, false, false);
                isOpen = true;
            }
            if (isOpen && closed) g.LineTo(new Point(x - wide / 2, plot.Bottom), false, false);
        }
        geometry.Freeze();
        return geometry;
    }

    private void DrawMarkers(DrawingContext context, Rect plot, SpectrumBand band)
    {
        foreach (var marker in Markers ?? [])
        {
            if (!(marker.Frequency >= band.Low && marker.Frequency <= band.High)) continue;
            var x = Math.Round(XOf(marker.Frequency)) + 0.5;
            context.DrawLine(new Pen(AccentBrush, 1) { DashStyle = DashStyles.Dash }, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var text = Text(marker.Name, SmallSize - 1, AccentBrush, maxWidth: 120);
            var left = x + 4 + text.Width > plot.Right ? x - 4 - text.Width : x + 4;
            context.DrawText(text, new Point(left, plot.Top + 24));
        }
    }

    private void DrawPointer(DrawingContext context, Rect plot, Point pointer)
    {
        var frequency = FrequencyAt(pointer.X);
        var level = TraceAt(frequency);
        var words = SpectrumBand.Text(frequency) + " Hz" + (double.IsFinite(level) ? "   " + level.ToString("0", CultureInfo.CurrentCulture) + " " + Unit : "");
        var text = Text(words, SmallSize, Foreground);
        context.DrawText(text, new Point(plot.Right - text.Width - 8, plot.Top + 5));
    }
}
