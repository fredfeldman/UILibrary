using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>One limitation inside a zone, such as "Speed", "30 to 60 Hz". Zones that use the same names line up in the table.</summary>
public sealed class ZoneLimit
{
    public ZoneLimit() { }
    public ZoneLimit(string name, string text) => (Name, Text) = (name, text);

    public string Name { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>An area of a compressor's operating envelope. To change a zone that is shown, put a new one in its place.</summary>
[ContentProperty(nameof(Limits))]
public sealed class EnvelopeZone
{
    /// <summary>The manufacturer's own number, such as "1.4". Empty, the default, uses the place in the list.</summary>
    public string Number { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Success for normal operation, Warning for restricted, Danger for short times only or not allowed.</summary>
    public Tone Tone { get; set; } = Tone.Success;
    /// <summary>The corners in order: evaporating temperature, condensing temperature.</summary>
    public PointCollection Points { get; set; } = [];
    public Collection<ZoneLimit> Limits { get; } = [];

    /// <summary>True inside and on the edge.</summary>
    public bool Contains(double evaporating, double condensing)
    {
        if (!double.IsFinite(evaporating) || !double.IsFinite(condensing)) return false;
        var inside = false;
        for (var i = 0; i < Points.Count; i++)
        {
            Point a = Points[i], b = Points[(i + 1) % Points.Count], p = new(evaporating, condensing);
            if (UiCompressorEnvelope.Distance(p, a, b) < 1e-9) return true;
            if (a.Y > p.Y != b.Y > p.Y && p.X < a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) inside = !inside;
        }
        return inside;
    }

    internal string LimitText => string.Join(", ", Limits.Select(l => $"{l.Name} {l.Text}".Trim()));
}

/// <summary>
/// Compressor operating envelope: condensing over evaporating temperature, with up to 15 zones that each have their own
/// limitations, and the operating point. It only shows; protecting the compressor is the controller's job.
/// </summary>
/// <remarks>Zones are told apart by number, as 15 colors could not be. Where zones overlap, the later one counts.</remarks>
public class UiCompressorEnvelope : UiChart
{
    public const int MaxZones = 15;

    public static readonly DependencyProperty EvaporatingProperty = DependencyProperty.Register(nameof(Evaporating), typeof(double), typeof(UiCompressorEnvelope), PointMeta());
    public static readonly DependencyProperty CondensingProperty = DependencyProperty.Register(nameof(Condensing), typeof(double), typeof(UiCompressorEnvelope), PointMeta());
    public static readonly DependencyProperty EvaporatingMinimumProperty = DependencyProperty.Register(nameof(EvaporatingMinimum), typeof(double), typeof(UiCompressorEnvelope), Meta(double.NaN));
    public static readonly DependencyProperty EvaporatingMaximumProperty = DependencyProperty.Register(nameof(EvaporatingMaximum), typeof(double), typeof(UiCompressorEnvelope), Meta(double.NaN));
    public static readonly DependencyProperty ShowZoneTableProperty = DependencyProperty.Register(nameof(ShowZoneTable), typeof(bool), typeof(UiCompressorEnvelope), Meta(true));
    private static readonly DependencyPropertyKey CurrentZoneKey = DependencyProperty.RegisterReadOnly(nameof(CurrentZone), typeof(EnvelopeZone), typeof(UiCompressorEnvelope),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiCompressorEnvelope)d).CurrentZoneChanged?.Invoke(d, EventArgs.Empty)));
    public static readonly DependencyProperty CurrentZoneProperty = CurrentZoneKey.DependencyProperty;

    private readonly List<(int Zone, Rect Area)> _rows = [];
    private Point[] _labels = [];
    private int? _pointer;

    public UiCompressorEnvelope()
    {
        Zones = new ZoneCollection(() => { _pointer = null; UpdateZone(); InvalidateVisual(); });
        SetCurrentValue(FormatProperty, "0.0");
        SetCurrentValue(UnitProperty, "°C");
    }

