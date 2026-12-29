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

/// <summary>A DIN rail or a wire duct. It is vertical when it is higher than wide; a rail never is.</summary>
public sealed record Fixture(string Id, FixtureKind Kind, double X, double Y, double Width, double Height)
{
    public const double RailHeight = 35;
    public Rect Bounds => new(X, Y, Width, Height);
    public bool IsVertical => Kind == FixtureKind.Duct && Height > Width;
    public double Length => IsVertical ? Height : Width;
    /// <summary>Across its length.</summary>
    public double Breadth => IsVertical ? Width : Height;
    /// <summary>The shortest it can be made by <see cref="PanelLayout.Resize"/>.</summary>
    public double LeastLength => Math.Max(50, Breadth + PanelLayout.Grid);
    /// <summary>For the parts list.</summary>
    public string? Manufacturer { get; init; }
    public string? PartNumber { get; init; }
    /// <summary>What the parts list says, such as "DIN rail, 35 mm wide, 660 mm long".</summary>
    public string Description => FormattableString.Invariant($"{(Kind == FixtureKind.Rail ? "DIN rail" : "Wire duct")}, {Breadth:0.#} mm wide, {Length:0.#} mm long");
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

    /// <summary>Takes the layout from a file. It is no step to undo, and the steps before it stay: see <see cref="ClearHistory"/>.</summary>
    public void Restore(LayoutState state) => Set(state);

