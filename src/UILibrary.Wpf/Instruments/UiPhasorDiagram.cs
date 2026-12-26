using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Voltages and currents as arrows, such as those of three phases. The currents are the arrows with a dashed line and have a scale of their own.</summary>
public class UiPhasorDiagram : UiChart
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiPhasorDiagram), Meta(value));
    public static readonly DependencyProperty VoltageUnitProperty = Add(nameof(VoltageUnit), "V");
    public static readonly DependencyProperty CurrentUnitProperty = Add(nameof(CurrentUnit), "A");
    public static readonly DependencyProperty VoltageMaximumProperty = Add(nameof(VoltageMaximum), double.NaN);
    public static readonly DependencyProperty CurrentMaximumProperty = Add(nameof(CurrentMaximum), double.NaN);

    private readonly HashSet<Phasor> _watched = [];
    private int? _pointer;

    public UiPhasorDiagram() => Phasors.CollectionChanged += (_, _) =>
    {
        // Weak, because the phasors can outlive this.
        foreach (var gone in _watched.Except(Phasors).ToArray()) { _watched.Remove(gone); PropertyChangedEventManager.RemoveHandler(gone, OnValueChanged, ""); }
        foreach (var added in Phasors) if (_watched.Add(added)) PropertyChangedEventManager.AddHandler(added, OnValueChanged, "");
        _pointer = null;
        InvalidateVisual();
    };

    /// <summary>The first voltage and the first current belong together, and so on. They get the same color.</summary>
    public ObservableCollection<Phasor> Phasors { get; } = [];
    public string VoltageUnit { get => (string)GetValue(VoltageUnitProperty); set => SetValue(VoltageUnitProperty, value); }
    public string CurrentUnit { get => (string)GetValue(CurrentUnitProperty); set => SetValue(CurrentUnitProperty, value); }
    /// <summary>The voltage at the outer circle. NaN, the default, fits it to the largest one.</summary>
    public double VoltageMaximum { get => (double)GetValue(VoltageMaximumProperty); set => SetValue(VoltageMaximumProperty, value); }
    /// <summary>The current at the outer circle. NaN, the default, gives the largest one three quarters of it.</summary>
    public double CurrentMaximum { get => (double)GetValue(CurrentMaximumProperty); set => SetValue(CurrentMaximumProperty, value); }

    protected override Size NaturalSize => new(420, 300);
    private protected override bool IsPointing => _pointer is not null;
    internal Phasor? Pointed => _pointer is { } p && p < Phasors.Count ? Phasors[p] : null;

    private void OnValueChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

    private Phasor[] Of(bool isCurrent) => [.. Phasors.Where(p => p.IsCurrent == isCurrent)];
    private int SlotOf(Phasor phasor) => Array.IndexOf(Of(phasor.IsCurrent), phasor) % 8;
    private string Words(Phasor phasor) => !phasor.HasSignal ? UiTexts.Get("No signal") : $"{Size(phasor)}, {Angle(phasor.Angle)}";
    private string Size(Phasor phasor) => $"{phasor.Magnitude.ToString(Format, CultureInfo.CurrentCulture)} {(phasor.IsCurrent ? CurrentUnit : VoltageUnit)}".Trim();
    private static string Angle(double angle) => $"{Phasor.Turn(angle).ToString("0.#", CultureInfo.CurrentCulture)}°";

    /// <summary>The voltage or current that a phasor belongs with.</summary>
    private Phasor? PartnerOf(Phasor phasor) => Of(!phasor.IsCurrent) is var others && Array.IndexOf(Of(phasor.IsCurrent), phasor) is var i && i < others.Length ? others[i] : null;

    /// <summary>The order of the voltages. Unknown unless there are three.</summary>
    public PhaseOrder Order => Of(false) is { Length: 3 } u ? ThreePhase.Order(u[0], u[1], u[2]) : PhaseOrder.Unknown;

    /// <summary>What is known of the voltages and the currents as a whole, in rows.</summary>
    internal IReadOnlyList<(string Name, string Value, bool IsWrong)> Findings
    {
        get
        {
            var rows = new List<(string, string, bool)>();
            Phasor[] u = Of(false), i = Of(true);
            if (u.Length == 3 && u.All(p => p.HasSignal))
            {
                var order = Order;
                rows.Add((UiTexts.Get("Phase order"), order switch { PhaseOrder.Forward => $"{u[0].Name}, {u[1].Name}, {u[2].Name}", PhaseOrder.Reverse => UiTexts.Fill($"Reverse: {u[0].Name}, {u[2].Name}, {u[1].Name}"), _ => UiTexts.Get("Not clear") }, order != PhaseOrder.Forward));
                Unbalance(UiTexts.Get("Unbalance of the voltages"), u);
            }
            if (i.Length == 3 && i.All(p => p.HasSignal)) Unbalance(UiTexts.Get("Unbalance of the currents"), i);
            for (var n = 0; n < Math.Min(u.Length, i.Length); n++)
                if (ThreePhase.PowerFactor(u[n], i[n]) is var factor && double.IsFinite(factor)) rows.Add((UiTexts.Fill($"Power factor, {i[n].Name}"), Factor(u[n], i[n], factor), false));
            return rows;

            void Unbalance(string name, Phasor[] three)
            {
                if (ThreePhase.Unbalance(three[0], three[1], three[2]) is var part && double.IsFinite(part)) rows.Add((name, $"{part.ToString("0.0", CultureInfo.CurrentCulture)} %", false));
            }
        }
    }

    // A current that comes after its voltage lags, as in a motor.
    private static string Factor(Phasor voltage, Phasor current, double factor)
    {
        var angle = Phasor.Turn(voltage.Angle - current.Angle);
        return factor.ToString("0.00", CultureInfo.CurrentCulture) + (factor > 0.9995 || factor < 0 ? "" : angle > 0 ? " lagging" : " leading");
    }

    public override string Description => Phasors.Count == 0 ? UiTexts.Get("No data")
        : string.Join(", ", Phasors.Select(p => $"{p.Name} {Words(p)}")) + string.Concat(Findings.Select(f => $". {f.Name}: {f.Value}"));

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Phasors.Count == 0)
        {
            DrawNothing(context, size, top);
            return;
        }
        var findings = Findings;
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        if (Order == PhaseOrder.Reverse)
        {
            DrawState(context, Controls.Tone.Warning, UiTexts.Get("Reverse phase order"), new Point(0, top), size.Width);
            top += line + 4;
        }
        var height = size.Height - top;
        // The numbers go beside the circle where there is room, or else are left to the tooltip.
        var hasNumbers = size.Width >= height * 0.9 + 170 && height >= line * 3;
        var around = Math.Min(height, hasNumbers ? size.Width - 190 : size.Width);
        var edge = Text("180°", SmallSize - 1, SecondaryBrush).Width;
        var radius = around / 2 - Math.Max(line, edge) - 5;
        if (radius < 16) return;
        var center = new Point(hasNumbers ? around / 2 : size.Width / 2, top + height / 2);
        Plot = new Rect(center.X - radius, center.Y - radius, 2 * radius, 2 * radius);

        var grid = new Pen(TrackBrush, 1);
        for (var angle = 0; angle < 360; angle += 30) context.DrawLine(grid, center, At(center, radius, angle));
        context.DrawEllipse(null, grid, center, radius / 2, radius / 2);
        context.DrawEllipse(null, new Pen(LineBrush, 1), center, radius, radius);
        foreach (var angle in new[] { 0, 90, 180, -90 })
        {
            var text = Text($"{angle}°", SmallSize - 1, SecondaryBrush);
            var at = At(center, radius + 4, angle);
            context.DrawText(text, new Point(at.X - (angle == 0 ? 0 : angle == 180 ? text.Width : text.Width / 2), at.Y - (angle == 90 ? text.Height : angle == -90 ? 0 : text.Height / 2)));
        }
        var names = new List<Rect>();
        // Voltages first, so that the shorter currents are on top.
        foreach (var phasor in Of(false).Concat(Of(true)).Where(p => p.HasSignal && p.Magnitude > 0))
        {
            var tip = TipOf(phasor, center, radius);
            var brush = SeriesBrush(SlotOf(phasor));
            var width = phasor == Pointed ? 4.5 : phasor.IsCurrent ? 2 : 3;
            var way = tip - center;
            if (way.Length < 1) continue;
            way.Normalize();
            var side = new Vector(-way.Y, way.X);
            var head = Math.Min(phasor.IsCurrent ? 9 : 12, (tip - center).Length);
            context.DrawLine(new Pen(brush, width) { DashStyle = phasor.IsCurrent ? new DashStyle([3, 1.5], 0) : DashStyles.Solid, DashCap = PenLineCap.Flat }, center, tip - way * head * 0.8);
            context.DrawGeometry(brush, null, Polygon(tip, tip - way * head + side * head * 0.42, tip - way * head - side * head * 0.42));
            var name = Text(phasor.Name, SmallSize, Foreground, bold: true);
            // Beside the tip, and on towards the center where another name is.
            for (var back = 0.0; back < 0.7; back += 0.12)
            {
                var at = tip + (center - tip) * back + side * (name.Width / 2 + 8);
                var box = new Rect(at.X - name.Width / 2, at.Y - name.Height / 2, name.Width, name.Height);
                if (names.Any(box.IntersectsWith)) continue;
                context.DrawText(name, box.TopLeft);
                names.Add(box);
                break;
            }
        }
        context.DrawEllipse(Foreground, null, center, 2.5, 2.5);
        if (hasNumbers) DrawNumbers(context, new Rect(around + 16, top, size.Width - around - 16, height), line + 5, findings);
        if (Pointed is not { } pointed) return;
        var rows = new List<(Brush?, string, string)> { (SeriesBrush(SlotOf(pointed)), pointed.IsCurrent ? UiTexts.Get("Current") : UiTexts.Get("Voltage"), pointed.HasSignal ? Size(pointed) : UiTexts.Get("No signal")) };
        if (pointed.HasSignal) rows.Add((null, UiTexts.Get("Angle"), Angle(pointed.Angle)));
        if (PartnerOf(pointed) is { } partner && (pointed.IsCurrent ? (partner, pointed) : (pointed, partner)) is var (voltage, current) && ThreePhase.PowerFactor(voltage, current) is var factor && double.IsFinite(factor))
            rows.Add((null, UiTexts.Get("Power factor"), Factor(voltage, current, factor)));
        DrawTip(context, pointed.HasSignal ? TipOf(pointed, center, radius) : center, pointed.Name, rows);
    }

    private void DrawNumbers(DrawingContext context, Rect room, double line, IReadOnlyList<(string Name, string Value, bool IsWrong)> findings)
    {
        var rows = Phasors.Select(p => (p.Name, Value: Words(p), IsWrong: false, Phasor: (Phasor?)p)).Concat(findings.Select(f => (f.Name, f.Value, f.IsWrong, (Phasor?)null))).Take((int)(room.Height / line)).ToArray();
        var y = room.Y + Math.Max(room.Height - rows.Length * line, 0) / 2;
        foreach (var (name, value, isWrong, phasor) in rows)
        {
            var words = Text(value, SmallSize, Foreground, bold: true, maxWidth: room.Width * 0.75);
            if (phasor is not null)
            {
                var pen = new Pen(SeriesBrush(SlotOf(phasor)), 3) { DashStyle = phasor.IsCurrent ? new DashStyle([1.5, 1], 0) : DashStyles.Solid, DashCap = PenLineCap.Flat };
                context.DrawLine(pen, new Point(room.X, y + line / 2 - 2), new Point(room.X + 14, y + line / 2 - 2));
            }
            else if (isWrong) DrawState(context, Controls.Tone.Warning, "", new Point(room.X, y), 20);
            context.DrawText(Text(name, SmallSize, SecondaryBrush, maxWidth: Math.Max(room.Width - 28 - words.Width, 1)), new Point(room.X + 20, y));
            context.DrawText(words, new Point(room.Right - words.Width, y));
            y += line;
        }
    }

    private static Point At(Point center, double radius, double angle) => new(center.X + Math.Cos(angle * Math.PI / 180) * radius, center.Y - Math.Sin(angle * Math.PI / 180) * radius);

    private Point TipOf(Phasor phasor, Point center, double radius)
    {
        var set = phasor.IsCurrent ? CurrentMaximum : VoltageMaximum;
        var full = double.IsFinite(set) && set > 0 ? set : Of(phasor.IsCurrent).Where(p => p.HasSignal).Max(p => p.Magnitude) / (phasor.IsCurrent ? 0.75 : 1);
        return At(center, full > 0 ? Math.Min(phasor.Magnitude / full, 1) * radius : 0, phasor.Angle);
    }

    internal Point TipOf(Phasor phasor) => TipOf(phasor, new Point(Plot.X + Plot.Width / 2, Plot.Y + Plot.Height / 2), Plot.Width / 2);

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty) return;
        var center = new Point(Plot.X + Plot.Width / 2, Plot.Y + Plot.Height / 2);
        int? best = null;
        var least = 12.0;
        for (var i = 0; i < Phasors.Count; i++)
        {
            if (!Phasors[i].HasSignal || TipOf(Phasors[i]) - center is not { LengthSquared: > 0 } way) continue;
            // Lines are close together near the center, so the place along the line counts a little too.
            var along = Math.Clamp((at - center) * way / way.LengthSquared, 0, 1);
            var away = (center + way * along - at).Length;
            if (along > 0.15 && away < least) (least, best) = (away, i);
        }
        SetPointer(best);
    }

    private protected override void MovePointer(int steps)
    {
        if (Phasors.Count > 0) SetPointer(_pointer is { } p ? (p + steps + Phasors.Count) % Phasors.Count : 0);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? index)
    {
        if (_pointer == index) return;
        _pointer = index;
        InvalidateVisual();
    }
}
