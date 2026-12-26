using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>A point of a <see cref="UiControlChart"/>: a value or the mean of a group, and what it is called, such as its time or its number.</summary>
public readonly record struct ControlPoint(double Value, string Name = "");

/// <summary>
/// Tells whether a process is steady: its values one after another, with the limits that chance alone hardly ever goes over. Points that belong to a sign of change are marked. Not for the limits that a customer sets; for those see <see cref="UiHistogram"/>.
/// </summary>
public class UiControlChart : UiChart
{
    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiControlChart),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiControlChart)d).Work()), isValid);
    public static readonly DependencyProperty ControlLimitsProperty = Add<ControlLimits?>(nameof(ControlLimits), null);
    public static readonly DependencyProperty BaseCountProperty = Add(nameof(BaseCount), 0, v => (int)v >= 0);
    public static readonly DependencyProperty RulesProperty = Add(nameof(Rules), ControlRules.Usual);
    public static readonly DependencyProperty ShowLastProperty = Add(nameof(ShowLast), 0, v => (int)v >= 0);

    private int? _pointer;
    private string _description;
    private Dictionary<int, List<ControlRules>> _marks = [];

    public UiControlChart()
    {
        Points.CollectionChanged += (_, _) => { _pointer = null; Work(); InvalidateVisual(); };
        _description = Description;
    }

    public ObservableCollection<ControlPoint> Points { get; } = [];
    /// <summary>Null, the default, works them out from the points. Better are limits from a time when all was well, which then stay as they are.</summary>
    public ControlLimits? ControlLimits { get => (ControlLimits?)GetValue(ControlLimitsProperty); set => SetValue(ControlLimitsProperty, value); }
    /// <summary>How many points from the start the limits are worked out from. 0, the default, takes all.</summary>
    public int BaseCount { get => (int)GetValue(BaseCountProperty); set => SetValue(BaseCountProperty, value); }
    public ControlRules Rules { get => (ControlRules)GetValue(RulesProperty); set => SetValue(RulesProperty, value); }
    /// <summary>Shows only the newest points. The signs are still looked for in all of them. 0, the default, shows all.</summary>
    public int ShowLast { get => (int)GetValue(ShowLastProperty); set => SetValue(ShowLastProperty, value); }

    /// <summary>The limits on show, or null with too few points.</summary>
    public ControlLimits? UsedLimits { get; private set; }
    public IReadOnlyList<ControlSignal> Signals { get; private set; } = [];
    /// <summary>No sign of a change. Null when it is not known.</summary>
    public bool? IsSteady => UsedLimits is null ? null : Signals.Count == 0;
    /// <summary>When a point brings a sign that was not there before.</summary>
    public event EventHandler? SignalFound;

    protected override Size NaturalSize => new(520, 280);
    private protected override bool IsPointing => _pointer is not null;
    internal int? Pointed => _pointer;
    private int From => ShowLast > 0 ? Math.Max(Points.Count - ShowLast, 0) : 0;
    private int Shown => Points.Count - From;

    private void Work()
    {
        var before = Signals;
        double[] values = [.. Points.Select(p => p.Value)];
        UsedLimits = ControlLimits is { IsValid: true } given ? given : Instruments.ControlLimits.FromValues(BaseCount > 0 ? values.Take(BaseCount) : values);
        Signals = UsedLimits is { } limits ? ControlCheck.Find(values, limits, Rules) : [];
        _marks = [];
        foreach (var signal in Signals)
            for (var i = signal.First; i <= signal.Last; i++)
            {
                if (!_marks.TryGetValue(i, out var rules)) _marks[i] = rules = [];
                rules.Add(signal.Rule);
            }
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        // One that only got longer is not new.
        if (Signals.Any(s => s.Last == values.Length - 1 && !before.Any(b => b.Rule == s.Rule && b.First == s.First))) SignalFound?.Invoke(this, EventArgs.Empty);
    }

    private string NameOf(int index) => Points[index].Name is { Length: > 0 } name ? name : (index + 1).ToString(CultureInfo.CurrentCulture);
    private string StateText => IsSteady switch
    {
        null => UiTexts.Get("Too few values"),
        true => UiTexts.Get("Steady"),
        false when Signals.Count == 1 => $"{ControlCheck.TextOf(Signals[0].Rule)}: {PlaceOf(Signals[0])}",
        _ => UiTexts.Fill($"{Signals.Count} signs of a change, the last: {ControlCheck.TextOf(Signals.MaxBy(s => s.Last).Rule)}, {PlaceOf(Signals.MaxBy(s => s.Last))}"),
    };
    private string PlaceOf(ControlSignal signal) => signal.First == signal.Last ? NameOf(signal.First) : UiTexts.Fill($"{NameOf(signal.First)} to {NameOf(signal.Last)}");

    public override string Description => Points.Count == 0 ? UiTexts.Get("No data")
        : UsedLimits is not { } limits ? StateText : StateText + ". " + UiTexts.Fill($"Middle {ValueText(limits.Center)}, limits {ValueText(limits.Lower)} and {ValueText(limits.Upper)}");

    internal double X(int index) => Plot.Left + (index - From + 0.5) * Plot.Width / Math.Max(Shown, 1);

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        var from = From;
        var known = Enumerable.Range(from, Shown).Where(i => double.IsFinite(Points[i].Value)).ToList();
        if (known.Count == 0)
        {
            DrawNothing(context, size, top);
            return;
        }
        DrawState(context, IsSteady switch { true => Tone.Success, false => Tone.Danger, null => Tone.Neutral }, StateText, new Point(0, top), size.Width);
        top += Text("0", SmallSize, SecondaryBrush).Height + 6;
        var limits = UsedLimits;
        var values = known.Select(i => Points[i].Value).Concat(limits is null ? [] : [limits.Lower, limits.Upper]).ToList();
        // Room on the right for what the lines are.
        var lines = limits is null ? [] : new[] { (UiTexts.Get("Upper limit"), limits.Upper), (UiTexts.Get("Middle"), limits.Center), (UiTexts.Get("Lower limit"), limits.Lower) }
            .Select(l => (Value: l.Item2, Text: Text($"{l.Item1} {l.Item2.ToString(Format, CultureInfo.CurrentCulture)}", SmallSize, SecondaryBrush))).ToArray();
        var room = lines.Select(l => l.Text.Width + 6).DefaultIfEmpty(0).Max();
        if (room > size.Width / 3) (lines, room) = ([], 0);
        if (!DrawAxes(context, new Size(size.Width - room, size.Height), top, values.Min(), values.Max())) { Plot = Rect.Empty; return; }
        DrawLimitLines(context);

        var boxes = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        if (limits is not null)
        {
            var (upper, middle, lower) = (Math.Round(Y(limits.Upper)) + 0.5, Math.Round(Y(limits.Center)) + 0.5, Math.Round(Y(limits.Lower)) + 0.5);
            context.DrawLine(new Pen(SecondaryBrush, 1), new Point(Plot.Left, middle), new Point(Plot.Right, middle));
            foreach (var y in new[] { upper, lower }) context.DrawLine(new Pen(DangerBrush, 1.5) { DashStyle = new DashStyle([5, 3], 0) }, new Point(Plot.Left, y), new Point(Plot.Right, y));
        }
        var pen = new Pen(SeriesBrush(0), 1.5) { LineJoin = PenLineJoin.Round };
        foreach (var i in known.Where(i => i > from && double.IsFinite(Points[i - 1].Value)))
        {
            Point a = new(X(i - 1), Y(Points[i - 1].Value)), b = new(X(i), Y(Points[i].Value));
            context.DrawLine(pen, a, b);
            boxes.Add(new Rect(a, b));
        }
        // Dots only where they do not run into each other. Marked ones always, in another shape.
        var hasDots = Plot.Width / Shown >= 5;
        foreach (var i in known)
        {
            Point at = new(X(i), Y(Points[i].Value));
            if (_marks.ContainsKey(i)) context.DrawGeometry(DangerBrush, null, Polygon(new(at.X, at.Y - 5.5), new(at.X + 5.5, at.Y), new(at.X, at.Y + 5.5), new(at.X - 5.5, at.Y)));
            else if (hasDots) context.DrawEllipse(SeriesBrush(0), null, at, 3, 3);
        }
        context.Pop();
        var below = double.NegativeInfinity;
        foreach (var (value, text) in lines)
        {
            var y = Math.Clamp(Y(value) - text.Height / 2, Plot.Top - text.Height / 2, Plot.Bottom - text.Height / 2);
            if (y < below) continue;
            context.DrawText(text, new Point(Plot.Right + 6, y));
            below = y + text.Height;
        }
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        var every = Math.Max(Scale.Step(Shown, Math.Max((int)(Plot.Width / 60), 1)), 1);
        var right = double.NegativeInfinity;
        for (var i = from; i < Points.Count; i++)
        {
            if ((i + 1) % every != 0 && Shown > 12) continue;
            var text = Text(NameOf(i), SmallSize, SecondaryBrush, maxWidth: 90);
            var left = Math.Clamp(X(i) - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            if (left < right + 6) continue;
            context.DrawText(text, new Point(left, Plot.Bottom + 6));
            right = left + text.Width;
        }
        DrawLimitNames(context, boxes);
        if (_pointer is not { } p || p < from || p >= Points.Count) return;
        var rows = new List<(Brush?, string, string)> { (SeriesBrush(0), UiTexts.Get("Value"), ValueText(Points[p].Value)) };
        foreach (var rule in _marks.GetValueOrDefault(p) ?? []) rows.Add((DangerBrush, "", ControlCheck.TextOf(rule)));
        context.DrawLine(new Pen(LineBrush, 1), new Point(X(p), Plot.Top), new Point(X(p), Plot.Bottom));
        DrawTip(context, new Point(X(p), Plot.Top), NameOf(p), rows);
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty) SetPointer(From + Math.Clamp((int)((at.X - Plot.Left) / Plot.Width * Shown), 0, Shown - 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (Shown > 0) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, From, Points.Count - 1) : Points.Count - 1);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? index)
    {
        if (_pointer == index) return;
        _pointer = index;
        InvalidateVisual();
    }
}
