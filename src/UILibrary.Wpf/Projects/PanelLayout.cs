using System.Collections.Immutable;
using System.Windows;

namespace UILibrary.Wpf.Projects;

/// <summary>A component on the mounting plate, in millimeters from the plate's top-left corner.</summary>
/// <param name="Key">The <see cref="Component.Key"/>.</param>
public sealed record LayoutItem(string Key, double X, double Y, double Width, double Height)
{
    /// <summary>Free space the maker asks for.</summary>
    public double ClearAbove { get; init; }
    public double ClearBelow { get; init; }
    public bool OnRail { get; init; } = true;
    /// <summary>Where the size comes from. Null when it is only a guess to start from.</summary>
    public string? SizeSource { get; init; }
    /// <summary>True while the size, or a part of it, has no source.</summary>
    public bool IsGuess => SizeSource is null || SizeSource.EndsWith(PhysicalData.NotStated);
    /// <summary>The enclosure size of a drive, such as "B3".</summary>
    public string? Variant { get; init; }

    public Rect Bounds => new(X, Y, Width, Height);
    public Rect Clearance => new(X, Y - ClearAbove, Width, Height + ClearAbove + ClearBelow);
}

/// <summary>What the plate says on an item.</summary>
public sealed record LayoutLabel(string Tag, string Name);

public enum FixtureKind { Rail, Duct }

/// <summary>A DIN rail or a wire duct.</summary>
public sealed record Fixture(string Id, FixtureKind Kind, double X, double Y, double Width, double Height)
{
    public const double RailHeight = 35;
    public Rect Bounds => new(X, Y, Width, Height);
}

public sealed record LayoutState(double PlateWidth, double PlateHeight, ImmutableList<LayoutItem> Items, ImmutableList<Fixture> Fixtures)
{
    public static LayoutState Empty { get; } = new(700, 900, [], []);
    /// <summary>Added to each estimated wire length for ends and slack, in millimeters.</summary>
    public double WireAllowance { get; init; } = 300;
    public Rect Plate => new(0, 0, PlateWidth, PlateHeight);
    public LayoutItem? Find(string key) => Items.Find(i => i.Key == key);
}

/// <summary>The mounting plate, with its own undo. Every call is one step.</summary>
public sealed class PanelLayout
{
    public const double Grid = 5, SnapDistance = 25;

    private readonly Stack<LayoutState> _undo = new(), _redo = new();

    public LayoutState State { get; private set; } = LayoutState.Empty;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public event EventHandler? Changed;

