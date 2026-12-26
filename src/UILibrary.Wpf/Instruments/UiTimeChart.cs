using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// Base of the charts over time. The user zooms with Ctrl and the mouse wheel or + and -, and looks back by dragging, with Page Up and Page Down. End follows the newest reading again,
/// and a double-click goes back to how it was.
/// </summary>
public abstract class UiTimeChart : UiChart
{
    private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(1);

    public static readonly DependencyProperty SpanProperty = DependencyProperty.Register(nameof(Span), typeof(TimeSpan), typeof(UiTimeChart),
        new FrameworkPropertyMetadata(TimeSpan.Zero, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiTimeChart)d).OnSpanSet()), v => (TimeSpan)v >= TimeSpan.Zero);
    public static readonly DependencyProperty ViewTimeProperty = DependencyProperty.Register(nameof(ViewTime), typeof(DateTime?), typeof(UiTimeChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiTimeChart)d).ClearPointer()));
    public static readonly DependencyProperty TimeViewProperty = DependencyProperty.Register(nameof(TimeView), typeof(ChartTimeView), typeof(UiTimeChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) =>
        {
            ((ChartTimeView?)e.OldValue)?.Remove((UiTimeChart)d);
            ((ChartTimeView?)e.NewValue)?.Add((UiTimeChart)d);
        }));
    public static readonly DependencyProperty AllowZoomProperty = DependencyProperty.Register(nameof(AllowZoom), typeof(bool), typeof(UiTimeChart), new PropertyMetadata(true));

    private TimeSpan? _home;
    private bool _isZooming, _isDragging;
    private (Point At, DateTime To, TimeSpan Span)? _pressed;
    private Rect _liveButton = Rect.Empty;

    private protected UiTimeChart() => IsVisibleChanged += (_, _) => TimeView?.Redraw(this);

    /// <summary>How long a time to show, up to the newest reading. Zero, the default, shows everything. Zooming changes it.</summary>
    public TimeSpan Span { get => (TimeSpan)GetValue(SpanProperty); set => SetValue(SpanProperty, value); }
    /// <summary>The newest time to show, to look back. Null, the default, follows the newest reading.</summary>
    public DateTime? ViewTime { get => (DateTime?)GetValue(ViewTimeProperty); set => SetValue(ViewTimeProperty, value); }
    /// <summary>Shows the same time as the other charts with this view. It goes before <see cref="Span"/> and <see cref="ViewTime"/>.</summary>
    public ChartTimeView? TimeView { get => (ChartTimeView?)GetValue(TimeViewProperty); set => SetValue(TimeViewProperty, value); }
    /// <summary>Whether the user can zoom and look back.</summary>
    public bool AllowZoom { get => (bool)GetValue(AllowZoomProperty); set => SetValue(AllowZoomProperty, value); }

    /// <summary>The oldest and the newest time of this chart. Null without data.</summary>
    internal abstract (DateTime From, DateTime To)? OwnData { get; }
    private (DateTime From, DateTime To)? Data => TimeView is { } view ? view.Data : OwnData;

    /// <summary>The time on show, as last drawn.</summary>
    internal (DateTime From, DateTime To) Time { get; private set; }
    internal Rect LiveButton => _liveButton;

    private TimeSpan ShownSpan => TimeView?.Span ?? Span;
    private DateTime? ShownEnd => TimeView is { } view ? view.ViewTime : ViewTime;

    private void OnSpanSet()
    {
        if (!_isZooming) _home = null; // set by the app: that is how it is now
    }

    /// <summary>Works out the time to show. False without data.</summary>
    private protected bool FindTime()
    {
        (Time, _liveButton) = (default, Rect.Empty);
        if (Data is not { } data) return false;
        var (span, to) = (ShownSpan, ShownEnd ?? data.To);
        var from = span > TimeSpan.Zero && to - DateTime.MinValue > span ? to - span : data.From;
        if (from >= to) from = to - DateTime.MinValue > Shortest ? to - Shortest : DateTime.MinValue;
        if (to <= from) to = from + Shortest;
        Time = (from, to);
        return true;
    }

    internal double X(DateTime time) => Plot.Left + (time - Time.From) / (Time.To - Time.From) * Plot.Width;
    private protected DateTime TimeAt(double x) => Time.From + (Time.To - Time.From) * Math.Clamp((x - Plot.Left) / Plot.Width, 0, 1);
    private protected override double AlignLeft(double needed) => TimeView?.Align(this, needed) ?? needed;

    private protected string LookingBack => ShownEnd is { } time ? UiTexts.Fill($", showing {time.ToString("g", CultureInfo.CurrentCulture)}") : "";

    /// <summary>Says that the chart stands still, so that nobody takes old values for new ones.</summary>
    private protected void DrawLiveButton(DrawingContext context)
    {
        if (ShownEnd is null) return;
        var text = Text(UiTexts.Get("Looking back. Show live"), SmallSize, Foreground);
        if (Plot.Width < text.Width + 16 || Plot.Height < text.Height + 8) return;
        // Beside the title when there is room, so that it hides nothing.
        var hasRoom = !string.IsNullOrEmpty(Label) && Plot.Right - text.Width - 16 > Text($"{Label}, {ShownUnit}", FontSize, Foreground, bold: true).Width + 12;
        _liveButton = new Rect(Plot.Right - text.Width - 16, hasRoom ? 0 : Plot.Top + 4, text.Width + 16, text.Height + 4);
        context.DrawRoundedRectangle(TipBrush, new Pen(AccentBrush, 1), _liveButton, 4, 4);
        context.DrawText(text, new Point(_liveButton.X + 8, _liveButton.Y + 2));
    }

    // ---- Zoom and look back ----

    /// <summary>Shows less time for a factor below 1, and more for one above. A chart that follows the newest reading goes on doing so.</summary>
    public void Zoom(double factor)
    {
        if (FindTime()) Zoom(factor, ShownEnd is null ? Time.To : Time.From + (Time.To - Time.From) / 2);
    }

    private void Zoom(double factor, DateTime around)
    {
        if (!double.IsFinite(factor) || factor <= 0 || !FindTime()) return;
        var length = Time.To - Time.From;
        var span = length * Math.Clamp(factor, 0.01, 100);
        if (span < Shortest) span = Shortest;
        var part = (Time.To - around) / length;
        Show(DateTime.MaxValue - around > span * part ? around + span * part : DateTime.MaxValue, span);
    }

    /// <summary>Shows the time before this one, down to the oldest reading.</summary>
    public void ShowPrevious() => Shift(-0.9);
    /// <summary>Shows the time after this one, up to the newest reading.</summary>
    public void ShowNext() => Shift(0.9);
    /// <summary>Follows the newest reading.</summary>
    public void ShowLive() => Set(ShownSpan, null, Home);
    /// <summary>Goes back to the span before the user zoomed, and to the newest reading.</summary>
    public void ResetZoom() => Set(Home ?? ShownSpan, null, null);

    private void Shift(double part)
    {
        if (FindTime()) Move(Time.To, Time.To - Time.From, (Time.To - Time.From) * part);
    }

    private void Move(DateTime to, TimeSpan span, TimeSpan by) =>
        Show(by > TimeSpan.Zero && DateTime.MaxValue - to < by ? DateTime.MaxValue : by < TimeSpan.Zero && to - DateTime.MinValue < -by ? DateTime.MinValue : to + by, span);

    private TimeSpan? Home => TimeView is { } view ? view.Home : _home;

    private void Show(DateTime to, TimeSpan span)
    {
        if (Data is not { } data) return;
        var home = Home ?? ShownSpan;
        // All there is: then the chart grows with it, or has the span of the app again when that is longer.
        if (span >= data.To - data.From) Set(home > data.To - data.From ? home : TimeSpan.Zero, null, home);
        else
        {
            if (to - data.From < span) to = data.From + span;
            Set(span, to >= data.To ? null : to, home);
        }
    }

    private void Set(TimeSpan span, DateTime? viewTime, TimeSpan? home)
    {
        if (TimeView is { } view) view.Set(span, viewTime, home);
        else
        {
            _isZooming = true;
            // Not SetValue, which would end a binding of the app.
            try { SetCurrentValue(SpanProperty, span); }
            finally { _isZooming = false; }
            _home = home;
            SetCurrentValue(ViewTimeProperty, viewTime);
        }
        ClearPointer();
    }

    // ---- Mouse and keys ----

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        // Without Ctrl the wheel scrolls the page.
        if (e.Handled || !AllowZoom || Plot.Width <= 0 || (Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        ZoomAt(e.GetPosition(this), e.Delta);
        e.Handled = true;
    }

    internal void ZoomAt(Point at, int delta)
    {
        if (FindTime()) Zoom(Math.Pow(0.8, delta / 120.0), TimeAt(at.X));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.Handled) return;
        Focus();
        var at = e.GetPosition(this);
        if (_liveButton.Contains(at)) ShowLive();
        else if (AllowZoom && e.ClickCount == 2) ResetZoom();
        else if (AllowZoom && Plot.Contains(at) && FindTime()) _pressed = (at, Time.To, Time.To - Time.From);
        else return;
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressed is not null && e.LeftButton != MouseButtonState.Pressed) EndDrag();
        if (_pressed is { } pressed && (_isDragging || Math.Abs(e.GetPosition(this).X - pressed.At.X) >= SystemParameters.MinimumHorizontalDragDistance))
        {
            if (!_isDragging)
            {
                _isDragging = CaptureMouse();
                Cursor = Cursors.SizeWE;
            }
            DragTo(pressed, e.GetPosition(this));
            return;
        }
        if (_liveButton.Contains(e.GetPosition(this))) { ClearPointer(); return; }
        base.OnMouseMove(e);
    }

    private void DragTo((Point At, DateTime To, TimeSpan Span) pressed, Point at) => Move(pressed.To, pressed.Span, pressed.Span * ((pressed.At.X - at.X) / Math.Max(Plot.Width, 1)));

    internal void Drag(Point from, Point to)
    {
        if (FindTime()) DragTo((from, Time.To, Time.To - Time.From), to);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        EndDrag();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag();
    }

    private void EndDrag()
    {
        _pressed = null;
        if (!_isDragging) return;
        _isDragging = false;
        ClearValue(CursorProperty);
        ReleaseMouseCapture();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (AllowZoom && !e.Handled && (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
        {
            e.Handled = true;
            switch (e.Key)
            {
                case Key.Add or Key.OemPlus: Zoom(0.5); return;
                case Key.Subtract or Key.OemMinus: Zoom(2); return;
                case Key.PageUp: ShowPrevious(); return;
                case Key.PageDown: ShowNext(); return;
                case Key.End: ShowLive(); return;
                case Key.Home when Data is { } data: Show(data.From, FindTime() ? Time.To - Time.From : Shortest); return;
                case Key.D0 or Key.NumPad0: ResetZoom(); return;
            }
            e.Handled = false;
        }
        base.OnKeyDown(e);
    }
}
