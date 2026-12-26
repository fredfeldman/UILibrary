using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Base of the spectrum and the waterfall: frequencies from left to right, the filter at the tuned frequency, and tuning with mouse and keys.</summary>
public abstract class UiSpectrumBase : UiInstrument
{
    /// <summary>Room for the scale on the left. Both have the same, so that they line up below each other.</summary>
    private protected const double ScaleWidth = 46;
    private const double Grip = 4;

    private protected static FrameworkPropertyMetadata Meta(object? value, PropertyChangedCallback? changed = null) => new(value, FrameworkPropertyMetadataOptions.AffectsRender, changed);
    private static bool IsFinite(object value) => double.IsFinite((double)value);

    public static readonly DependencyProperty BandProperty = DependencyProperty.Register(nameof(Band), typeof(SpectrumBand), typeof(UiSpectrumBase),
        Meta(null, (d, e) => ((UiSpectrumBase)d).ChangeBand((SpectrumBand?)e.OldValue, (SpectrumBand?)e.NewValue)));
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(UiSpectrumBase), Meta(-130.0), IsFinite);
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(UiSpectrumBase), Meta(-30.0), IsFinite);
    public static readonly DependencyProperty DisplayBrushProperty = DependencyProperty.Register(nameof(DisplayBrush), typeof(Brush), typeof(UiSpectrumBase), Meta(Brushes.Black));

    private enum Drag { None, View, Tune, FilterLow, FilterHigh }
    private Drag _drag;
    private double _dragX, _dragValue;
    private bool _hasMoved;
    private int _wheel;
    private protected Point? Pointer;

    static UiSpectrumBase() => FocusableProperty.OverrideMetadata(typeof(UiSpectrumBase), new FrameworkPropertyMetadata(true));

    /// <summary>The range, the tuning and the sweeps. Give a spectrum and a waterfall the same one.</summary>
    public SpectrumBand? Band { get => (SpectrumBand?)GetValue(BandProperty); set => SetValue(BandProperty, value); }
    /// <summary>The weakest level shown, in the unit of the sweeps.</summary>
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    /// <summary>The strongest level shown.</summary>
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>Behind the signal.</summary>
    public Brush? DisplayBrush { get => (Brush?)GetValue(DisplayBrushProperty); set => SetValue(DisplayBrushProperty, value); }

    public override string Description => Band is { } band
        ? UiTexts.Fill($"Tuned to {SpectrumBand.Text(band.Frequency)} Hz") + (band.Newest?.LevelAt(band.Frequency) is { } level && double.IsFinite(level) ? $", {level:0} dB" : "")
        : UiTexts.Get("No signal");

    /// <summary>Where the signal is drawn.</summary>
    private protected abstract Rect Plot { get; }
    private protected abstract void Take(SpectrumSweep sweep);
    private protected abstract void Forget();

    internal double XOf(double frequency) => Band is { } band ? Plot.X + (frequency - band.Low) / band.Span * Plot.Width : 0;
    internal double FrequencyAt(double x) => Band is { } band ? band.Low + (x - Plot.X) / Plot.Width * band.Span : 0;
    private protected float ToFraction(double level) => Maximum > Minimum && level > Minimum ? (float)Math.Min((level - Minimum) / (Maximum - Minimum), 1) : 0;

    private void ChangeBand(SpectrumBand? old, SpectrumBand? now)
    {
        // Weak, because the band can outlive this.
        if (old is not null)
        {
            PropertyChangedEventManager.RemoveHandler(old, OnBandChanged, "");
            WeakEventManager<SpectrumBand, EventArgs>.RemoveHandler(old, nameof(SpectrumBand.SweepAdded), OnSweep);
        }
        Forget();
        if (now is null) return;
        PropertyChangedEventManager.AddHandler(now, OnBandChanged, "");
        WeakEventManager<SpectrumBand, EventArgs>.AddHandler(now, nameof(SpectrumBand.SweepAdded), OnSweep);
        if (now.Newest is { } sweep) Take(sweep);
    }

    private void OnBandChanged(object? sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
        if (e.PropertyName == nameof(SpectrumBand.Frequency)) RaiseDescriptionChanged("");
    }

    private void OnSweep(object? sender, EventArgs e)
    {
        Take(Band!.Newest!);
        InvalidateVisual();
    }

    private protected void DrawTuning(DrawingContext context, Rect plot, double shade, double line)
    {
        if (Band is not { } band) return;
        double left = Math.Max(XOf(band.Frequency + band.FilterLow), plot.Left), right = Math.Min(XOf(band.Frequency + band.FilterHigh), plot.Right);
        if (right > left)
        {
            context.PushOpacity(shade);
            context.DrawRectangle(AccentBrush, null, new Rect(left, plot.Top, right - left, plot.Height));
            context.Pop();
        }
        var x = XOf(band.Frequency);
        if (x < plot.Left || x > plot.Right) return;
        context.PushOpacity(line);
        context.DrawLine(new Pen(DangerBrush, 1.5), new Point(x, plot.Top), new Point(x, plot.Bottom));
        context.Pop();
    }

    // ---- Tuning ----

    /// <summary>The edges of the filter come first, but in a narrow filter only near them on the outside, so that its middle can be dragged too.</summary>
    private Drag PartAt(double x)
    {
        if (Band is not { } band) return Drag.None;
        double left = XOf(band.Frequency + band.FilterLow), right = XOf(band.Frequency + band.FilterHigh);
        var inside = Math.Min(Grip, (right - left) / 4);
        if (x >= left - Grip && x <= left + inside) return Drag.FilterLow;
        if (x <= right + Grip && x >= right - inside) return Drag.FilterHigh;
        return x > left && x < right ? Drag.Tune : Drag.View;
    }

    internal void StartDrag(double x)
    {
        if (Band is not { } band) return;
        _drag = PartAt(x);
        (_dragX, _hasMoved) = (x, false);
        _dragValue = _drag switch { Drag.Tune => band.Frequency, Drag.FilterLow => band.FilterLow, Drag.FilterHigh => band.FilterHigh, _ => band.Center };
    }

    internal void DragTo(double x)
    {
        if (_drag == Drag.None || Band is not { } band) return;
        if (!_hasMoved && Math.Abs(x - _dragX) < 3) return;
        _hasMoved = true;
        var by = (x - _dragX) / Plot.Width * band.Span;
        var narrow = Math.Max(band.Span / Plot.Width * 2, 1); // the least width of the filter
        switch (_drag)
        {
            case Drag.View: band.Center = _dragValue - by; break;
            // It stops at the edges of the view. Beyond them the view would jump under the mouse.
            case Drag.Tune:
                double least = Math.Ceiling(band.Low / band.Step), most = Math.Floor(band.High / band.Step);
                if (most >= least) band.TuneTo(Math.Clamp(Math.Round((_dragValue + by) / band.Step), least, most) * band.Step);
                break;
            case Drag.FilterLow: band.SetFilter(Math.Min(Math.Round(_dragValue + by), band.FilterHigh - narrow), band.FilterHigh); break;
            case Drag.FilterHigh: band.SetFilter(band.FilterLow, Math.Max(Math.Round(_dragValue + by), band.FilterLow + narrow)); break;
        }
    }

    /// <summary>A click without moving tunes there.</summary>
    internal void EndDrag(double x)
    {
        if (_drag != Drag.None && !_hasMoved) Band?.TuneTo(FrequencyAt(x));
        _drag = Drag.None;
    }

    internal void Turn(int delta, double x, bool zooms)
    {
        if (Band is not { } band) return;
        if (zooms) { band.ZoomBy(Math.Pow(1.25, delta / 120.0), FrequencyAt(x)); return; }
        // Fine wheels send parts of a step.
        _wheel += delta;
        var steps = _wheel / 120;
        _wheel -= steps * 120;
        if (steps != 0) band.TuneBy(steps);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        var at = e.GetPosition(this);
        if (Band is null || !Plot.Contains(at) || !CaptureMouse()) return;
        StartDrag(at.X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var at = e.GetPosition(this);
        if (IsMouseCaptured) DragTo(at.X);
        Pointer = Band is not null && Plot.Contains(at) ? at : null;
        Cursor = Pointer is null ? null : (_drag != Drag.None ? _drag : PartAt(at.X)) switch { Drag.FilterLow or Drag.FilterHigh => Cursors.SizeWE, Drag.Tune => Cursors.Hand, _ => Cursors.Cross };
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured) return;
        EndDrag(e.GetPosition(this).X);
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _drag = Drag.None;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Pointer = null;
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Handled || Band is null) return;
        Turn(e.Delta, e.GetPosition(this).X, Keyboard.Modifiers == ModifierKeys.Control);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Band is not { } band) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left: band.TuneBy(-1); break;
            case Key.Right: band.TuneBy(1); break;
            case Key.PageDown: band.TuneBy(-10); break;
            case Key.PageUp: band.TuneBy(10); break;
            case Key.Add or Key.OemPlus: band.ZoomBy(1.25, band.Frequency); break;
            case Key.Subtract or Key.OemMinus: band.ZoomBy(0.8, band.Frequency); break;
            case Key.Home: band.Center = band.Frequency; break;
            default: e.Handled = false; break;
        }
    }
}
