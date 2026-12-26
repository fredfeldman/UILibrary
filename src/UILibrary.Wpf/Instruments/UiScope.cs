using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

public enum TriggerSlope { Rising, Falling }

public enum TriggerMode
{
    /// <summary>Shows the newest samples when no trigger comes for a while.</summary>
    Auto,
    /// <summary>Keeps the last picture until the next trigger.</summary>
    Normal,
    /// <summary>Stops after one trigger. Set <see cref="UiScope.IsRunning"/> to wait for another.</summary>
    Single,
}

public enum ScopeState { Stopped, Waiting, Triggered, FreeRunning }

/// <summary>Oscilloscope for up to four fast signals: ten divisions wide and eight high, with a trigger and two cursors.</summary>
public class UiScope : UiInstrument
{
    public const int MaxChannels = 4;
    private const int Across = 10, Down = 8;
    private const double Header = 24, Footer = 22;

    private static FrameworkPropertyMetadata Meta(object? value, bool searchesAgain = false, bool twoWay = false) => new(value,
        FrameworkPropertyMetadataOptions.AffectsRender | (twoWay ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : 0), (d, _) => { if (searchesAgain) ((UiScope)d).SearchAgain(); });
    private static DependencyProperty Add<T>(string name, T value, bool searchesAgain = false, bool twoWay = false, ValidateValueCallback? check = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(UiScope), Meta(value, searchesAgain, twoWay), check);
    private static bool IsFinite(object value) => double.IsFinite((double)value);

