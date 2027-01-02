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
public class UiStateTimeline : UiTimeChart
{
    public static readonly DependencyProperty StatesProperty = DependencyProperty.Register(nameof(States), typeof(FreezableCollection<TimelineState>), typeof(UiStateTimeline), Meta(null));

    private readonly List<StateTrack> _followed = [];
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
            OnChanged(null, EventArgs.Empty);
        };
    }

    public ObservableCollection<StateTrack> Tracks { get; } = [];
    /// <summary>Off, On and Fault to begin with. A state that is not in the list is shown like On.</summary>
    public FreezableCollection<TimelineState> States { get => (FreezableCollection<TimelineState>)GetValue(StatesProperty); set => SetValue(StatesProperty, value); }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (TimeView is { } view) view.Redraw(); else InvalidateVisual();
    }

    internal override (DateTime From, DateTime To)? OwnData => Tracks.Where(t => t.From is not null).ToList() is { Count: > 0 } filled ? (filled.Min(t => t.From!.Value), filled.Max(t => t.Until!.Value)) : null;

    internal (int Track, DateTime Time)? Pointer => _pointer;
    /// <summary>The bars of the last drawing.</summary>
    internal List<(int Track, Rect Place, string State)> Bars { get; } = [];
    private protected override bool IsPointing => _pointer is not null || TimeView?.Pointer is not null;
    protected override Size NaturalSize => new(420, 60 + 28 * Math.Max(Tracks.Count, 1));
    public override string Description => Tracks.Count == 0 ? UiTexts.Get("No data") : string.Join(", ", Tracks.Select(t => $"{t.Name} {(t.State is { } state ? Words(state) : UiTexts.Get("unknown"))}")) + LookingBack;

    // The states to begin with are found by their English names.
    private static string Words(string state) => state switch { "Off" => UiTexts.Get("Off"), "On" => UiTexts.Get("On"), "Fault" => UiTexts.Get("Fault"), _ => state };

    private TimelineState StateOf(string name) => (States ?? []).LastOrDefault(s => s.Name == name) ?? new() { Name = name };
    private double RowHeight => Plot.Height / Math.Max(Tracks.Count, 1);

    protected override void Draw(DrawingContext context, Size size)
    {
        Bars.Clear();
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (!FindTime() || OwnData is null)
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var names = Tracks.Select(t => Text(t.Name, SmallSize, Foreground, maxWidth: size.Width / 3)).ToList();
        var left = AlignLeft(names.Max(n => n.Width) + 10);
        var right = TimeView is null ? 4 : 8; // as the trends have it
        if (size.Width - left - right < 20 || size.Height - top - line - 8 < 10) return;
        Plot = new Rect(left, top, size.Width - left - right, size.Height - top - line - 8);
        DrawTimeAxis(context, Time.From, Time.To);
        for (var i = 0; i < Tracks.Count; i++)
        {
            var middle = Plot.Top + (i + 0.5) * RowHeight;
            if (names[i].Height <= RowHeight + 2) context.DrawText(names[i], new Point(left - 10 - names[i].Width, middle - names[i].Height / 2));
            DrawTrack(context, i, middle, Math.Clamp(RowHeight * 0.62, 3, 26));
        }
        DrawLiveButton(context);
        if (_pointer is { } pointer) DrawPointer(context, pointer.Track, pointer.Time);
        else if (TimeView?.Pointer is { } other && other >= Time.From && other <= Time.To) context.DrawLine(new Pen(Foreground, 1), new Point(X(other), Plot.Top), new Point(X(other), Plot.Bottom));
    }

    private void DrawTrack(DrawingContext context, int index, double middle, double height)
    {
        var last = (Right: double.NegativeInfinity, Weight: -1);
        foreach (var (from, to, state) in Tracks[index].Pieces(Time.From, Time.To))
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
            var text = Text(Words(state), SmallSize, brush is SolidColorBrush solid ? InkOn(solid.Color) : Foreground);
            if (text.Width + 10 <= place.Width && text.Height <= height) context.DrawText(text, new Point(start + 5, middle - text.Height / 2));
        }
    }

    private void DrawPointer(DrawingContext context, int index, DateTime time)
    {
        if (index >= Tracks.Count || time < Time.From || time > Time.To) return;
        var (track, x) = (Tracks[index], X(time));
        context.DrawLine(new Pen(Foreground, 1), new Point(x, Plot.Top), new Point(x, Plot.Bottom));
        var rows = new List<(Brush?, string, string)>();
        var piece = track.Pieces(Time.From, Time.To).LastOrDefault(p => p.From <= time && time <= p.To);
        if (piece.State is { } state)
        {
            var look = StateOf(state);
            rows.Add((look.IsIdle ? LineBrush : BrushFor(look.Tone), track.Name, Words(state)));
            rows.Add((null, UiTexts.Get("Lasted"), Length(piece.To - piece.From)));
            rows.Add((null, UiTexts.Fill($"{Words(state)}, all shown"), $"{Length(track.TimeIn(state, Time.From, Time.To))} ({track.TimeIn(state, Time.From, Time.To) / (Time.To - Time.From):P0})"));
        }
        else rows.Add((null, track.Name, UiTexts.Get("Not known")));
        DrawTip(context, new Point(x, Plot.Top), time.ToString("G", CultureInfo.CurrentCulture), rows);
    }

    internal static string Length(TimeSpan time) => time.TotalDays >= 1 ? $"{(int)time.TotalDays} d {time.Hours} h" : time.TotalHours >= 1 ? UiTexts.Fill($"{time.Hours} h {time.Minutes} min")
        : time.TotalMinutes >= 1 ? UiTexts.Fill($"{time.Minutes} min {time.Seconds} s") : $"{time.TotalSeconds:0.#} s";

    private protected override void PointAt(Point at)
    {
        if (Time.To <= Time.From || Plot.IsEmpty || Tracks.Count == 0) return;
        SetPointer((Math.Clamp((int)((at.Y - Plot.Top) / RowHeight), 0, Tracks.Count - 1), TimeAt(at.X)));
    }

    /// <summary>To the next change of the track.</summary>
    private protected override void MovePointer(int steps)
    {
        if (Time.To <= Time.From || Tracks.Count == 0) return;
        var (track, time) = _pointer ?? (0, Time.To);
        // On the start of a piece, one belongs to it, so the middle of a piece is not needed.
        var starts = Tracks[track].Pieces(Time.From, Time.To).Select(p => p.From).ToList();
        if (starts.Count == 0) return;
        SetPointer((track, steps < 0 ? starts.LastOrDefault(s => s < time, starts[0]) : starts.FirstOrDefault(s => s > time, starts[^1])));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down && Tracks.Count > 0 && Time.To > Time.From)
        {
            var (track, time) = _pointer ?? (e.Key == Key.Up ? Tracks.Count : -1, Time.To);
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
        if (TimeView is { } view) view.Pointer = pointer?.Item2;
    }
}
