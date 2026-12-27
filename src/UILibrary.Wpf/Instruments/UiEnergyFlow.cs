using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>Where energy comes from and where it goes, as bands that are as wide as the energy is much (a Sankey diagram).</summary>
public class UiEnergyFlow : UiChart
{
    public static readonly DependencyProperty FlowProperty = DependencyProperty.Register(nameof(Flow), typeof(EnergyFlow), typeof(UiEnergyFlow),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiEnergyFlow)d).OnFlow()));
    public static readonly DependencyProperty SelectedNameProperty = DependencyProperty.Register(nameof(SelectedName), typeof(string), typeof(UiEnergyFlow),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private const double NodeWidth = 12;
    private readonly List<(EnergyNode Node, Rect Box)> _nodes = [];
    private readonly List<(EnergyLink Link, Geometry Band, Rect Box)> _links = [];
    private object? _pointer; // a node or a link
    private string _description;

    static UiEnergyFlow() => UnitProperty.OverrideMetadata(typeof(UiEnergyFlow), new FrameworkPropertyMetadata("kWh"));

    public UiEnergyFlow() => _description = Description;

    /// <summary>Set a new one to show new values.</summary>
    public EnergyFlow? Flow { get => (EnergyFlow?)GetValue(FlowProperty); set => SetValue(FlowProperty, value); }
    /// <summary>The place that the user clicked. Its bands stand out. A click on the same place takes it back.</summary>
    public string? SelectedName { get => (string?)GetValue(SelectedNameProperty); set => SetValue(SelectedNameProperty, value); }

    protected override Size NaturalSize => new(640, 360);
    private protected override bool IsPointing => _pointer is not null;
    internal object? Pointed => _pointer;
    /// <summary>The places, as last drawn.</summary>
    internal IReadOnlyList<(EnergyNode Node, Rect Box)> Boxes => _nodes;

    private void OnFlow()
    {
        _pointer = null;
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private static string Percent(double part) => UiTexts.Format("{0} %", (part * 100).ToString("0.#", CultureInfo.CurrentCulture));

    public override string Description => Flow is not { Links.Count: > 0 } flow ? UiTexts.Get("No data")
        : string.Join(", ", flow.Links.Select(l => UiTexts.Fill($"{l.From} to {l.To} {ValueText(l.Value)}")));

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        _nodes.Clear();
        _links.Clear();
        var top = DrawTitle(context, size);
        if (Flow is not { Links.Count: > 0 } flow)
        {
            DrawNothing(context, size, top);
            return;
        }
        var line = Text("0", SmallSize, Foreground).Height;
        var room = new Rect(0, top + 2, size.Width, Math.Max(size.Height - top - 4, 0));
        if (room.Height < 20 || room.Width < 60) return;
        Plot = room;
        var layout = new EnergyFlowLayout(flow, room.Height, line * 2 + 6);
        var step = (room.Width - NodeWidth) / (flow.ColumnCount - 1);
        foreach (var node in flow.Nodes) _nodes.Add((node, new Rect(room.X + node.Column * step, room.Y + layout.Top(node), NodeWidth, Math.Max(layout.Height(node), 1))));
        for (var i = 0; i < flow.Links.Count; i++)
        {
            var link = flow.Links[i];
            double left = BoxOf(link.From).Right, right = BoxOf(link.To).Left, width = Math.Max(link.Value * layout.PerValue, 1);
            _links.Add((link, Band(left, room.Y + layout.Bands[i].From, right, room.Y + layout.Bands[i].To, width), new Rect(new Point(left, room.Y + Math.Min(layout.Bands[i].From, layout.Bands[i].To)), new Point(right, room.Y + Math.Max(layout.Bands[i].From, layout.Bands[i].To) + width))));
        }
        var picked = _pointer is EnergyNode at ? at.Name : SelectedName is { } name && flow[name] is not null ? name : null;
        foreach (var (link, band, _) in _links)
        {
            var isStrong = _pointer is EnergyLink pointed ? pointed == link : picked is not null && (link.From == picked || link.To == picked);
            context.PushOpacity(isStrong ? 0.75 : _pointer is null && picked is null ? 0.4 : 0.2);
            context.DrawGeometry(BrushOf(flow[link.From]!), null, band);
            context.Pop();
        }
        foreach (var (node, box) in _nodes)
        {
            context.DrawRectangle(BrushOf(node), null, box);
            if (node.Name == SelectedName) context.DrawRectangle(null, new Pen(Foreground, 2), box);
        }
        DrawNames(context, flow, room, step, line);

        if (_pointer is EnergyLink l) DrawTip(context, BoxOf(l.From).TopRight, UiTexts.Fill($"{l.From} to {l.To}"),
            [(BrushOf(flow[l.From]!), UiTexts.Get("Energy"), ValueText(l.Value)), (null, UiTexts.Fill($"Of {l.From}"), Percent(l.Value / flow[l.From]!.Value)), (null, UiTexts.Fill($"Of {l.To}"), Percent(l.Value / flow[l.To]!.Value))]);
        else if (_pointer is EnergyNode n)
        {
            var rows = new List<(Brush?, string, string)>();
            if (n.In > 0) rows.Add((BrushOf(n), UiTexts.Get("In"), ValueText(n.In)));
            if (n.Out > 0) rows.Add((n.In > 0 ? null : BrushOf(n), UiTexts.Get("Out"), ValueText(n.Out)));
            rows.Add((null, UiTexts.Get("Of all"), Percent(n.Value / flow.Total)));
            if (n.Difference != 0) rows.Add((null, n.Difference > 0 ? UiTexts.Get("Does not go on") : UiTexts.Get("Has no source"), $"{ValueText(Math.Abs(n.Difference))}, {Percent(Math.Abs(n.Difference) / n.Value)}"));
            DrawTip(context, BoxOf(n.Name).TopRight, n.Name, rows);
        }

        Rect BoxOf(string node) => _nodes.First(b => b.Node.Name == node).Box;
    }

    private Brush BrushOf(EnergyNode node) => SeriesBrush(node.Index % 8);

    // The names stand to the right of their place, and those of the last column to the left.
    private void DrawNames(DrawingContext context, EnergyFlow flow, Rect room, double step, double line)
    {
        var width = Math.Max(Math.Min(step - NodeWidth, room.Width) - 16, 1);
        // Two columns share the space between them.
        if (flow.ColumnCount == 2) width = Math.Max(width / 2 - 4, 1);
        if (width < 24) return;
        var taken = new List<Rect>();
        // The largest first: where there is no room for all, the small ones go without.
        foreach (var (node, box) in _nodes.OrderByDescending(n => n.Node.Value))
        {
            var isLast = node.Column == flow.ColumnCount - 1;
            var room2 = isLast || node.Column == flow.ColumnCount - 2 && flow.ColumnCount > 2 ? Math.Max(width / 2, 24) : width;
            var name = Text(node.Name, SmallSize, Foreground, bold: true, maxWidth: room2);
            var value = Text(ValueText(node.Value), SmallSize, Foreground, maxWidth: room2);
            foreach (var lines in new[] { 2, 1 })
            {
                double wide = lines == 2 ? Math.Max(name.Width, value.Width) : name.Width, high = lines * line;
                var place = new Rect(isLast ? box.Left - 6 - wide : box.Right + 6, Math.Clamp(box.Y + box.Height / 2 - high / 2, room.Top, Math.Max(room.Bottom - high, room.Top)), wide, high);
                if (taken.Any(place.IntersectsWith)) continue;
                context.DrawText(name, new Point(isLast ? place.Right - name.Width : place.X, place.Y));
                if (lines == 2) context.DrawText(value, new Point(isLast ? place.Right - value.Width : place.X, place.Y + line));
                taken.Add(place);
                break;
            }
        }
    }

    private static StreamGeometry Band(double left, double from, double right, double to, double width)
    {
        var middle = (left + right) / 2;
        var band = new StreamGeometry();
        using (var g = band.Open())
        {
            g.BeginFigure(new Point(left, from), true, true);
            g.BezierTo(new Point(middle, from), new Point(middle, to), new Point(right, to), true, true);
            g.LineTo(new Point(right, to + width), true, true);
            g.BezierTo(new Point(middle, to + width), new Point(middle, from + width), new Point(left, from + width), true, true);
        }
        band.Freeze();
        return band;
    }

    private protected override void PointAt(Point at)
    {
        object? found = _nodes.Where(n => Rect.Inflate(n.Box, 3, 1).Contains(at)).Select(n => n.Node).FirstOrDefault();
        // The one that is drawn last is on top.
        SetPointer(found ?? _links.LastOrDefault(l => l.Box.Contains(at) && l.Band.FillContains(at)).Link);
    }

    /// <summary>The arrow keys go through the places, and then through the bands.</summary>
    private protected override void MovePointer(int steps)
    {
        if (Flow is not { Links.Count: > 0 } flow) return;
        object[] all = [.. flow.Nodes, .. flow.Links];
        SetPointer(_pointer is null ? all[0] : all[Math.Clamp(Array.IndexOf(all, _pointer) + steps, 0, all.Length - 1)]);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(object? target)
    {
        if (Equals(_pointer, target)) return;
        _pointer = target;
        InvalidateVisual();
    }

    private bool SelectPointed()
    {
        if (_pointer is not EnergyNode node) return false;
        SetCurrentValue(SelectedNameProperty, SelectedName == node.Name ? null : node.Name);
        return true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        e.Handled = SelectPointed();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key is Key.Enter or Key.Space) e.Handled = SelectPointed();
    }
}