    public void Commit(LayoutState next)
    {
        if (next == State || (next with { Items = State.Items, Fixtures = State.Fixtures } == State
            && next.Items.SequenceEqual(State.Items) && next.Fixtures.SequenceEqual(State.Fixtures))) return;
        _undo.Push(State);
        _redo.Clear();
        Set(next);
    }

    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);

    private void Step(Stack<LayoutState> from, Stack<LayoutState> to)
    {
        if (!from.TryPop(out var state)) return;
        to.Push(State);
        Set(state);
    }

    private void Set(LayoutState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Takes the layout from a file. It is no step to undo.</summary>
    public void Restore(LayoutState state) => State = state;

    /// <summary>Follows components to new keys, also in the steps that can be undone.</summary>
    internal void Rekey(IReadOnlyDictionary<string, string> keys)
    {
        LayoutState Next(LayoutState s) => s with { Items = s.Items.ConvertAll(i => keys.TryGetValue(i.Key, out var key) ? i with { Key = key } : i) };
        foreach (var steps in new[] { _undo, _redo })
        {
            var kept = steps.Reverse().Select(Next).ToList();
            steps.Clear();
            foreach (var step in kept) steps.Push(step);
        }
        State = Next(State);
    }

    public void Update(string key, Func<LayoutItem, LayoutItem> change) =>
        Commit(State with { Items = State.Items.ConvertAll(i => i.Key == key ? change(i) : i) });

    public void Remove(string id) => Commit(State with
    {
        Items = State.Items.RemoveAll(i => i.Key == id), Fixtures = State.Fixtures.RemoveAll(f => f.Id == id),
    });

    public Fixture AddFixture(FixtureKind kind)
    {
        var n = State.Fixtures.Count + 1;
        while (State.Fixtures.Any(f => f.Id == "f" + n)) n++;
        var height = kind == FixtureKind.Rail ? Fixture.RailHeight : 40;
        var bottom = State.Fixtures.Select(f => f.Bounds.Bottom).DefaultIfEmpty(20).Max();
        var fixture = new Fixture("f" + n, kind, 20, Math.Clamp(bottom + 40, 0, Math.Max(0, State.PlateHeight - height)), Math.Max(50, State.PlateWidth - 40), height);
        Commit(State with { Fixtures = State.Fixtures.Add(fixture) });
        return fixture;
    }

    /// <summary>Where an item lands: on the grid, inside the plate, and centered on a rail that is near.</summary>
    public static Point Snap(LayoutState state, LayoutItem item, Point position)
    {
        double Grid5(double v) => Math.Round(v / Grid) * Grid;
        double x = Grid5(position.X), y = Grid5(position.Y), middle = position.Y + item.Height / 2;
        if (item.OnRail && state.Fixtures.Where(f => f.Kind == FixtureKind.Rail && f.X < position.X + item.Width && f.Bounds.Right > position.X)
            .MinBy(f => Math.Abs(f.Y + f.Height / 2 - middle)) is { } rail && Math.Abs(rail.Y + rail.Height / 2 - middle) <= SnapDistance)
            y = rail.Y + rail.Height / 2 - item.Height / 2;
        return new Point(Math.Clamp(x, 0, Math.Max(0, state.PlateWidth - item.Width)), Math.Clamp(y, 0, Math.Max(0, state.PlateHeight - item.Height)));
    }

    /// <summary>Places an item at the first free spot, on a rail when it needs one.</summary>
    public static LayoutState Place(LayoutState state, LayoutItem item)
    {
        var rows = item.OnRail
            ? state.Fixtures.Where(f => f.Kind == FixtureKind.Rail).Select(r => (r.X, Y: r.Y + r.Height / 2 - item.Height / 2, Right: r.Bounds.Right)).ToList()
            : [];
        if (rows.Count == 0)
            for (var y = Math.Max(20, item.ClearAbove); y + item.Height <= state.PlateHeight; y += 20) rows.Add((20, y, state.PlateWidth - 20));
        foreach (var row in rows)
            for (var x = row.X; x + item.Width <= row.Right; x += Grid)
            {
                var placed = item with { X = x, Y = row.Y };
                if (!state.Items.Any(i => Collides(placed, i))
                    && !state.Fixtures.Any(f => f.Kind == FixtureKind.Duct && Overlap(f.Bounds, placed.Bounds))) return state with { Items = state.Items.Add(placed) };
            }
        // No room: the checks will say so.
        return state with { Items = state.Items.Add(item with { X = 0, Y = 0 }) };
    }

    /// <summary>
    /// A first arrangement: what is screwed to the plate at the top with its cooling space, then rails with a duct above
    /// each. The plate grows in height when it has to, never in width.
    /// </summary>
    public static LayoutState Arrange(LayoutState state, IEnumerable<LayoutItem> items)
    {
        const double edge = 20, duct = 40, gap = 25;
        var all = items.ToList();
        var placed = ImmutableList.CreateBuilder<LayoutItem>();
        var fixtures = ImmutableList.CreateBuilder<Fixture>();
        double right = state.PlateWidth - edge, y = edge;

        foreach (var row in Rows(all.Where(i => !i.OnRail), right - edge, 10))
        {
            var above = row.Max(i => i.ClearAbove);
            var x = edge;
            foreach (var item in row)
            {
                placed.Add(item with { X = x, Y = y + above });
                x += item.Width + 10;
            }
            y += above + row.Max(i => i.Height + i.ClearBelow);
        }
        foreach (var row in Rows(all.Where(i => i.OnRail), right - edge, 0))
        {
            var height = row.Max(i => i.Height);
            fixtures.Add(new Fixture("f" + (fixtures.Count + 1), FixtureKind.Duct, edge, y, right - edge, duct));
            var middle = y + duct + gap + height / 2;
            fixtures.Add(new Fixture("f" + (fixtures.Count + 1), FixtureKind.Rail, edge, middle - Fixture.RailHeight / 2, right - edge, Fixture.RailHeight));
            var x = edge;
            foreach (var item in row)
            {
                placed.Add(item with { X = x, Y = middle - item.Height / 2 });
                x += item.Width;
            }
            y = middle + height / 2 + gap;
        }
        if (fixtures.Count > 0) fixtures.Add(new Fixture("f" + (fixtures.Count + 1), FixtureKind.Duct, edge, y, right - edge, duct));
        var bottom = Math.Ceiling((y + duct + edge) / 50) * 50;
        return state with { Items = placed.ToImmutable(), Fixtures = fixtures.ToImmutable(), PlateHeight = Math.Max(state.PlateHeight, bottom) };
    }

    private static List<List<LayoutItem>> Rows(IEnumerable<LayoutItem> items, double width, double gap)
    {
        var rows = new List<List<LayoutItem>>();
        var used = 0.0;
        foreach (var item in items)
        {
            if (rows.Count == 0 || used + item.Width > width) (used, _) = (0, Add(rows));
            rows[^1].Add(item);
            used += item.Width + gap;
        }
        return rows;

        static int Add(List<List<LayoutItem>> list) { list.Add([]); return 0; }
    }

    public static bool Inside(LayoutState state, LayoutItem item) =>
        item.X >= -0.01 && item.Y >= -0.01 && item.Bounds.Right <= state.PlateWidth + 0.01 && item.Bounds.Bottom <= state.PlateHeight + 0.01;

    /// <summary>True when one item is in the other or in its free space.</summary>
    public static bool Collides(LayoutItem a, LayoutItem b) => Overlap(a.Clearance, b.Bounds) || Overlap(a.Bounds, b.Clearance);

    /// <summary>Touching edges do not overlap.</summary>
    public static bool Overlap(Rect a, Rect b)
    {
        var shared = Rect.Intersect(a, b);
        return !shared.IsEmpty && shared.Width > 0.01 && shared.Height > 0.01;
    }
}
