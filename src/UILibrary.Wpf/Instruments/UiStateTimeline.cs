using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>How a <see cref="UiStateTimeline"/> shows a state.</summary>
public class TimelineState : Freezable
{
    public static readonly DependencyProperty NameProperty = DependencyProperty.Register(nameof(Name), typeof(string), typeof(TimelineState), new PropertyMetadata(""));
    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(TimelineState), new PropertyMetadata(Tone.Accent));
    public static readonly DependencyProperty IsIdleProperty = DependencyProperty.Register(nameof(IsIdle), typeof(bool), typeof(TimelineState), new PropertyMetadata(false));

    /// <summary>As in <see cref="StateTrack.Add"/>.</summary>
    public string Name { get => (string)GetValue(NameProperty); set => SetValue(NameProperty, value); }
    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    /// <summary>True for a thin line in place of a bar, as for a motor that is off.</summary>
    public bool IsIdle { get => (bool)GetValue(IsIdleProperty); set => SetValue(IsIdleProperty, value); }

    protected override Freezable CreateInstanceCore() => new TimelineState();
}

/// <summary>When each motor or valve was in which state, as bars over time, one line for each.</summary>
public class UiStateTimeline : UiChart
{
    public static readonly DependencyProperty SpanProperty = DependencyProperty.Register(nameof(Span), typeof(TimeSpan), typeof(UiStateTimeline), Meta(TimeSpan.Zero), v => (TimeSpan)v >= TimeSpan.Zero);
    public static readonly DependencyProperty StatesProperty = DependencyProperty.Register(nameof(States), typeof(FreezableCollection<TimelineState>), typeof(UiStateTimeline), Meta(null));

    private readonly List<StateTrack> _followed = [];
    private (DateTime From, DateTime To) _time;
    private (int Track, DateTime Time)? _pointer;

    public UiStateTimeline()
    {
        States = [new() { Name = "Off", Tone = Tone.Neutral, IsIdle = true }, new() { Name = "On", Tone = Tone.Accent }, new() { Name = "Fault", Tone = Tone.Danger }];
        Tracks.CollectionChanged += (_, _) =>
        {
            // Weak, because the tracks can outlive this.
            foreach (var track in _followed.Except(Tracks).ToList()) { WeakEventManager<StateTrack, EventArgs>.RemoveHandler(track, nameof(StateTrack.Changed), OnChanged); _followed.Remove(track); }
            foreach (var track in Tracks.Except(_followed).ToList()) { WeakEventManager<StateTrack, EventArgs>.AddHandler(track, nameof(StateTrack.Changed), OnChanged); _followed.Add(track); }
            _pointer = null;
            InvalidateVisual();
        };
    }

    public ObservableCollection<StateTrack> Tracks { get; } = [];
    /// <summary>How far back to show from the newest time. Zero, the default, shows everything.</summary>
    public TimeSpan Span { get => (TimeSpan)GetValue(SpanProperty); set => SetValue(SpanProperty, value); }
    /// <summary>Off, On and Fault to begin with. A state that is not in the list is shown like On.</summary>
    public FreezableCollection<TimelineState> States { get => (FreezableCollection<TimelineState>)GetValue(StatesProperty); set => SetValue(StatesProperty, value); }

    private void OnChanged(object? sender, EventArgs e) => InvalidateVisual();

    internal (int Track, DateTime Time)? Pointer => _pointer;
    /// <summary>The bars of the last drawing.</summary>
    internal List<(int Track, Rect Place, string State)> Bars { get; } = [];
    private protected override bool IsPointing => _pointer is not null;
    protected override Size NaturalSize => new(420, 60 + 28 * Math.Max(Tracks.Count, 1));
    public override string Description => Tracks.Count == 0 ? "No data" : string.Join(", ", Tracks.Select(t => $"{t.Name} {t.State ?? "unknown"}"));

    private TimelineState StateOf(string name) => (States ?? []).LastOrDefault(s => s.Name == name) ?? new() { Name = name };
    private double X(DateTime time) => Plot.Left + (time - _time.From) / (_time.To - _time.From) * Plot.Width;
    private double RowHeight => Plot.Height / Math.Max(Tracks.Count, 1);