    private static FrameworkPropertyMetadata PointMeta() =>
        new(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiCompressorEnvelope)d).UpdateZone());

    /// <summary>Evaporating (saturated suction) temperature now. NaN, the default, is no signal.</summary>
    public double Evaporating { get => (double)GetValue(EvaporatingProperty); set => SetValue(EvaporatingProperty, value); }
    /// <summary>Condensing (saturated discharge) temperature now. NaN, the default, is no signal.</summary>
    public double Condensing { get => (double)GetValue(CondensingProperty); set => SetValue(CondensingProperty, value); }
    /// <summary>Ends of the evaporating axis. NaN, the default, fits them to the zones. Minimum and Maximum do the same for condensing.</summary>
    public double EvaporatingMinimum { get => (double)GetValue(EvaporatingMinimumProperty); set => SetValue(EvaporatingMinimumProperty, value); }
    public double EvaporatingMaximum { get => (double)GetValue(EvaporatingMaximumProperty); set => SetValue(EvaporatingMaximumProperty, value); }
    /// <summary>Lists all zones and their limitations beside the chart, or below it when narrow.</summary>
    public bool ShowZoneTable { get => (bool)GetValue(ShowZoneTableProperty); set => SetValue(ShowZoneTableProperty, value); }

    /// <summary>Numbered from 1 in this order.</summary>
    public ObservableCollection<EnvelopeZone> Zones { get; }

    /// <summary>The zone the compressor runs in. Null outside the envelope and without a signal; see <see cref="IsOutside"/>.</summary>
    public EnvelopeZone? CurrentZone => (EnvelopeZone?)GetValue(CurrentZoneProperty);
    public event EventHandler? CurrentZoneChanged;

    /// <summary>There is a reading, and it is in no zone.</summary>
    public bool IsOutside => HasSignal && CurrentZone is null;
    private bool HasSignal => double.IsFinite(Evaporating) && double.IsFinite(Condensing);

    protected override Size NaturalSize => new(ShowZoneTable ? 860 : 480, 420);
    private protected override bool IsPointing => _pointer is not null;
    internal int? Pointer => _pointer;
    internal IReadOnlyList<Point> Labels => _labels;
    internal IReadOnlyList<(int Zone, Rect Area)> Rows => _rows;

    private (Tone Tone, string Text) State => !HasSignal ? (Tone.Neutral, UiTexts.Get("No signal"))
        : Zones.Count == 0 ? (Tone.Neutral, UiTexts.Get("No zones"))
        : CurrentZone is not { } zone ? (Tone.Danger, UiTexts.Get("Outside the envelope"))
        : (zone.Tone, Title(Zones.IndexOf(zone)) + (zone.Limits.Count > 0 ? ": " + zone.LimitText : ""));

    public override string Description => (HasSignal ? UiTexts.Fill($"Evaporating {ValueText(Evaporating)}, condensing {ValueText(Condensing)}, ") : "") + State.Text;

    /// <summary>Sets both temperatures as one step, so that <see cref="CurrentZoneChanged"/> never sees half of a move.</summary>
    public void SetOperatingPoint(double evaporating, double condensing)
    {
        _moving = true;
        try { SetCurrentValue(EvaporatingProperty, evaporating); SetCurrentValue(CondensingProperty, condensing); }
        finally { _moving = false; }
        UpdateZone();
    }
    private bool _moving;

    /// <summary>Puts these zones in place of the ones shown.</summary>
    public void ShowZones(IEnumerable<EnvelopeZone> zones)
    {
        var all = zones.ToArray();
        Zones.Clear();
        foreach (var zone in all) Zones.Add(zone);
    }

    private string Number(int zone) => string.IsNullOrEmpty(Zones[zone].Number) ? (zone + 1).ToString(CultureInfo.CurrentCulture) : Zones[zone].Number;
    private string Title(int zone) => UiTexts.Fill($"Zone {Number(zone)}, {Zones[zone].Name}");

    private void UpdateZone()
    {
        if (_moving) return;
        var old = _description;
        SetValue(CurrentZoneKey, Zones.LastOrDefault(z => z.Contains(Evaporating, Condensing)));
        RaiseDescriptionChanged(old);
        _description = Description;
    }
    private string _description = "";

    // ---- Drawing ----

    internal (double Min, double Max) EvaporatingAxis { get; private set; } = (0, 1);
    internal Point Place(double evaporating, double condensing) => new(
        Plot.Left + (evaporating - EvaporatingAxis.Min) / (EvaporatingAxis.Max - EvaporatingAxis.Min) * Plot.Width, Y(condensing));

    protected override void Draw(DrawingContext context, Size size)
    {
        _rows.Clear();
        Plot = default;
        var top = 0.0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 4;
        }
        DrawState(context, State.Tone, State.Text, new Point(0, top), size.Width);
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        top += line + 10;

        var chart = new Rect(0, top, size.Width, Math.Max(size.Height - top, 0));
        if (ShowZoneTable && Zones.Count > 0)
        {
            var row = line + 6;
            if (size.Width >= 600)
            {
                var width = Math.Min(DrawTable(null, new Rect(0, 0, size.Width * 0.55, chart.Height), row), size.Width * 0.55);
                DrawTable(context, new Rect(size.Width - width, top, width, chart.Height), row);
                chart.Width -= width + 24;
            }
            else
            {
                var height = Math.Min((Zones.Count + 1) * row, chart.Height * 0.45);
                chart.Height = Math.Max(chart.Height - height - 10, 0);
                DrawTable(context, new Rect(0, chart.Bottom + 10, size.Width, height), row);
            }
        }
        DrawChart(context, chart, line);
    }

    private void DrawChart(DrawingContext context, Rect room, double line)
    {
        var corners = Zones.SelectMany(z => z.Points).ToArray();
        if (corners.Length == 0) corners = [new(-30, 20), new(20, 70)];
        // The axes names take one line above and one below.
        if (!DrawAxes(context, new Size(room.Width, room.Bottom - line - 2), room.Top + line + 2, corners.Min(p => p.Y), corners.Max(p => p.Y))) { Plot = default; return; }
        context.DrawText(Text(UiTexts.Fill($"Condensing, {Unit}"), SmallSize, SecondaryBrush, maxWidth: room.Width), room.TopLeft);
        var below = Text(UiTexts.Fill($"Evaporating, {Unit}"), SmallSize, SecondaryBrush, maxWidth: Plot.Width);
        context.DrawText(below, new Point(Plot.Right - below.Width, room.Bottom - line));

        var count = Math.Clamp((int)(Plot.Width / 60), 2, 10);
        var (min, max) = Scale.Round(corners.Min(p => p.X), corners.Max(p => p.X), count);
        if (double.IsFinite(EvaporatingMinimum)) min = EvaporatingMinimum;
        if (double.IsFinite(EvaporatingMaximum)) max = EvaporatingMaximum;
        EvaporatingAxis = (min, max > min ? max : min + 1);
        foreach (var tick in Scale.Ticks(min, EvaporatingAxis.Max, count))
        {
            var x = Math.Round(Place(tick, 0).X) + 0.5;
            context.DrawLine(new Pen(TrackBrush, 1), new Point(x, Plot.Top), new Point(x, Plot.Bottom));
            var text = Text(Scale.Text(tick, Scale.Step(EvaporatingAxis.Max - min, count)), SmallSize, SecondaryBrush);
            context.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, Math.Max(room.Right - text.Width, 0)), Plot.Bottom + 5));
        }

        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 1, 1)));
        var shapes = Zones.Select(z => z.Points.Select(p => Place(p.X, p.Y)).ToArray()).ToArray();
        var current = CurrentZone is { } zone ? Zones.IndexOf(zone) : -1;
        for (var i = 0; i < shapes.Length; i++)
        {
            var area = Polygon(shapes[i]);
            context.DrawGeometry(Background ?? TipBrush, null, area); // hides the zones it lies on
            context.PushOpacity(i == current ? 0.5 : 0.2);
            context.DrawGeometry(BrushFor(Zones[i].Tone), null, area);
            context.Pop();
            context.DrawGeometry(null, new Pen(SecondaryBrush, 1) { LineJoin = PenLineJoin.Round }, area);
        }
        if (current >= 0) context.DrawGeometry(null, new Pen(Foreground, 2) { LineJoin = PenLineJoin.Round }, Polygon(shapes[current]));
        if (_pointer is { } p && p != current) context.DrawGeometry(null, new Pen(AccentBrush, 2) { LineJoin = PenLineJoin.Round }, Polygon(shapes[p]));
        DrawLimitLines(context);

        _labels = [.. shapes.Select((s, i) => LabelPlace(s, shapes[(i + 1)..]))];
        for (var i = 0; i < _labels.Length; i++)
        {
            var text = Text(Number(i), SmallSize, Foreground, bold: true);
            context.DrawText(text, new Point(_labels[i].X - text.Width / 2, _labels[i].Y - text.Height / 2));
        }
        context.Pop();
        DrawLimitNames(context, [.. _labels.Select(l => new Rect(l.X - 8, l.Y - 8, 16, 16))]);

        if (HasSignal)
        {
            // Off the axes, the mark waits hollow at the edge.
            var true_ = Place(Math.Clamp(Evaporating, -1e6, 1e6), Math.Clamp(Condensing, -1e6, 1e6));
            var at = new Point(Math.Clamp(true_.X, Plot.Left, Plot.Right), Math.Clamp(true_.Y, Plot.Top, Plot.Bottom));
            var guide = new Pen(Foreground, 1) { DashStyle = new DashStyle([2, 3], 0) };
            context.DrawLine(guide, at, new Point(at.X, Plot.Bottom));
            context.DrawLine(guide, at, new Point(Plot.Left, at.Y));
            context.DrawEllipse(at == true_ ? Foreground : null, new Pen(at == true_ ? TipBrush : Foreground, 2), at, 6, 6);
        }
        if (_pointer is { } pointer && pointer < Zones.Count)
            DrawTip(context, _labels[pointer], Title(pointer), [.. Zones[pointer].Limits.Select(l => ((Brush?)null, l.Name, l.Text))]);
    }

    /// <summary>One row per zone and one column per kind of limit. Returns the width it needs; draws nothing without a context.</summary>
    private double DrawTable(DrawingContext? context, Rect room, double row)
    {
        const double gap = 16;
        var number = Math.Max(Text("15", SmallSize, SecondaryBrush, bold: true).Width, Zones.Select((_, i) => Text(Number(i), SmallSize, SecondaryBrush, bold: true).Width).Max()) + 12;
        var names = Zones.SelectMany(z => z.Limits).Select(l => l.Name).Distinct().ToArray();
        double Wide(IEnumerable<string> texts) => texts.Select(t => Text(t, SmallSize, Foreground, bold: true).Width).DefaultIfEmpty().Max();
        string Cell(EnvelopeZone zone, string name) => string.Join(", ", zone.Limits.Where(l => l.Name == name).Select(l => l.Text));
        var zoneWidth = Math.Max(Wide(Zones.Select(z => z.Name)) + 16, 40);
        var columns = names.Select(n => (Name: n, Width: Wide([n, .. Zones.Select(z => Cell(z, n))]))).ToArray();
        var full = number + zoneWidth + columns.Sum(c => gap + c.Width) + 8;
        if (context is null) return full;

        // Too narrow: the zone names give way first, then the last columns.
        zoneWidth = Math.Max(zoneWidth - Math.Max(full - room.Width, 0), Math.Min(zoneWidth, 90));
        var left = room.Left + number + zoneWidth;
        var places = new List<(string Name, double X, double Width)>();
        foreach (var (name, width) in columns)
        {
            if (left + gap + width > room.Right + 0.5) break;
            places.Add((name, left + gap, width));
            left += gap + width;
        }

        var lines = (int)(room.Height / row);
        if (lines < 2) return full;
        var shown = Zones.Count <= lines - 1 ? Zones.Count : lines - 2;
        context.DrawText(Text(UiTexts.Get("Zone"), SmallSize, SecondaryBrush, maxWidth: number + zoneWidth), new Point(room.Left + 6, room.Top + 3));
        foreach (var (name, x, width) in places) context.DrawText(Text(name, SmallSize, SecondaryBrush, maxWidth: width + 1), new Point(x, room.Top + 3));
        context.DrawLine(new Pen(LineBrush, 1), new Point(room.Left, room.Top + row - 0.5), new Point(room.Right, room.Top + row - 0.5));
        for (var i = 0; i < shown; i++)
        {
            var zone = Zones[i];
            var area = new Rect(room.Left, room.Top + row * (i + 1), room.Width, row);
            _rows.Add((i, area));
            var current = zone == CurrentZone;
            if (current || _pointer == i) context.DrawRoundedRectangle(current ? TrackBrush : null, _pointer == i ? new Pen(AccentBrush, 1) : null, Rect.Inflate(area, -0.5, -0.5), 3, 3);
            context.DrawText(Text(Number(i), SmallSize, Foreground, bold: true), new Point(area.Left + 6, area.Top + 3));
            DrawState(context, zone.Tone, zone.Name, new Point(area.Left + number, area.Top + 3), zoneWidth);
            foreach (var (name, x, width) in places) context.DrawText(Text(Cell(zone, name), SmallSize, Foreground, bold: current, maxWidth: width + 1), new Point(x, area.Top + 3));
        }
        if (shown < Zones.Count) context.DrawText(Text(UiTexts.Fill($"and {Zones.Count - shown} more"), SmallSize, SecondaryBrush, maxWidth: room.Width), new Point(room.Left + 6, room.Top + row * (shown + 1) + 3));
        return full;
    }

    internal static double Distance(Point p, Point a, Point b)
    {
        var line = b - a;
        var along = line.LengthSquared > 0 ? Math.Clamp((p - a) * line / line.LengthSquared, 0, 1) : 0;
        return (p - (a + line * along)).Length;
    }

    /// <summary>The spot farthest from every edge, in the part that no later zone covers.</summary>
    private static Point LabelPlace(Point[] shape, Point[][] above)
    {
        var box = new Rect(shape[0], shape[0]);
        foreach (var p in shape) box.Union(p);
        Point best = new(shape.Average(p => p.X), shape.Average(p => p.Y));
        var room = -1.0;
        var others = above.Where(o => o.Min(p => p.X) < box.Right && o.Max(p => p.X) > box.Left && o.Min(p => p.Y) < box.Bottom && o.Max(p => p.Y) > box.Top).ToArray();
        for (var i = 1; i < 16; i++)
            for (var j = 1; j < 16; j++)
            {
                var p = new Point(box.Left + box.Width * i / 16, box.Top + box.Height * j / 16);
                if (!Inside(p, shape) || others.Any(o => Inside(p, o))) continue;
                var free = Math.Min(Edge(p, shape), others.Select(o => Edge(p, o)).DefaultIfEmpty(double.MaxValue).Min());
                if (free > room + 1e-6) (room, best) = (free, p);
            }
        return best;

        static double Edge(Point p, Point[] shape)
        {
            var least = double.MaxValue;
            for (var i = 0; i < shape.Length; i++) least = Math.Min(least, Distance(p, shape[i], shape[(i + 1) % shape.Length]));
            return least;
        }

        static bool Inside(Point p, Point[] shape)
        {
            var inside = false;
            for (var i = 0; i < shape.Length; i++)
            {
                Point a = shape[i], b = shape[(i + 1) % shape.Length];
                if (a.Y > p.Y != b.Y > p.Y && p.X < a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) inside = !inside;
            }
            return inside;
        }
    }

    // ---- Pointer ----

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var at = e.GetPosition(this);
        if (_rows.Where(r => r.Area.Contains(at)).Select(r => (int?)r.Zone).FirstOrDefault() is { } row) SetPointer(row);
        else base.OnMouseMove(e);
    }

    private protected override void PointAt(Point at)
    {
        if (Plot.Width <= 0) return;
        var evaporating = EvaporatingAxis.Min + (at.X - Plot.Left) / Plot.Width * (EvaporatingAxis.Max - EvaporatingAxis.Min);
        var condensing = Axis.Min + (Plot.Bottom - at.Y) / Plot.Height * (Axis.Max - Axis.Min);
        var zone = Zones.LastOrDefault(z => z.Contains(evaporating, condensing));
        SetPointer(zone is null || !Plot.Contains(at) ? null : Zones.IndexOf(zone));
    }

    private protected override void MovePointer(int steps)
    {
        if (Zones.Count == 0) return;
        var start = CurrentZone is { } zone ? Zones.IndexOf(zone) : 0;
        SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 0, Zones.Count - 1) : start);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? zone)
    {
        if (_pointer == zone) return;
        _pointer = zone;
        InvalidateVisual();
    }

    private sealed class ZoneCollection(Action changed) : ObservableCollection<EnvelopeZone>
    {
        protected override void InsertItem(int index, EnvelopeZone item)
        {
            if (Count >= MaxZones) throw new InvalidOperationException($"An envelope shows at most {MaxZones} zones.");
            Check(item);
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, EnvelopeZone item)
        {
            if (!ReferenceEquals(this[index], item)) Check(item);
            base.SetItem(index, item);
        }

        private void Check(EnvelopeZone item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (Contains(item)) throw new ArgumentException($"The envelope already has the zone '{item.Name}'.");
            if (item.Points is not { Count: >= 3 } points || points.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y)))
                throw new ArgumentException($"The zone '{item.Name}' needs at least three corners, all of them numbers.");
        }

        protected override void OnCollectionChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            base.OnCollectionChanged(e);
            changed();
        }
    }
}