    /// <summary>Forgets the steps to undo and redo, such as after loading another layout.</summary>
    public void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
    }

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

    /// <summary>Adds a rail or duct below the others, or a vertical duct at the left edge, or beside those that are there.</summary>
    public Fixture AddFixture(FixtureKind kind, bool isVertical = false)
    {
        if (isVertical && kind != FixtureKind.Duct) throw new ArgumentException("Only a duct can be vertical.", nameof(isVertical));
        var n = State.Fixtures.Count + 1;
        while (State.Fixtures.Any(f => f.Id == "f" + n)) n++;
        var height = kind == FixtureKind.Rail ? Fixture.RailHeight : 40;
        var bottom = State.Fixtures.Select(f => f.Bounds.Bottom).DefaultIfEmpty(20).Max();
        var fixture = new Fixture("f" + n, kind, 20, Math.Clamp(bottom + 40, 0, Math.Max(0, State.PlateHeight - height)), Math.Max(50, State.PlateWidth - 40), height);
        fixture = LikeOthers(State, fixture);
        if (isVertical)
        {
            var x = 0.0;
            while (x + height <= State.PlateWidth && State.Fixtures.Find(f => f.IsVertical && f.X < x + height && f.Bounds.Right > x) is { } other) x = other.Bounds.Right;
            fixture = fixture with { X = Math.Clamp(x, 0, Math.Max(0, State.PlateWidth - height)), Y = 0, Width = height, Height = Math.Max(fixture.LeastLength, State.PlateHeight) };
        }
        Commit(State with { Fixtures = State.Fixtures.Add(fixture) });
        return fixture;
    }

    // A panel mostly has one make of rail and one of duct.
    private static Fixture LikeOthers(LayoutState state, Fixture fixture) => state.Fixtures.FindLast(f => f.Kind == fixture.Kind && f.Breadth == fixture.Breadth && (f.Manufacturer ?? f.PartNumber) is not null) is { } other
        ? fixture with { Manufacturer = other.Manufacturer, PartNumber = other.PartNumber } : fixture;

    /// <summary>Moves one end of a rail or duct to a place along its length: x, or y of a vertical one. It keeps to the grid, the plate and <see cref="Fixture.LeastLength"/>.</summary>
    /// <param name="fixture">The rail or duct as it is.</param>
    /// <param name="atStart">The left or top end.</param>
    /// <param name="to">In millimeters from the edge of the plate.</param>
    public static Fixture Resized(LayoutState state, Fixture fixture, bool atStart, double to)
    {
        var (start, end, size) = fixture.IsVertical ? (fixture.Y, fixture.Bounds.Bottom, state.PlateHeight) : (fixture.X, fixture.Bounds.Right, state.PlateWidth);
        to = Math.Clamp(Math.Round(to / Grid) * Grid, 0, size);
        if (atStart) start = Math.Min(to, end - fixture.LeastLength);
        else end = Math.Max(to, start + fixture.LeastLength);
        return fixture.IsVertical ? fixture with { Y = start, Height = end - start } : fixture with { X = start, Width = end - start };
    }

    /// <summary>Like <see cref="Resized"/>, as a step to undo.</summary>
    public void Resize(string id, bool atStart, double to)
    {
        if (State.Fixtures.Find(f => f.Id == id) is { } fixture) Commit(State with { Fixtures = State.Fixtures.Replace(fixture, Resized(State, fixture, atStart, to)) });
    }

    /// <summary>Makes a horizontal duct vertical, or the other way round, about its middle. It is shortened to fit the plate. A rail stays as it is.</summary>
    public void Turn(string id)
    {
        if (State.Fixtures.Find(f => f.Id == id) is not { Kind: FixtureKind.Duct } duct) return;
        var (width, height) = (duct.Height, duct.Width);
        if (duct.IsVertical) width = Math.Max(duct.LeastLength, Math.Min(width, State.PlateWidth));
        else height = Math.Max(duct.LeastLength, Math.Min(height, State.PlateHeight));
        double At(double middle, double size, double plate) => Math.Clamp(Math.Round((middle - size / 2) / Grid) * Grid, 0, Math.Max(0, plate - size));
        Commit(State with
        {
            Fixtures = State.Fixtures.Replace(duct, duct with
            {
                X = At(duct.X + duct.Width / 2, width, State.PlateWidth), Y = At(duct.Y + duct.Height / 2, height, State.PlateHeight), Width = width, Height = height,
            }),
        });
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
    /// <param name="labelOf">As for <see cref="UiPanelLayout.LabelOf"/>: an item without a label takes no room. Null counts them all.</param>
    public static LayoutState Place(LayoutState state, LayoutItem item, Func<string, LayoutLabel?>? labelOf = null)
    {
        var rows = item.OnRail
            ? state.Fixtures.Where(f => f.Kind == FixtureKind.Rail).Select(r => (r.X, Y: r.Y + r.Height / 2 - item.Height / 2, Right: r.Bounds.Right)).ToList()
            : [];
        if (rows.Count == 0)
            for (var y = Math.Max(20, item.ClearAbove); y + item.Height <= state.PlateHeight; y += 20) rows.Add((20, y, state.PlateWidth - 20));
        var others = labelOf is null ? state.Items : state.Items.FindAll(i => labelOf(i.Key) is not null);
        foreach (var row in rows)
            for (var x = row.X; x + item.Width <= row.Right; x += Grid)
            {
                var placed = item with { X = x, Y = row.Y };
                if (!others.Exists(i => Collides(placed, i))
                    && !state.Fixtures.Any(f => f.Kind == FixtureKind.Duct && Overlap(f.Bounds, placed.Bounds))) return state with { Items = state.Items.Add(placed) };
            }
        // No room: the checks will say so.
        return state with { Items = state.Items.Add(item with { X = 0, Y = 0 }) };
    }

    /// <summary>
    /// A first arrangement: what is screwed to the plate at the top with its cooling space, then rails with a duct above
    /// each. The plate grows in height when it has to, never in width. Vertical ducts near the left and right edge stay, and the rest goes between them.
    /// </summary>
    public static LayoutState Arrange(LayoutState state, IEnumerable<LayoutItem> items)
    {
        const double duct = 40, gap = 25;
        var sides = state.Fixtures.FindAll(f => f.IsVertical && (f.Bounds.Right <= state.PlateWidth / 4 || f.X >= state.PlateWidth * 3 / 4));
        var edge = sides.Where(f => f.X < state.PlateWidth / 2).Select(f => f.Bounds.Right).DefaultIfEmpty(20).Max();
        var all = items.ToList();
        var placed = ImmutableList.CreateBuilder<LayoutItem>();
        var fixtures = ImmutableList.CreateBuilder<Fixture>();
        double right = sides.Where(f => f.X > state.PlateWidth / 2).Select(f => f.X).DefaultIfEmpty(state.PlateWidth - 20).Min(), y = 20;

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
        var bottom = Math.Ceiling((y + duct + 20) / 50) * 50;
        for (var i = 0; i < fixtures.Count; i++) fixtures[i] = LikeOthers(state, fixtures[i]);
        var ids = fixtures.Select(f => f.Id).ToHashSet();
        foreach (var side in sides)
        {
            var n = fixtures.Count + 1;
            while (!ids.Add("f" + n)) n++;
            fixtures.Add(side with { Id = "f" + n });
        }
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