    protected override void Draw(DrawingContext context, Size size)
    {
        Bars.Clear();
        (Plot, _time) = (Rect.Empty, default);
        var top = DrawTitle(context, size);
        var filled = Tracks.Where(t => t.From is not null).ToList();
        if (filled.Count == 0)
        {
            var empty = Text("No data", FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var to = filled.Max(t => t.Until!.Value);
        var from = Span > TimeSpan.Zero && to - DateTime.MinValue > Span ? to - Span : filled.Min(t => t.From!.Value);
        if (from >= to) from = to.AddSeconds(-1);
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var names = Tracks.Select(t => Text(t.Name, SmallSize, Foreground, maxWidth: size.Width / 3)).ToList();
        var left = names.Max(n => n.Width) + 10;
        if (size.Width - left - 4 < 20 || size.Height - top - line - 8 < 10) return;
        Plot = new Rect(left, top, size.Width - left - 4, size.Height - top - line - 8);
        _time = (from, to);
        DrawTimeAxis(context, from, to);
        for (var i = 0; i < Tracks.Count; i++)
        {
            var middle = Plot.Top + (i + 0.5) * RowHeight;
            if (names[i].Height <= RowHeight + 2) context.DrawText(names[i], new Point(left - 10 - names[i].Width, middle - names[i].Height / 2));
            DrawTrack(context, i, middle, Math.Clamp(RowHeight * 0.62, 3, 26));
        }
        if (_pointer is { } pointer) DrawPointer(context, pointer.Track, pointer.Time);
    }

    private void DrawTrack(DrawingContext context, int index, double middle, double height)
    {
        var last = (Right: double.NegativeInfinity, Weight: -1);
        foreach (var (from, to, state) in Tracks[index].Pieces(_time.From, _time.To))
        {
            if (state is null) { last.Weight = -1; continue; } // a gap: not known
            var look = StateOf(state);
            double start = Math.Round(X(from)), end = Math.Max(Math.Round(X(to)), start + 1);
            // Of several states in one point, the one that matters most is drawn, so that a short fault is never lost.
            var weight = look.IsIdle ? 0 : look.Tone == Tone.Danger ? 3 : look.Tone == Tone.Warning ? 2 : 1;
            if (end <= last.Right && weight <= last.Weight) continue;
            if (start < last.Right && weight < last.Weight) start = last.Right;
            last = (end, weight);
            if (end <= start) continue;
            var place = look.IsIdle ? new Rect(start, middle - 1, end - start, 2) : new Rect(start, middle - height / 2, end - start, height);
            var brush = BrushFor(look.Tone);
            context.DrawRectangle(look.IsIdle ? LineBrush : brush, null, place);
            Bars.Add((index, place, state));
            if (look.IsIdle || place.Width < 30 || height < 14) continue;
            var text = Text(state, SmallSize, brush is SolidColorBrush solid ? InkOn(solid.Color) : Foreground);
            if (text.Width + 10 <= place.Width && text.Height <= height) context.DrawText(text, new Point(start + 5, middle - text.Height / 2));
        }
    }

    private void DrawPointer(DrawingContext context, int index, DateTime time)
    {
        if (index >= Tracks.Count || time < _time.From || time > _time.To) return;
        var (track, x) = (Tracks[index], X(time));
        context.DrawLine(new Pen(Foreground, 1), new Point(x, Plot.Top), new Point(x, Plot.Bottom));
        var rows = new List<(Brush?, string, string)>();
        var piece = track.Pieces(_time.From, _time.To).LastOrDefault(p => p.From <= time && time <= p.To);
        if (piece.State is { } state)
        {
            var look = StateOf(state);
            rows.Add((look.IsIdle ? LineBrush : BrushFor(look.Tone), track.Name, state));
            rows.Add((null, "Lasted", Length(piece.To - piece.From)));
            rows.Add((null, $"{state}, all shown", $"{Length(track.TimeIn(state, _time.From, _time.To))} ({track.TimeIn(state, _time.From, _time.To) / (_time.To - _time.From):P0})"));
        }
        else rows.Add((null, track.Name, "Not known"));
        DrawTip(context, new Point(x, Plot.Top), time.ToString("G", CultureInfo.CurrentCulture), rows);
    }

    internal static string Length(TimeSpan time) => time.TotalDays >= 1 ? $"{(int)time.TotalDays} d {time.Hours} h" : time.TotalHours >= 1 ? $"{time.Hours} h {time.Minutes} min"
        : time.TotalMinutes >= 1 ? $"{time.Minutes} min {time.Seconds} s" : $"{time.TotalSeconds:0.#} s";

    private protected override void PointAt(Point at)
    {
        if (_time.To <= _time.From || Plot.IsEmpty || Tracks.Count == 0) return;
        SetPointer((Math.Clamp((int)((at.Y - Plot.Top) / RowHeight), 0, Tracks.Count - 1), _time.From + (_time.To - _time.From) * Math.Clamp((at.X - Plot.Left) / Plot.Width, 0, 1)));
    }

    /// <summary>To the next change of the track.</summary>
    private protected override void MovePointer(int steps)
    {
        if (_time.To <= _time.From || Tracks.Count == 0) return;
        var (track, time) = _pointer ?? (0, _time.To);
        // On the start of a piece, one belongs to it, so the middle of a piece is not needed.
        var starts = Tracks[track].Pieces(_time.From, _time.To).Select(p => p.From).ToList();
        if (starts.Count == 0) return;
        SetPointer((track, steps < 0 ? starts.LastOrDefault(s => s < time, starts[0]) : starts.FirstOrDefault(s => s > time, starts[^1])));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down && Tracks.Count > 0 && _time.To > _time.From)
        {
            var (track, time) = _pointer ?? (e.Key == Key.Up ? Tracks.Count : -1, _time.To);
            SetPointer((Math.Clamp(track + (e.Key == Key.Up ? -1 : 1), 0, Tracks.Count - 1), time));
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer((int, DateTime)? pointer)
    {
        if (_pointer == pointer) return;
        _pointer = pointer;
        InvalidateVisual();
    }
}
