using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A part of a <see cref="UiTreemap"/>. With parts of its own, its value is their sum.</summary>
public sealed class TreemapItem
{
    private double _value;

    public TreemapItem(string name, double value = double.NaN)
    {
        (Name, _value) = (name, value);
        Items.CollectionChanged += OnItemsChanged;
    }

    public TreemapItem(string name, IEnumerable<TreemapItem> items) : this(name)
    {
        foreach (var item in items) Items.Add(item);
    }

    public string Name { get; }
    public ObservableCollection<TreemapItem> Items { get; } = [];
    /// <summary>Counts only without parts. Zero, less, and no number take no room.</summary>
    public double Value
    {
        get => _value;
        set
        {
            if (_value.Equals(value)) return;
            _value = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>What it takes of the map.</summary>
    internal double Size => Items.Count > 0 ? Items.Sum(i => i.Size) : double.IsFinite(_value) && _value > 0 ? _value : 0;

    /// <summary>After a value or a list of parts changed, here or in a part below.</summary>
    public event EventHandler? Changed;

    private readonly HashSet<TreemapItem> _watched = [];

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Items).ToArray())
        {
            _watched.Remove(gone);
            gone.Changed -= OnPartChanged;
        }
        foreach (var item in Items)
            if (_watched.Add(item)) item.Changed += OnPartChanged;
        OnPartChanged(this, e);
    }

    private void OnPartChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Parts of a whole as rectangles, for more of them than a pie can show, and for parts within parts, such as the cost of the devices in each panel. The area is the value.
/// </summary>
public class UiTreemap : UiChart
{
    private readonly HashSet<TreemapItem> _watched = [];
    private List<Tile> _tiles = [];
    private TreemapItem? _pointer;

    /// <summary>A rectangle on the map. A part with parts of its own has one with a heading, below theirs.</summary>
    internal sealed record Tile(TreemapItem Item, Rect Place, int Color, string Path, bool IsGroup);

    public UiTreemap() => Items.CollectionChanged += OnItemsChanged;

    /// <summary>The parts of the first level. When they have parts of their own, each of them has a color.</summary>
    public ObservableCollection<TreemapItem> Items { get; } = [];

    internal IReadOnlyList<Tile> Tiles => _tiles;
    internal TreemapItem? Pointer => _pointer;
    private protected override bool IsPointing => _pointer is not null;
    private double Total => Items.Sum(i => i.Size);
    private IEnumerable<Tile> Leaves => _tiles.Where(t => !t.IsGroup);

    public override string Description
    {
        get
        {
            var total = Total;
            if (!(total > 0) || !double.IsFinite(total)) return UiTexts.Get("No data");
            string Say(TreemapItem item) => $"{item.Name} {ValueText(item.Size)}, {Percent(item.Size / total)}";
            var parts = Items.Where(i => i.Size > 0).OrderByDescending(i => i.Size).ToList();
            return UiTexts.Fill($"Total {ValueText(total)}: ") + string.Join(", ", parts.Take(10).Select(Say)) + (parts.Count > 10 ? UiTexts.Fill($", and {parts.Count - 10} more") : "");
        }
    }

