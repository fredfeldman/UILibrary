using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Parts of a whole, as slices of a pie or a ring, with their names and shares beside it. For more than about six parts, a <see cref="UiBarChart"/> is easier to read.</summary>
public class UiPieChart : UiChart
{
    /// <summary>As many as there are colors.</summary>
    private const int Colors = 8;

    private readonly HashSet<BarItem> _watched = [];
    private int? _pointer;

    public UiPieChart() => Items.CollectionChanged += OnItemsChanged;

    public static readonly DependencyProperty HoleProperty = DependencyProperty.Register(nameof(Hole), typeof(double), typeof(UiPieChart), Meta(0.0), v => (double)v is >= 0 and <= 0.9);
    public static readonly DependencyProperty MaximumSlicesProperty = DependencyProperty.Register(nameof(MaximumSlices), typeof(int), typeof(UiPieChart),
        new FrameworkPropertyMetadata(Colors, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiPieChart)d)._pointer = null), v => (int)v is >= 2 and <= Colors);
    public static readonly DependencyProperty ShowLegendProperty = DependencyProperty.Register(nameof(ShowLegend), typeof(bool), typeof(UiPieChart), Meta(true));

    /// <summary>The parts, clockwise from the top. Only values above zero have a slice.</summary>
    public ObservableCollection<BarItem> Items { get; } = [];
    /// <summary>Part of the radius that is empty, from 0 for a pie to 0.9. A ring such as 0.6 has the total in its middle.</summary>
    public double Hole { get => (double)GetValue(HoleProperty); set => SetValue(HoleProperty, value); }
    /// <summary>With more parts than this, the smallest ones become one slice with the name "Other".</summary>
    public int MaximumSlices { get => (int)GetValue(MaximumSlicesProperty); set => SetValue(MaximumSlicesProperty, value); }
    /// <summary>Has the names and shares beside the pie.</summary>
    public bool ShowLegend { get => (bool)GetValue(ShowLegendProperty); set => SetValue(ShowLegendProperty, value); }

    internal int? Pointer => _pointer;
    private protected override bool IsPointing => _pointer is not null;

    /// <summary>What the pie shows: name, value and share of the whole. The last one can be the rest.</summary>
    internal IReadOnlyList<(string Name, double Value, double Share, bool IsRest)> Slices()
    {
        var parts = Items.Where(i => double.IsFinite(i.Value) && i.Value > 0).ToList();
        var total = parts.Sum(p => p.Value);
        if (!double.IsFinite(total)) return [];
        List<BarItem> own = parts.Count <= MaximumSlices ? parts : [.. parts.OrderByDescending(p => p.Value).Take(MaximumSlices - 1)];
        var rest = parts.Except(own).Sum(p => p.Value);
        var slices = parts.Where(own.Contains).Select(p => (p.Name, p.Value, p.Value / total, false)).ToList();
        if (own.Count < parts.Count) slices.Add((UiTexts.Get("Other"), rest, rest / total, true));
        return slices;
    }

    private static string Percent(double share) => share.ToString(share < 0.0995 ? "P1" : "P0", CultureInfo.CurrentCulture);

    public override string Description
    {
        get
        {
            var slices = Slices();
            if (slices.Count == 0) return UiTexts.Get("No data");
            var left = Items.Count(i => !(double.IsFinite(i.Value) && i.Value > 0));
            return UiTexts.Fill($"Total {ValueText(slices.Sum(s => s.Value))}: ") + string.Join(", ", slices.Select(s => $"{s.Name} {ValueText(s.Value)}, {Percent(s.Share)}")) + (left > 0 ? UiTexts.Fill($". {left} without a value above zero") : "");
        }
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Items).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnValueChanged, nameof(BarItem.Value));
        }
        foreach (var item in Items)
            if (_watched.Add(item)) PropertyChangedEventManager.AddHandler(item, OnValueChanged, nameof(BarItem.Value));
        _pointer = null;
        InvalidateVisual();
    }

    private void OnValueChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        var slices = Slices();
        if (_pointer >= slices.Count) _pointer = null;
        if (slices.Count == 0)
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var room = new Rect(0, top, size.Width, Math.Max(size.Height - top, 0));
        var line = Text("0", SmallSize, SecondaryBrush).Height + 6;
        var hasLegend = ShowLegend && room.Width >= 160 && room.Height >= line;
        var across = Math.Min(room.Height, hasLegend ? room.Width * 0.5 : room.Width) - 4;
        if (across < 12) return;
        var circle = new Rect(hasLegend ? 2 : (room.Width - across) / 2, room.Y + (room.Height - across) / 2, across, across);
        Plot = circle;
        var center = new Point(circle.X + across / 2, circle.Y + across / 2);
        double outer = across / 2, inner = outer * Hole, from = 0;
        // A line in the color of the page keeps the slices apart, also where two colors look alike.
        var gap = slices.Count > 1 ? new Pen(Background ?? TipBrush, 2) { LineJoin = PenLineJoin.Round } : null;
        for (var i = 0; i < slices.Count; i++)
        {
            context.DrawGeometry(BrushOf(i, slices[i].IsRest), gap, Slice(center, outer, inner, from, from + slices[i].Share));
            from += slices[i].Share;
        }
        if (_pointer is { } at)
        {
            var start = slices.Take(at).Sum(s => s.Share);
            context.DrawGeometry(null, new Pen(Foreground, 2) { LineJoin = PenLineJoin.Round }, Slice(center, outer - 1, inner, start, start + slices[at].Share));
        }
        if (inner > 0)
        {
            var name = Text(UiTexts.Get("Total"), SmallSize, SecondaryBrush);
            var total = Text(ValueText(slices.Sum(s => s.Value)), FontSize + 4, Foreground, bold: true);
            if (Math.Max(name.Width, total.Width) < inner * 1.8 && name.Height + total.Height < inner * 1.6)
            {
                context.DrawText(name, new Point(center.X - name.Width / 2, center.Y - (name.Height + total.Height) / 2));
                context.DrawText(total, new Point(center.X - total.Width / 2, center.Y - (name.Height + total.Height) / 2 + name.Height));
            }
        }
        if (hasLegend) DrawNames(context, new Rect(circle.Right + 16, room.Y, Math.Max(room.Width - circle.Right - 16, 1), room.Height), line, slices);
        if (_pointer is { } p)
        {
            var middle = (slices.Take(p).Sum(s => s.Share) + slices[p].Share / 2) * 2 * Math.PI;
            DrawTip(context, new Point(center.X + Math.Sin(middle) * outer * 0.7, 0), slices[p].Name, [(null, UiTexts.Get("Value"), ValueText(slices[p].Value)), (null, UiTexts.Get("Share"), Percent(slices[p].Share))]);
        }
    }

    private void DrawNames(DrawingContext context, Rect room, double line, IReadOnlyList<(string Name, double Value, double Share, bool IsRest)> slices)
    {
        // Without room for all, the last line says how many there are more.
        var fits = Math.Min(slices.Count, (int)(room.Height / line));
        if (fits < slices.Count) fits--;
        var shares = slices.Select(s => Text(Percent(s.Share), SmallSize, Foreground, bold: true)).ToArray();
        var widest = shares.Max(s => s.Width);
        var names = slices.Select(s => Text(s.Name, SmallSize, SecondaryBrush, maxWidth: Math.Max(room.Width - 18 - 12 - widest, 1))).ToArray();
        // Beside the names and not at the far edge
        var right = room.X + 18 + names.Max(n => n.Width) + 12 + widest;
        var y = room.Y + Math.Max(0, room.Height - line * (fits < slices.Count ? fits + 1 : fits)) / 2;
        for (var i = 0; i < fits; i++, y += line)
        {
            context.DrawRoundedRectangle(BrushOf(i, slices[i].IsRest), null, new Rect(room.X, y + (line - 10) / 2 - 1, 10, 10), 2, 2);
            context.DrawText(names[i], new Point(room.X + 18, y + 2));
            context.DrawText(shares[i], new Point(right - shares[i].Width, y + 2));
        }
        if (fits < slices.Count) context.DrawText(Text(UiTexts.Fill($"{slices.Count - fits} more"), SmallSize, SecondaryBrush), new Point(room.X + 18, y + 2));
    }

    private Brush BrushOf(int index, bool isRest) => isRest ? SecondaryBrush ?? Brushes.Gray : SeriesBrush(index);

    // From and to are parts of the whole turn, clockwise from the top.
    private static Geometry Slice(Point center, double outer, double inner, double from, double to)
    {
        if (to - from > 0.9999)
        {
            var whole = new GeometryGroup { Children = { new EllipseGeometry(center, outer, outer) } };
            if (inner > 0) whole.Children.Add(new EllipseGeometry(center, inner, inner));
            return whole;
        }
        Point At(double part, double radius) => new(center.X + Math.Sin(part * 2 * Math.PI) * radius, center.Y - Math.Cos(part * 2 * Math.PI) * radius);
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(inner > 0 ? At(from, inner) : center, true, true);
            g.LineTo(At(from, outer), true, false);
            g.ArcTo(At(to, outer), new Size(outer, outer), 0, to - from > 0.5, SweepDirection.Clockwise, true, false);
            if (inner > 0)
            {
                g.LineTo(At(to, inner), true, false);
                g.ArcTo(At(from, inner), new Size(inner, inner), 0, to - from > 0.5, SweepDirection.Counterclockwise, true, false);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private protected override void PointAt(Point at) => SetPointer(SliceAt(at));

    internal int? SliceAt(Point at)
    {
        if (Plot.IsEmpty) return null;
        double x = at.X - Plot.X - Plot.Width / 2, y = at.Y - Plot.Y - Plot.Height / 2, radius = Math.Sqrt(x * x + y * y);
        if (radius > Plot.Width / 2 || radius < Plot.Width / 2 * Hole) return null;
        var part = Math.Atan2(x, -y) / (2 * Math.PI);
        if (part < 0) part++;
        var slices = Slices();
        for (var i = 0; i < slices.Count; i++)
            if ((part -= slices[i].Share) < 0) return i;
        return slices.Count > 0 ? slices.Count - 1 : null;
    }

    private protected override void MovePointer(int steps)
    {
        if (Slices().Count is > 0 and var count) SetPointer(_pointer is { } p ? (p + steps + count) % count : 0);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? index)
    {
        if (_pointer == index) return;
        _pointer = index;
        InvalidateVisual();
    }
}
