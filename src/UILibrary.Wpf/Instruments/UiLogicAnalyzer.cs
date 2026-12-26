using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// Many on/off signals over the same time, to see which one came first and how long each one lasted. It has a trigger and two cursors. For the slow states of a machine take <see cref="UiStateTimeline"/>, and for voltages <see cref="UiScope"/>.
/// </summary>
public class UiLogicAnalyzer : UiInstrument
{
    private const double Near = 6;

    private static DependencyProperty Add<T>(string name, T value, bool searchesAgain = false, bool twoWay = false, ValidateValueCallback? check = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(UiLogicAnalyzer), new FrameworkPropertyMetadata(value,
            FrameworkPropertyMetadataOptions.AffectsRender | (twoWay ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : 0), (d, _) => { if (searchesAgain) ((UiLogicAnalyzer)d).SearchAgain(); }), check);
    private static bool IsFinite(object value) => double.IsFinite((double)value);

    public static readonly DependencyProperty RecordingProperty = DependencyProperty.Register(nameof(Recording), typeof(LogicRecording), typeof(UiLogicAnalyzer),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiLogicAnalyzer)d).OnRecording((LogicRecording?)e.OldValue)));
    public static readonly DependencyProperty SecondsProperty = Add(nameof(Seconds), 0.1, true, true, v => (double)v is >= 1e-9 and <= 1e9);
    public static readonly DependencyProperty OffsetProperty = Add(nameof(Offset), 0.0, false, true, IsFinite);
    public static readonly DependencyProperty TriggerChannelProperty = Add<LogicChannel?>(nameof(TriggerChannel), null, true);
    public static readonly DependencyProperty TriggerSlopeProperty = Add(nameof(TriggerSlope), TriggerSlope.Rising, true);
    public static readonly DependencyProperty TriggerModeProperty = Add(nameof(TriggerMode), TriggerMode.Auto, true);
    public static readonly DependencyProperty TriggerPlaceProperty = Add(nameof(TriggerPlace), 0.2, true, false, v => (double)v is >= 0 and <= 1);
    public static readonly DependencyProperty SelectedChannelProperty = Add<LogicChannel?>(nameof(SelectedChannel), null, false, true);
    public static readonly DependencyProperty ShowCursorsProperty = Add(nameof(ShowCursors), false);
    public static readonly DependencyProperty CursorAProperty = Add(nameof(CursorA), 0.0, twoWay: true, check: IsFinite);
    public static readonly DependencyProperty CursorBProperty = Add(nameof(CursorB), 0.01, twoWay: true, check: IsFinite);
    public static readonly DependencyProperty DisplayBrushProperty = UiSpectrumBase.DisplayBrushProperty.AddOwner(typeof(UiLogicAnalyzer));
    public static readonly DependencyProperty IsRunningProperty = DependencyProperty.Register(nameof(IsRunning), typeof(bool), typeof(UiLogicAnalyzer),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((UiLogicAnalyzer)d).StartOrStop((bool)e.NewValue)));

    private enum Part { None, CursorA, CursorB, Picture }

    private Dictionary<LogicChannel, List<(double Time, bool? IsOn)>>? _kept; // while it is stopped
    private double _time = double.NaN, _shownUntil = double.NegativeInfinity, _searched = double.NegativeInfinity, _end = double.NegativeInfinity;
    private bool _isNew, _hasTriggered;
    private Part _drag, _part = Part.CursorA;
    private Point _from;

    static UiLogicAnalyzer() => FocusableProperty.OverrideMetadata(typeof(UiLogicAnalyzer), new FrameworkPropertyMetadata(true));

    public LogicRecording? Recording { get => (LogicRecording?)GetValue(RecordingProperty); set => SetValue(RecordingProperty, value); }
    /// <summary>How much time the picture shows.</summary>
    public double Seconds { get => (double)GetValue(SecondsProperty); set => SetValue(SecondsProperty, value); }
    /// <summary>How far the user moved the picture away from the trigger, in seconds.</summary>
    public double Offset { get => (double)GetValue(OffsetProperty); set => SetValue(OffsetProperty, value); }
    /// <summary>The channel whose change starts the picture. Null for the first.</summary>
    public LogicChannel? TriggerChannel { get => (LogicChannel?)GetValue(TriggerChannelProperty); set => SetValue(TriggerChannelProperty, value); }
    /// <summary>Rising for off to on.</summary>
    public TriggerSlope TriggerSlope { get => (TriggerSlope)GetValue(TriggerSlopeProperty); set => SetValue(TriggerSlopeProperty, value); }
    public TriggerMode TriggerMode { get => (TriggerMode)GetValue(TriggerModeProperty); set => SetValue(TriggerModeProperty, value); }
    /// <summary>Where the trigger is in the picture, from 0 at the left to 1.</summary>
    public double TriggerPlace { get => (double)GetValue(TriggerPlaceProperty); set => SetValue(TriggerPlaceProperty, value); }
    /// <summary>False keeps the picture. The user can still zoom and move in all that was recorded.</summary>
    public bool IsRunning { get => (bool)GetValue(IsRunningProperty); set => SetValue(IsRunningProperty, value); }
    /// <summary>The one that the left and right keys walk along.</summary>
    public LogicChannel? SelectedChannel { get => (LogicChannel?)GetValue(SelectedChannelProperty); set => SetValue(SelectedChannelProperty, value); }
    public bool ShowCursors { get => (bool)GetValue(ShowCursorsProperty); set => SetValue(ShowCursorsProperty, value); }
    /// <summary>In seconds from the trigger.</summary>
    public double CursorA { get => (double)GetValue(CursorAProperty); set => SetValue(CursorAProperty, value); }
    public double CursorB { get => (double)GetValue(CursorBProperty); set => SetValue(CursorBProperty, value); }
    public Brush? DisplayBrush { get => (Brush?)GetValue(DisplayBrushProperty); set => SetValue(DisplayBrushProperty, value); }

    public ScopeState State => !IsRunning ? ScopeState.Stopped : _hasTriggered ? ScopeState.Triggered : TriggerMode == TriggerMode.Auto && HasPicture ? ScopeState.FreeRunning : ScopeState.Waiting;
    /// <summary>When the trigger of the picture came, by the clock of the recording. NaN without a picture.</summary>
    public double TriggerTime => _time;
    private bool HasPicture => double.IsFinite(_time);

    public override string Description => Recording is not { Channels.Count: > 0 } ? UiTexts.Get("No data")
        : $"{StateWords}, {(Recording.Channels.Count == 1 ? UiTexts.Get("1 channel") : UiTexts.Fill($"{Recording.Channels.Count} channels"))}, {UiScope.Quantity(Seconds, "s")}";
    private string StateWords => State switch { ScopeState.FreeRunning => UiTexts.Get("No trigger"), ScopeState.Waiting => UiTexts.Get("Waiting for the trigger"), ScopeState.Stopped => UiTexts.Get("Stopped"), _ => UiTexts.Get("Triggered") };

    protected override Size NaturalSize => new(720, Header + Axis + (Recording?.Channels.Count ?? 4) * 32 + (ShowCursors ? Footer : 0));
    private double Header => SmallSize * 1.5 + 6;
    private double Axis => SmallSize * 1.5 + 6;
    private double Footer => SmallSize * 1.5 + 4;
    private Rect _plot;

    private void OnRecording(LogicRecording? old)
    {
        // Weak, because the recording can outlive this.
        if (old is not null) WeakEventManager<LogicRecording, EventArgs>.RemoveHandler(old, nameof(LogicRecording.Changed), OnChanged);
        if (Recording is not null) WeakEventManager<LogicRecording, EventArgs>.AddHandler(Recording, nameof(LogicRecording.Changed), OnChanged);
        (_kept, _time, _shownUntil, _searched, _hasTriggered) = (null, double.NaN, double.NegativeInfinity, double.NegativeInfinity, false);
        _isNew = true;
        if (!IsRunning) { Search(); Keep(); }
        InvalidateMeasure();
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (!IsRunning) return;
        _isNew = true;
        InvalidateVisual();
    }

    private void StartOrStop(bool runs)
    {
        if (!runs) { Search(); Keep(); return; }
        // Only what comes from now on counts.
        (_kept, _hasTriggered, _isNew) = (null, false, true);
        _searched = Recording?.End ?? double.NegativeInfinity;
        SetCurrentValue(OffsetProperty, 0.0);
    }

    /// <summary>The recording goes on while the picture stands still.</summary>
    private void Keep()
    {
        _kept = Recording?.Channels.ToDictionary(c => c, c => c.Changes.ToList());
        _end = Recording?.End ?? double.NegativeInfinity;
    }

    private void SearchAgain()
    {
        if (!IsRunning) return;
        // A single picture waits for something new. Another setting is no reason to show the past.
        if (TriggerMode != TriggerMode.Single) _searched = double.NegativeInfinity;
        (_hasTriggered, _isNew) = (false, true);
    }

    private double End => _kept is null ? Recording?.End ?? double.NegativeInfinity : _end;
    private List<(double Time, bool? IsOn)> ChangesOf(LogicChannel channel) => _kept?.GetValueOrDefault(channel) ?? channel.Changes;
    private LogicChannel? Source => Recording is not { } r ? null : TriggerChannel is { } chosen && r.Channels.Contains(chosen) ? chosen : r.Channels.FirstOrDefault();

    // ---- Trigger ----

    internal void Search()
    {
        if (!_isNew || _kept is not null || Recording is not { IsEmpty: false } recording || Source is not { } source) return;
        _isNew = false;
        var end = recording.End;
        if (end < _shownUntil) (_time, _shownUntil, _searched, _hasTriggered) = (double.NaN, double.NegativeInfinity, double.NegativeInfinity, false); // cleared
        // The whole picture has to be there.
        var after = Seconds * (1 - TriggerPlace);
        var changes = source.Changes;
        for (var i = LogicChannel.IndexAt(changes, end - after); i > 0 && changes[i].Time > _searched; i--)
        {
            // From not known to on is no change that anybody saw.
            if (changes[i].IsOn != (TriggerSlope == TriggerSlope.Rising) || changes[i - 1].IsOn is null) continue;
            (_time, _searched, _hasTriggered) = (changes[i].Time, changes[i].Time, true);
            _shownUntil = _time + after;
            if (TriggerMode == TriggerMode.Single) SetCurrentValue(IsRunningProperty, false);
            return;
        }
        _searched = Math.Max(_searched, end - after);
        if (TriggerMode != TriggerMode.Auto || HasPicture && end - _shownUntil < (_hasTriggered ? 2 * Seconds : 0)) return;
        (_time, _shownUntil, _hasTriggered) = (end - after, end, false);
    }

    // ---- Drawing ----

    internal Rect Plot => _plot;
    private double Left => Offset - Seconds * TriggerPlace; // seconds from the trigger
    internal double XOf(double time) => _plot.Left + (time - Left) / Seconds * _plot.Width;
    internal double TimeAt(double x) => Left + (x - _plot.Left) / _plot.Width * Seconds;
    private double RowHeight => _plot.Height / Math.Max(Recording?.Channels.Count ?? 1, 1);

    /// <summary>The state of a channel at a time from the trigger.</summary>
    internal bool? StateAt(LogicChannel channel, double time) => HasPicture && _time + time <= End ? LogicChannel.StateAt(ChangesOf(channel), _time + time) : null;

    /// <summary>From when until when a channel stays as it is at a time from the trigger. An end that is not known is infinite.</summary>
    internal (double From, double To) SpanAt(LogicChannel channel, double time)
    {
        var changes = ChangesOf(channel);
        var i = LogicChannel.IndexAt(changes, _time + time);
        return (i < 0 ? double.NegativeInfinity : changes[i].Time - _time, i + 1 < changes.Count ? changes[i + 1].Time - _time : double.PositiveInfinity);
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Search();
        var channels = Recording?.Channels ?? [];
        var names = channels.Select(c => Text(c.Name, FontSize, Foreground, c == SelectedChannel, Math.Max(size.Width / 3, 20))).ToArray();
        var left = names.Select(n => n.Width).DefaultIfEmpty().Max() + 34;
        _plot = new Rect(left, Header, Math.Max(size.Width - left, 1), Math.Max(size.Height - Header - Axis - (ShowCursors ? Footer : 0), 1));
        var state = StateWords;
        var tone = State switch { ScopeState.Triggered => Tone.Success, ScopeState.FreeRunning => Tone.Warning, _ => Tone.Neutral };
        var room = Math.Min(StateWidth(state), size.Width / 2);
        if (channels.Count > 0) DrawState(context, tone, state, new Point(size.Width - room, 2), room);
        if (!string.IsNullOrEmpty(Label)) context.DrawText(Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width - room - 12), new Point());
        if (_plot.Width < 20 || _plot.Height < 20) return;
        if (channels.Count == 0) { context.DrawText(Text(UiTexts.Get("No data"), SmallSize, SecondaryBrush), new Point(0, Header)); return; }

        context.DrawRectangle(DisplayBrush, null, _plot);
        context.PushOpacity(0.5);
        DrawAxis(context, false);
        context.Pop();
        DrawAxis(context, true);
        for (var i = 0; i < channels.Count; i++)
        {
            var row = new Rect(_plot.X, _plot.Y + i * RowHeight, _plot.Width, RowHeight);
            if (channels[i] == SelectedChannel) context.DrawRectangle(null, new Pen(AccentBrush, 1), new Rect(0.5, row.Y + 0.5, size.Width - 1, row.Height - 1));
            context.DrawText(names[i], new Point(6, row.Y + (row.Height - names[i].Height) / 2));
            if (ShowCursors)
            {
                var level = StateAt(channels[i], _part == Part.CursorB ? CursorB : CursorA) switch { true => "1", false => "0", null => "–" };
                var text = Text(level, FontSize, SecondaryBrush, bold: true);
                context.DrawText(text, new Point(left - 10 - text.Width, row.Y + (row.Height - text.Height) / 2));
            }
            if (i > 0) context.DrawLine(new Pen(LineBrush, 0.5), new Point(0, row.Y), new Point(size.Width, row.Y));
        }
        if (!HasPicture) return;
        context.PushClip(new RectangleGeometry(_plot));
        for (var i = 0; i < channels.Count; i++) DrawWave(context, channels[i], i);
        var x = XOf(0);
        var mark = new Pen(WarningBrush, 1.5);
        if (_hasTriggered || !IsRunning) context.DrawLine(mark, new Point(x, _plot.Top), new Point(x, _plot.Bottom));
        if (ShowCursors) { Cursor(CursorA, "A", _part != Part.CursorB, CursorA < CursorB); Cursor(CursorB, "B", _part == Part.CursorB, CursorB < CursorA); }
        context.Pop();
        if (ShowCursors) DrawFooter(context, size);

        void Cursor(double time, string name, bool isActive, bool isFirst)
        {
            var at = Math.Round(XOf(time)) + 0.5;
            context.DrawLine(new Pen(Foreground, isActive ? 1.5 : 1) { DashStyle = DashStyles.Dash }, new Point(at, _plot.Top), new Point(at, _plot.Bottom));
            // Outside of the two, so that the letters never lie on each other.
            var text = Text(name, SmallSize, Foreground, bold: true);
            context.DrawText(text, new Point(isFirst ? at - 4 - text.Width : at + 4, _plot.Top + 1));
        }
    }

    /// <summary>The lines, or the words below them.</summary>
    private void DrawAxis(DrawingContext context, bool isWords)
    {
        // Steps of 1, 2 or 5 with room for the words.
        var least = Seconds * 90 / _plot.Width;
        var power = Math.Pow(10, Math.Floor(Math.Log10(least)));
        var step = new[] { 1, 2, 5, 10 }.Select(n => n * power).First(s => s >= least * 0.999);
        var pen = new Pen(LineBrush, 0.5);
        for (var n = (long)Math.Ceiling(Left / step); n * step <= Left + Seconds; n++)
        {
            var x = Math.Round(XOf(n * step)) + 0.5;
            if (!isWords) { context.DrawLine(pen, new Point(x, _plot.Top), new Point(x, _plot.Bottom + 4)); continue; }
            var text = Text(TimeText(n * step), SmallSize, SecondaryBrush);
            var at = x - text.Width / 2;
            if (at >= _plot.Left - 20 && at + text.Width <= _plot.Right) context.DrawText(text, new Point(at, _plot.Bottom + 5));
        }

        string TimeText(double time)
        {
            // All with the same prefix, and as many digits as the steps need. Far from the trigger three digits would not do.
            var largest = Math.Max(Math.Abs(Left), Math.Abs(Left + Seconds));
            var (factor, unit) = largest >= 1 ? (1, "s") : largest >= 1e-3 ? (1e3, "ms") : largest >= 1e-6 ? (1e6, "µs") : (1e9, "ns");
            var digits = Math.Clamp((int)Math.Ceiling(-Math.Log10(step * factor) - 1e-9), 0, 9);
            return $"{(time * factor).ToString("F" + digits, CultureInfo.CurrentCulture)} {unit}";
        }
    }

    internal double Quarter(int row, double part) => _plot.Y + (row + part) * RowHeight;

    private void DrawWave(DrawingContext context, LogicChannel channel, int row)
    {
        var changes = ChangesOf(channel);
        double low = Quarter(row, 0.8), high = Quarter(row, 0.2), middle = Quarter(row, 0.5), last = Math.Min(XOf(End - _time), _plot.Right + 2);
        var brush = TryFindResource("Ui.Brush.Series." + (row % 8 + 1)) as Brush ?? AccentBrush ?? Brushes.SteelBlue;
        StreamGeometry line = new(), fill = new(), unknown = new();
        using (var l = line.Open())
        using (var f = fill.Open())
        using (var u = unknown.Open())
        {
            var i = Math.Max(LogicChannel.IndexAt(changes, _time + Left), 0);
            var isOpen = false;
            while (i < changes.Count)
            {
                var x = Math.Max(XOf(changes[i].Time - _time), _plot.Left - 2);
                if (x >= last) break;
                // Many changes within one point are one stroke from top to bottom.
                var next = i;
                bool isOn = changes[i].IsOn == true, isOff = changes[i].IsOn == false;
                while (next + 1 < changes.Count && XOf(changes[next + 1].Time - _time) < x + 1)
                {
                    next++;
                    isOn |= changes[next].IsOn == true;
                    isOff |= changes[next].IsOn == false;
                }
                if (next > i && isOn && isOff)
                {
                    if (!isOpen) l.BeginFigure(new Point(x, low), false, false);
                    l.LineTo(new Point(x, low), true, false);
                    l.LineTo(new Point(x, high), true, false);
                    isOpen = true;
                }
                var until = next + 1 < changes.Count ? Math.Min(XOf(changes[next + 1].Time - _time), last) : last;
                if (changes[next].IsOn is { } state)
                {
                    var y = state ? high : low;
                    if (isOpen) l.LineTo(new Point(x, y), true, false); else l.BeginFigure(new Point(x, y), false, false);
                    l.LineTo(new Point(until, y), true, false);
                    isOpen = true;
                    if (state)
                    {
                        f.BeginFigure(new Point(x, high), true, true);
                        f.PolyLineTo([new(until, high), new(until, low), new(x, low)], false, false);
                    }
                }
                else
                {
                    isOpen = false;
                    u.BeginFigure(new Point(x, middle), false, false);
                    u.LineTo(new Point(until, middle), true, false);
                }
                i = next + 1;
            }
        }
        context.PushOpacity(0.22);
        context.DrawGeometry(brush, null, fill);
        context.Pop();
        context.DrawGeometry(null, new Pen(brush, 1.5), line);
        context.DrawGeometry(null, new Pen(SecondaryBrush, 1.5) { DashStyle = DashStyles.Dot }, unknown);
    }

    /// <summary>The cursors in words, and how long the selected channel stays as it is at the active one.</summary>
    internal string CursorWords
    {
        get
        {
            double between = Math.Abs(CursorB - CursorA), at = _part == Part.CursorB ? CursorB : CursorA;
            var words = UiTexts.Fill($"A {UiScope.Quantity(CursorA, "s")}   B {UiScope.Quantity(CursorB, "s")}   Between {UiScope.Quantity(between, "s")}") + (between > 0 ? $" = {UiScope.Quantity(1 / between, "Hz")}" : "");
            if (SelectedChannel is not { } channel || StateAt(channel, at) is not { } isOn) return words;
            var (from, to) = SpanAt(channel, at);
            return words + $"      {channel.Name}: {(isOn ? UiTexts.Get("On") : UiTexts.Get("Off"))}" + (double.IsFinite(to - from) ? " " + UiTexts.Fill($"for {UiScope.Quantity(to - from, "s")}") : "");
        }
    }

    private void DrawFooter(DrawingContext context, Size size) => context.DrawText(Text(CursorWords, SmallSize, Foreground, maxWidth: size.Width), new Point(0, size.Height - Footer + 2));

    // ---- Mouse and keys ----

    private LogicChannel? ChannelAt(double y) => Recording is { } r && y >= _plot.Top && y < _plot.Bottom ? r.Channels[Math.Min((int)((y - _plot.Top) / RowHeight), r.Channels.Count - 1)] : null;

    private Part PartAt(Point at)
    {
        if (at.X < _plot.Left || !HasPicture) return Part.None;
        if (ShowCursors)
        {
            double a = Math.Abs(at.X - XOf(CursorA)), b = Math.Abs(at.X - XOf(CursorB));
            if (Math.Min(a, b) <= Near) return a < b ? Part.CursorA : Part.CursorB;
        }
        return Part.Picture;
    }

    internal void StartDrag(Point at)
    {
        if (ChannelAt(at.Y) is { } channel) SetCurrentValue(SelectedChannelProperty, channel);
        (_drag, _from) = (PartAt(at), at);
        if (_drag is Part.CursorA or Part.CursorB) { _part = _drag; InvalidateVisual(); }
    }

    internal void DragTo(Point at)
    {
        if (_drag == Part.Picture)
        {
            MoveBy((_from.X - at.X) / _plot.Width * Seconds);
            _from = at;
        }
        else if (_drag != Part.None)
        {
            var time = TimeAt(Math.Clamp(at.X, _plot.Left, _plot.Right));
            // It holds on to a change of the channel under the pointer.
            if (ChannelAt(at.Y) is { } channel)
            {
                var (from, to) = SpanAt(channel, time);
                var nearest = time - from < to - time ? from : to;
                if (double.IsFinite(nearest) && Math.Abs(XOf(nearest) - at.X) <= Near) time = nearest;
            }
            SetCurrentValue(_drag == Part.CursorA ? CursorAProperty : CursorBProperty, time);
        }
    }

    private void MoveBy(double seconds) => SetCurrentValue(OffsetProperty, Offset + seconds);

    /// <summary>Shows more or less time. What is at a place of the plot stays there.</summary>
    internal void Zoom(double factor, double x)
    {
        var (time, seconds) = (TimeAt(x), Math.Clamp(Seconds * factor, 1e-9, 1e9));
        var share = (x - _plot.Left) / _plot.Width;
        // While it runs the trigger stays where it is.
        if (!IsRunning) SetCurrentValue(OffsetProperty, time - share * seconds + seconds * TriggerPlace);
        SetCurrentValue(SecondsProperty, seconds);
    }

    /// <summary>Moves the active cursor to the next change of the selected channel, and the picture with it.</summary>
    internal void StepCursor(int direction)
    {
        if (!HasPicture || (SelectedChannel ?? Recording?.Channels.FirstOrDefault()) is not { } channel) return;
        var property = _part == Part.CursorB ? CursorBProperty : CursorAProperty;
        var at = (double)GetValue(property);
        // A trace away from the change it is on.
        var trace = Math.Max(Seconds * 1e-7, Math.Abs(_time) * 1e-14);
        var (from, _) = SpanAt(channel, at - trace);
        var (_, to) = SpanAt(channel, at + trace);
        var next = direction < 0 ? from : to;
        if (!double.IsFinite(next)) return;
        SetCurrentValue(property, next);
        if (next < Left || next > Left + Seconds) SetCurrentValue(OffsetProperty, next + Seconds * (TriggerPlace - 0.5));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        StartDrag(e.GetPosition(this));
        if (_drag != Part.None) CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) DragTo(e.GetPosition(this));
        else Cursor = PartAt(e.GetPosition(this)) is Part.CursorA or Part.CursorB ? Cursors.SizeWE : null;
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
        Zoom(e.Delta > 0 ? 0.8 : 1.25, Math.Clamp(e.GetPosition(this).X, _plot.Left, _plot.Right));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Recording is not { Channels.Count: > 0 } recording) return;
        var row = SelectedChannel is null ? -1 : recording.Channels.ToList().IndexOf(SelectedChannel);
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left or Key.Right when ShowCursors: StepCursor(e.Key == Key.Left ? -1 : 1); break;
            case Key.Left or Key.Right: MoveBy(Seconds / 10 * (e.Key == Key.Left ? -1 : 1)); break;
            case Key.Up or Key.Down: SetCurrentValue(SelectedChannelProperty, recording.Channels[Math.Clamp(row + (e.Key == Key.Up ? -1 : 1), 0, recording.Channels.Count - 1)]); break;
            case Key.A when ShowCursors: _part = Part.CursorA; InvalidateVisual(); break;
            case Key.B when ShowCursors: _part = Part.CursorB; InvalidateVisual(); break;
            case Key.Add or Key.OemPlus: Zoom(0.5, _plot.Left + _plot.Width / 2); break;
            case Key.Subtract or Key.OemMinus: Zoom(2, _plot.Left + _plot.Width / 2); break;
            case Key.Home: SetCurrentValue(OffsetProperty, 0.0); break;
            case Key.Space: SetCurrentValue(IsRunningProperty, !IsRunning); break;
            default: e.Handled = false; break;
        }
    }
}