    private static string Percent(double share) => share.ToString(share < 0.0995 ? "P1" : "P0", CultureInfo.CurrentCulture);

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Items).ToArray())
        {
            _watched.Remove(gone);
            WeakEventManager<TreemapItem, EventArgs>.RemoveHandler(gone, nameof(TreemapItem.Changed), OnItemChanged);
        }
        foreach (var item in Items)
            if (_watched.Add(item)) WeakEventManager<TreemapItem, EventArgs>.AddHandler(item, nameof(TreemapItem.Changed), OnItemChanged);
        OnItemChanged(this, e);
    }

    private void OnItemChanged(object? sender, EventArgs e) => InvalidateVisual();

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        _tiles = [];
        var top = DrawTitle(context, size);
        var total = Total;
        if (!(total > 0) || !double.IsFinite(total))
        {
            _pointer = null;
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        if (size.Height - top < 8) return;
        Plot = new Rect(0, top, size.Width, size.Height - top);
        var line = Text("0", SmallSize, Foreground).Height;
        Place(Items, Plot, "", null);
        // A part that is gone, or has parts of its own now, is nothing to point at.
        if (_pointer is not null && !Leaves.Any(t => t.Item == _pointer)) _pointer = null;

        foreach (var tile in _tiles)
        {
            var place = Rect.Inflate(tile.Place, tile.Place.Width > 4 ? -1 : 0, tile.Place.Height > 4 ? -1 : 0);
            var brush = SeriesBrush(tile.Color);
            if (tile.IsGroup)
            {
                context.PushOpacity(0.3);
                context.DrawRectangle(brush, null, place);
                context.Pop();
                if (place.Height > line + 4 && place.Width > 24) context.DrawText(Text(tile.Item.Name, SmallSize, Foreground, bold: true, maxWidth: place.Width - 10), new Point(place.X + 5, place.Y + 2));
                continue;
            }
            context.DrawRectangle(brush, null, place);
            var ink = InkOn((brush as SolidColorBrush)?.Color ?? Color.FromRgb(70, 130, 180));
            if (place.Height < line + 6 || place.Width < 30) continue;
            context.DrawText(Text(tile.Item.Name, SmallSize, ink, maxWidth: place.Width - 10), new Point(place.X + 5, place.Y + 3));
            var value = Text(ValueText(tile.Item.Size), SmallSize, ink, bold: true);
            if (place.Height >= 2 * line + 8 && place.Width >= value.Width + 10) context.DrawText(value, new Point(place.X + 5, place.Y + 3 + line));
        }

        if (_pointer is null) return;
        var chosen = Leaves.First(t => t.Item == _pointer);
        context.DrawRectangle(null, new Pen(Background ?? TipBrush, 4), Rect.Inflate(chosen.Place, -2, -2));
        context.DrawRectangle(null, new Pen(Foreground, 2), Rect.Inflate(chosen.Place, -1, -1));
        DrawTip(context, new Point(chosen.Place.X + chosen.Place.Width / 2, 0), chosen.Path, [(null, UiTexts.Get("Value"), ValueText(chosen.Item.Size)), (null, UiTexts.Get("Share"), Percent(chosen.Item.Size / total))]);

        void Place(IEnumerable<TreemapItem> items, Rect room, string above, int? color)
        {
            var parts = items.Where(i => i.Size > 0).OrderByDescending(i => i.Size).ToList();
            var colored = color is null && parts.Exists(p => p.Items.Count > 0);
            var places = Squares([.. parts.Select(p => p.Size)], room);
            for (var i = 0; i < parts.Count; i++)
            {
                // A color belongs to a place in the list, so it does not change with the values.
                var own = color ?? (colored ? Items.IndexOf(parts[i]) % 8 : 0);
                var path = above.Length > 0 ? $"{above}, {parts[i].Name}" : parts[i].Name;
                var isGroup = parts[i].Items.Count > 0;
                _tiles.Add(new Tile(parts[i], places[i], own, path, isGroup));
                if (!isGroup) continue;
                var heading = places[i].Height > 3 * line && places[i].Width > 40 ? line + 4 : 0;
                var inside = new Rect(places[i].X + 2, places[i].Y + 2 + heading, Math.Max(places[i].Width - 4, 0), Math.Max(places[i].Height - 4 - heading, 0));
                if (inside.Width > 0 && inside.Height > 0) Place(parts[i].Items, inside, path, own);
            }
        }
    }

    /// <summary>
    /// Divides a rectangle by the values, which come from large to small. Each row or column takes as many as make its rectangles most like squares, since long thin ones are hard to compare.
    /// </summary>
    internal static Rect[] Squares(double[] values, Rect room)
    {
        var places = new Rect[values.Length];
        var left = values.Sum();
        for (var first = 0; first < values.Length;)
        {
            var isWide = room.Width >= room.Height;
            var side = isWide ? room.Height : room.Width;
            var perValue = left > 0 ? room.Width * room.Height / left : 0;
            double sum = 0, worst = double.PositiveInfinity;
            var count = 0;
            while (first + count < values.Length)
            {
                var more = sum + values[first + count];
                var depth = side > 0 ? more * perValue / side : 0;
                // The longest and the shortest of the row are its first and its last.
                double Shape(double value) { var length = value * perValue / Math.Max(depth, 1e-9); return Math.Max(length / Math.Max(depth, 1e-9), depth / Math.Max(length, 1e-9)); }
                var shape = Math.Max(Shape(values[first]), Shape(values[first + count]));
                if (count > 0 && shape > worst) break;
                (sum, worst) = (more, shape);
                count++;
            }
            var thick = first + count == values.Length ? isWide ? room.Width : room.Height : side > 0 ? sum * perValue / side : 0;
            double at = 0;
            for (var i = first; i < first + count; i++)
            {
                var length = sum > 0 ? values[i] / sum * side : 0;
                places[i] = isWide ? new Rect(room.X, room.Y + at, thick, length) : new Rect(room.X + at, room.Y, length, thick);
                at += length;
            }
            room = isWide ? new Rect(room.X + thick, room.Y, Math.Max(room.Width - thick, 0), room.Height) : new Rect(room.X, room.Y + thick, room.Width, Math.Max(room.Height - thick, 0));
            left -= sum;
            first += count;
        }
        return places;
    }

    private protected override void PointAt(Point at) => SetPointer(Leaves.LastOrDefault(t => t.Place.Contains(at))?.Item);

    // By size within each group, as they are drawn.
    private protected override void MovePointer(int steps)
    {
        var leaves = Leaves.ToList();
        if (leaves.Count == 0) return;
        var now = leaves.FindIndex(t => t.Item == _pointer);
        SetPointer(leaves[now < 0 ? 0 : (now + steps + leaves.Count) % leaves.Count].Item);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(TreemapItem? item)
    {
        if (_pointer == item) return;
        _pointer = item;
        InvalidateVisual();
    }
}