    public static readonly DependencyProperty TimePerDivisionProperty = Add(nameof(TimePerDivision), 0.001, true, true, v => (double)v is > 0 and < double.PositiveInfinity);
    public static readonly DependencyProperty TriggerChannelProperty = Add<ScopeChannel?>(nameof(TriggerChannel), null, true);
    public static readonly DependencyProperty TriggerLevelProperty = Add(nameof(TriggerLevel), 0.0, true, true, IsFinite);
    public static readonly DependencyProperty TriggerSlopeProperty = Add(nameof(TriggerSlope), TriggerSlope.Rising, true);
    public static readonly DependencyProperty TriggerModeProperty = Add(nameof(TriggerMode), TriggerMode.Auto, true);
    public static readonly DependencyProperty TriggerPlaceProperty = Add(nameof(TriggerPlace), 0.5, true, false, v => (double)v is >= 0 and <= 1);
    public static readonly DependencyProperty ShowCursorsProperty = Add(nameof(ShowCursors), false);
    public static readonly DependencyProperty CursorAProperty = Add(nameof(CursorA), -0.001, twoWay: true, check: IsFinite);
    public static readonly DependencyProperty CursorBProperty = Add(nameof(CursorB), 0.001, twoWay: true, check: IsFinite);
    public static readonly DependencyProperty DisplayBrushProperty = UiSpectrumBase.DisplayBrushProperty.AddOwner(typeof(UiScope));
    public static readonly DependencyProperty IsRunningProperty = DependencyProperty.Register(nameof(IsRunning), typeof(bool), typeof(UiScope),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((UiScope)d).StartOrStop((bool)e.NewValue)));

    private sealed record Capture(ScopeChannel Channel, double Start, float[] Samples);
    private enum Part { None, CursorA, CursorB, Level }

    private readonly ObservableCollection<ScopeChannel> _channels = [];
    private readonly List<ScopeChannel> _followed = [];
    private List<Capture> _captures = [];
    private double _time = double.NaN, _shownUntil, _searched; // seconds since the first sample
    private bool _isNew, _hasTriggered;
    private Part _drag, _part = Part.CursorA;

    static UiScope() => FocusableProperty.OverrideMetadata(typeof(UiScope), new FrameworkPropertyMetadata(true));

    public UiScope() => _channels.CollectionChanged += OnChannelsChanged;

    public ObservableCollection<ScopeChannel> Channels => _channels;
    /// <summary>In seconds. The screen has ten divisions.</summary>
    public double TimePerDivision { get => (double)GetValue(TimePerDivisionProperty); set => SetValue(TimePerDivisionProperty, value); }
    /// <summary>The channel whose signal starts the picture. Null for the first.</summary>
    public ScopeChannel? TriggerChannel { get => (ScopeChannel?)GetValue(TriggerChannelProperty); set => SetValue(TriggerChannelProperty, value); }
    /// <summary>In the unit of the channel.</summary>
    public double TriggerLevel { get => (double)GetValue(TriggerLevelProperty); set => SetValue(TriggerLevelProperty, value); }
    public TriggerSlope TriggerSlope { get => (TriggerSlope)GetValue(TriggerSlopeProperty); set => SetValue(TriggerSlopeProperty, value); }
    public TriggerMode TriggerMode { get => (TriggerMode)GetValue(TriggerModeProperty); set => SetValue(TriggerModeProperty, value); }
    /// <summary>Where the trigger is on the screen, from 0 at the left to 1.</summary>
    public double TriggerPlace { get => (double)GetValue(TriggerPlaceProperty); set => SetValue(TriggerPlaceProperty, value); }
    /// <summary>False keeps the picture. The time per division can still be changed, as far as the channels have the samples.</summary>
    public bool IsRunning { get => (bool)GetValue(IsRunningProperty); set => SetValue(IsRunningProperty, value); }
    public bool ShowCursors { get => (bool)GetValue(ShowCursorsProperty); set => SetValue(ShowCursorsProperty, value); }
    /// <summary>In seconds from the trigger.</summary>
    public double CursorA { get => (double)GetValue(CursorAProperty); set => SetValue(CursorAProperty, value); }
    public double CursorB { get => (double)GetValue(CursorBProperty); set => SetValue(CursorBProperty, value); }
    public Brush? DisplayBrush { get => (Brush?)GetValue(DisplayBrushProperty); set => SetValue(DisplayBrushProperty, value); }

    public ScopeState State => !IsRunning ? ScopeState.Stopped : _hasTriggered ? ScopeState.Triggered
        : TriggerMode == TriggerMode.Auto && _captures.Count > 0 ? ScopeState.FreeRunning : ScopeState.Waiting;
    public override string Description => UiTexts.Fill($"{StateWords}, {Quantity(TimePerDivision, "s")} per division");
    private string StateWords => State switch { ScopeState.FreeRunning => UiTexts.Get("No trigger"), ScopeState.Waiting => UiTexts.Get("Waiting for the trigger"), ScopeState.Stopped => UiTexts.Get("Stopped"), _ => UiTexts.Get("Triggered") };

    /// <summary>When the trigger of the picture came, in seconds since the first sample. NaN without a picture.</summary>
    internal double TriggerTime => _time;

    protected override Size NaturalSize => new(640, 380);
    private double Window => TimePerDivision * Across;
    private Rect Plot => new(0, Header, Math.Max(ActualWidth, 1), Math.Max(ActualHeight - Header - (ShowCursors ? Footer : 0), 1));

    private void OnChannelsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_channels.Count > MaxChannels) throw new InvalidOperationException($"A scope has at most {MaxChannels} channels.");
        // Weak, because the channels can outlive this.
        foreach (var channel in _followed.Except(_channels).ToList()) { WeakEventManager<ScopeChannel, EventArgs>.RemoveHandler(channel, nameof(ScopeChannel.Changed), OnSamples); _followed.Remove(channel); }
        foreach (var channel in _channels.Except(_followed).ToList()) { WeakEventManager<ScopeChannel, EventArgs>.AddHandler(channel, nameof(ScopeChannel.Changed), OnSamples); _followed.Add(channel); }
        SearchAgain();
        InvalidateVisual();
    }

    private void OnSamples(object? sender, EventArgs e)
    {
        _isNew = true;
        InvalidateVisual();
    }

    private void StartOrStop(bool runs)
    {
        if (!runs) { Update(); return; }
        // Only what comes from now on counts.
        _searched = _channels.Count == 0 ? 0 : _channels.Min(c => c.End);
        (_hasTriggered, _isNew) = (false, true);
    }

    private void SearchAgain()
    {
        if (!IsRunning) { if (double.IsFinite(_time)) Take(_time); return; }
        // A single picture waits for something new. Another setting is no reason to show the past.
        if (TriggerMode != TriggerMode.Single) _searched = 0;
        (_hasTriggered, _isNew) = (false, true);
    }

    // ---- Trigger ----

    /// <summary>Looks for a trigger in the samples that came since the last time.</summary>
    internal void Update()
    {
        if (!_isNew || !IsRunning || _channels.Count == 0) return;
        _isNew = false;
        double end = _channels.Min(c => c.End), start = _channels.Max(c => c.Start), before = Window * TriggerPlace, after = Window - before;
        if (end < _shownUntil) (_shownUntil, _searched, _hasTriggered) = (0, 0, false); // cleared
        var source = TriggerChannel is { } chosen && _channels.Contains(chosen) ? chosen : _channels[0];
        // The whole screen has to be there.
        if (FindTrigger(source, Math.Max(_searched, start + before), end - after) is { } time)
        {
            Take(time);
            (_searched, _shownUntil, _hasTriggered) = (time, time + after, true);
            if (TriggerMode == TriggerMode.Single) SetCurrentValue(IsRunningProperty, false);
            return;
        }
        _searched = Math.Max(_searched, end - after);
        if (TriggerMode != TriggerMode.Auto || end - _shownUntil < 2 * Window || end <= start) return;
        Take(end - after);
        (_shownUntil, _hasTriggered) = (end, false);
    }

    /// <summary>The newest crossing of the level in a time. The signal has to come from a little beyond the level, so that noise on a slow edge does not count.</summary>
    private double? FindTrigger(ScopeChannel channel, double from, double until)
    {
        var sign = TriggerSlope == TriggerSlope.Rising ? 1 : -1;
        double level = TriggerLevel * sign, noise = channel.PerDivision * 0.1;
        long first = Math.Max((long)Math.Ceiling(from * channel.SamplesPerSecond), channel.First + 1), last = Math.Min((long)(until * channel.SamplesPerSecond), channel.Count - 1);
        for (var i = last; i >= first; i--)
        {
            double above = channel[i] * sign, below = channel[i - 1] * sign;
            if (!(above >= level && below < level)) continue;
            var back = i - 1;
            while (back > channel.First && channel[back] * sign is var value && value >= level - noise && value <= level + noise) back--;
            var time = (i - 1 + (level - below) / (above - below)) / channel.SamplesPerSecond;
            if (channel[back] * sign < level - noise) return time > _searched ? time : null;
            // The crossings between lead back to the same place. Looking at each would take minutes when a quiet input has nothing but noise.
            i = back + 1;
        }
        return null;
    }

    private void Take(double time)
    {
        double from = time - Window * TriggerPlace, until = from + Window;
        var captures = new List<Capture>();
        foreach (var channel in _channels)
        {
            // One more on each side, for lines up to the edges.
            long first = Math.Max((long)Math.Floor(from * channel.SamplesPerSecond) - 1, channel.First), last = Math.Min((long)Math.Ceiling(until * channel.SamplesPerSecond) + 1, channel.Count - 1);
            if (last < first) continue;
            var samples = new float[last - first + 1];
            for (var i = 0; i < samples.Length; i++) samples[i] = channel[first + i];
            captures.Add(new(channel, first / channel.SamplesPerSecond - time, samples));
        }
        if (captures.Count == 0 && !IsRunning) return; // no longer kept: the old picture stays
        (_captures, _time) = (captures, time);
    }

    /// <summary>The level of a channel at a time from the trigger, or NaN.</summary>
    internal double ValueAt(ScopeChannel channel, double time)
    {
        if (_captures.FirstOrDefault(c => c.Channel == channel) is not { } capture) return double.NaN;
        var at = (time - capture.Start) * channel.SamplesPerSecond;
        if (!(at >= 0) || at > capture.Samples.Length - 1) return double.NaN;
        var i = Math.Min((int)at, Math.Max(capture.Samples.Length - 2, 0));
        return capture.Samples.Length == 1 ? capture.Samples[0] : capture.Samples[i] + (capture.Samples[i + 1] - capture.Samples[i]) * (at - i);
    }

    // ---- Drawing ----

    internal Brush ChannelBrush(int slot) => TryFindResource("Ui.Brush.Series." + (slot + 1)) as Brush ?? AccentBrush ?? Brushes.SteelBlue;
    internal double XOf(double time) => Plot.Left + (time / Window + TriggerPlace) * Plot.Width;
    internal double TimeAt(double x) => ((x - Plot.Left) / Plot.Width - TriggerPlace) * Window;
    private double YOf(ScopeChannel channel, double value) => Plot.Top + Plot.Height * (0.5 - (value / channel.PerDivision + channel.Position) / Down);
    private ScopeChannel? Source => TriggerChannel is { } chosen && _channels.Contains(chosen) ? chosen : _channels.FirstOrDefault();

    protected override void Draw(DrawingContext context, Size size)
    {
        Update();
        var plot = Plot;
        if (plot.Width < 20 || plot.Height < 20) return;
        context.DrawRectangle(DisplayBrush, null, plot);
        context.PushOpacity(0.3);
        for (var i = 1; i < Across; i++) Line(new Pen(LineBrush, i == Across / 2 ? 2 : 1), true, plot.Left + plot.Width * i / Across);
        for (var i = 1; i < Down; i++) Line(new Pen(LineBrush, i == Down / 2 ? 2 : 1), false, plot.Top + plot.Height * i / Down);
        context.Pop();

        context.PushClip(new RectangleGeometry(plot));
        foreach (var capture in _captures.Where(c => c.Channel.IsShown && _channels.Contains(c.Channel)))
            context.DrawGeometry(null, new Pen(ChannelBrush(_channels.IndexOf(capture.Channel)), 1.5) { LineJoin = PenLineJoin.Round }, Wave(capture, plot));
        if (Source is { } source)
        {
            var brush = ChannelBrush(_channels.IndexOf(source));
            var x = XOf(0);
            context.DrawGeometry(brush, null, Polygon(new(x - 6, plot.Top), new(x + 6, plot.Top), new(x, plot.Top + 8)));
            var y = Math.Clamp(YOf(source, TriggerLevel), plot.Top, plot.Bottom);
            context.DrawGeometry(brush, null, Polygon(new(plot.Right, y - 6), new(plot.Right, y + 6), new(plot.Right - 10, y)));
        }
        if (ShowCursors) { Cursor(CursorA, "A"); Cursor(CursorB, "B"); }
        context.Pop();
        DrawHeader(context, size);
        if (ShowCursors) DrawFooter(context, size);

        void Line(Pen pen, bool vertical, double at)
        {
            at = Math.Round(at) + 0.5;
            context.DrawLine(pen, vertical ? new Point(at, plot.Top) : new Point(plot.Left, at), vertical ? new Point(at, plot.Bottom) : new Point(plot.Right, at));
        }

        void Cursor(double time, string name)
        {
            var x = Math.Round(XOf(time)) + 0.5;
            context.DrawLine(new Pen(Foreground, 1) { DashStyle = DashStyles.Dash }, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var text = Text(name, SmallSize, Foreground, bold: true);
            context.DrawText(text, new Point(x + 4, plot.Bottom - text.Height - 2));
        }
    }

    private StreamGeometry Wave(Capture capture, Rect plot)
    {
        var (channel, samples) = (capture.Channel, capture.Samples);
        var perPoint = channel.SamplesPerSecond * Window / plot.Width;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var isOpen = false;
            void To(double x, double value)
            {
                if (!double.IsFinite(value)) { isOpen = false; return; }
                var at = new Point(x, Math.Clamp(YOf(channel, value), plot.Top - 10, plot.Bottom + 10));
                if (isOpen) g.LineTo(at, true, true); else g.BeginFigure(at, false, false);
                isOpen = true;
            }
            if (perPoint <= 2) for (var i = 0; i < samples.Length; i++) To(XOf(capture.Start + i / channel.SamplesPerSecond), samples[i]);
            else
                // More samples than points: from the lowest to the highest of each point, so that no spike is lost.
                for (var from = 0; from < samples.Length;)
                {
                    var x = XOf(capture.Start + from / channel.SamplesPerSecond);
                    var until = Math.Clamp((int)Math.Ceiling((TimeAt(Math.Floor(x) + 1) - capture.Start) * channel.SamplesPerSecond), from + 1, samples.Length);
                    float low = float.PositiveInfinity, high = float.NegativeInfinity;
                    bool rises = samples[until - 1] >= samples[from];
                    for (; from < until; from++) (low, high) = (Math.Min(low, samples[from]), Math.Max(high, samples[from]));
                    To(x, rises ? low : high);
                    To(x, rises ? high : low);
                }
        }
        geometry.Freeze();
        return geometry;
    }

    private void DrawHeader(DrawingContext context, Size size)
    {
        var state = StateWords;
        var tone = State switch { ScopeState.Triggered => Controls.Tone.Success, ScopeState.FreeRunning => Controls.Tone.Warning, _ => Controls.Tone.Neutral };
        var room = Math.Min(StateWidth(state), size.Width / 2);
        DrawState(context, tone, state, new Point(size.Width - room, 2), room);
        var x = 0.0;
        foreach (var words in _channels.Select((c, i) => (Text: $"{c.Name} {Quantity(c.PerDivision, c.Unit)}", Brush: (Brush?)ChannelBrush(i), c.IsShown)).Where(c => c.IsShown).Append((Text: UiTexts.Fill($"{Quantity(TimePerDivision, "s")} per division"), Brush: SecondaryBrush, IsShown: true)))
        {
            var text = Text(words.Text, SmallSize, words.Brush, maxWidth: size.Width - room - x - 12);
            if (x + 30 > size.Width - room) return;
            context.DrawText(text, new Point(x, 2));
            x += text.Width + 18;
        }
    }

    private void DrawFooter(DrawingContext context, Size size)
    {
        var between = Math.Abs(CursorB - CursorA);
        var words = UiTexts.Fill($"A {Quantity(CursorA, "s")}   B {Quantity(CursorB, "s")}   Between {Quantity(between, "s")}") + (between > 0 ? $" = {Quantity(1 / between, "Hz")}" : "");
        foreach (var channel in _channels.Where(c => c.IsShown))
            if (ValueAt(channel, CursorA) is var a && ValueAt(channel, CursorB) is var b && double.IsFinite(a) && double.IsFinite(b))
                words += $"      {channel.Name}: A {Quantity(a, channel.Unit)}, B {Quantity(b, channel.Unit)}";
        context.DrawText(Text(words, SmallSize, Foreground, maxWidth: size.Width), new Point(0, Plot.Bottom + 5));
    }

    /// <summary>A value with the prefix that suits it, such as 250 µs or 1.2 kHz.</summary>
    internal static string Quantity(double value, string unit)
    {
        if (value == 0 || !double.IsFinite(value)) return $"{value:0} {unit}";
        var power = Math.Clamp((int)Math.Floor(Math.Log10(Math.Abs(value)) / 3 + 1e-9), -4, 3);
        // Three digits, as on a real one. Rounding can lead to the next prefix: 999.96 is 1 k.
        if (Math.Abs(double.Parse((value / Math.Pow(1000, power)).ToString("G3", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)) >= 1000 && power < 3) power++;
        var number = double.Parse((value / Math.Pow(1000, power)).ToString("G3", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return $"{number.ToString("0.##", CultureInfo.CurrentCulture)} {new[] { "p", "n", "µ", "m", "", "k", "M", "G" }[power + 4]}{unit}";
    }

    // ---- Mouse and keys ----

    private Part PartAt(Point at)
    {
        if (ShowCursors)
        {
            double a = Math.Abs(at.X - XOf(CursorA)), b = Math.Abs(at.X - XOf(CursorB));
            if (Math.Min(a, b) <= 6) return a < b ? Part.CursorA : Part.CursorB;
        }
        return Source is { } source && at.X > Plot.Right - 16 && Math.Abs(at.Y - Math.Clamp(YOf(source, TriggerLevel), Plot.Top, Plot.Bottom)) <= 8 ? Part.Level : Part.None;
    }

    internal bool StartDrag(Point at)
    {
        _drag = PartAt(at);
        if (_drag is Part.CursorA or Part.CursorB) _part = _drag;
        return _drag != Part.None;
    }

    internal void DragTo(Point at)
    {
        var plot = Plot;
        var time = TimeAt(Math.Clamp(at.X, plot.Left, plot.Right));
        if (_drag == Part.CursorA) SetCurrentValue(CursorAProperty, time);
        else if (_drag == Part.CursorB) SetCurrentValue(CursorBProperty, time);
        else if (_drag == Part.Level && Source is { } source)
            SetCurrentValue(TriggerLevelProperty, ((0.5 - (Math.Clamp(at.Y, plot.Top, plot.Bottom) - plot.Top) / plot.Height) * Down - source.Position) * source.PerDivision);
    }

    /// <summary>The next time per division in the row 1, 2, 5, 10.</summary>
    internal void StepTime(int steps)
    {
        double[] row = [1, 2, 5];
        // The number of the nearest in the row: 0 for 1 s, 1 for 2 s, -1 for 0.5 s.
        var at = Enumerable.Range(-27, 37).MinBy(n => Math.Abs(Math.Log(Of(n) / TimePerDivision)));
        at = Math.Clamp(at + steps, -27, 9); // 1 ns to 1000 s
        SetCurrentValue(TimePerDivisionProperty, Of(at));
        double Of(int n) => Math.Round(row[(n % 3 + 3) % 3] * Math.Pow(10, Math.Floor(n / 3.0)), 9);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (StartDrag(e.GetPosition(this))) CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) DragTo(e.GetPosition(this));
        else Cursor = PartAt(e.GetPosition(this)) switch { Part.Level => Cursors.SizeNS, Part.None => null, _ => Cursors.SizeWE };
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.Control) return; // without Ctrl the page scrolls
        StepTime(e.Delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left or Key.Right when ShowCursors:
                var property = _part == Part.CursorB ? CursorBProperty : CursorAProperty;
                SetCurrentValue(property, (double)GetValue(property) + (e.Key == Key.Left ? -1 : 1) * TimePerDivision / 20);
                break;
            case Key.A when ShowCursors: _part = Part.CursorA; break;
            case Key.B when ShowCursors: _part = Part.CursorB; break;
            case Key.Add or Key.OemPlus: StepTime(-1); break;
            case Key.Subtract or Key.OemMinus: StepTime(1); break;
            case Key.Space: SetCurrentValue(IsRunningProperty, !IsRunning); break;
            default: e.Handled = false; break;
        }
    }
}
