using System.Runtime.CompilerServices;
using System.Windows;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// Routes wires at right angles on a 10-unit lattice. Routes go around devices, prefer few bends and crossings, keep a
/// little clear of devices and their names, and avoid running on top of other wires, so two wires are never drawn as one
/// unless there is no room. Wires moved by hand go first. Later passes give each wire that meets another a new
/// route now that all of them are known.
/// </summary>
internal static class WireRouter
{
    public const double Cell = 10;

    private const int StepCost = 1, BendCost = 8, CrossCost = 15, TouchCost = 30, ShareCost = 60, NearCost = 2, NameCost = 10;
    private const int Passes = 3; // more than three change nothing in the panels tried
    private const int MaxCells = 400_000;

    // Right, down, left, up.
    private static readonly (int X, int Y)[] Directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    // Routing a full panel takes a moment, and both the drawing and the checks need the result.
    private static readonly ConditionalWeakTable<DiagramState, Routing> Known = new();
    // For a state that is not routed yet: the routing it was edited from.
    private static readonly ConditionalWeakTable<DiagramState, Routing> Earlier = new();

    /// <summary>The routes of a state, worked out once.</summary>
    public static Dictionary<string, Point[]> RoutesOf(DiagramState state) => RoutingOf(state).Routes;

    /// <summary>How many wires of a state needed a search, rather than keeping their route from before the edit.</summary>
    internal static int SearchedIn(DiagramState state) => RoutingOf(state).Searched;

    private static Routing RoutingOf(DiagramState state) => Known.GetValue(state, s =>
    {
        var routing = RouteAll(s, null, Earlier.TryGetValue(s, out var earlier) ? earlier : null);
        Earlier.Remove(s);
        return routing;
    });

    /// <summary>
    /// Carries routes over an edit. One that moves nothing, such as a new tag or color, keeps them all. After any other, the
    /// wires the edit cannot have affected keep theirs. The result is always the same as routing the new state from scratch.
    /// </summary>
    public static void ReuseRoutes(DiagramState from, DiagramState to)
    {
        if (!Known.TryGetValue(from, out var routing))
        {
            // Several edits before the next drawing: the last one still starts from what was drawn.
            if (Earlier.TryGetValue(from, out var earlier)) Earlier.AddOrUpdate(to, earlier);
            return;
        }
        if (SameGeometry(from, to)) Known.AddOrUpdate(to, routing);
        else Earlier.AddOrUpdate(to, routing);
    }

    private static bool SameGeometry(DiagramState a, DiagramState b) =>
        a.Devices.Select(d => (d.Id, d.Definition, d.Position, d.Rotation)).SequenceEqual(b.Devices.Select(d => (d.Id, d.Definition, d.Position, d.Rotation)))
        && a.Wires.Select(w => (w.Id, w.From, w.To, w.Path)).SequenceEqual(b.Wires.Select(w => (w.Id, w.From, w.To, w.Path)));

    /// <summary>Routes the wires, in order. Routes given in <paramref name="keep"/> are reused as they are.</summary>
    public static Dictionary<string, Point[]> Route(DiagramState state, IReadOnlyDictionary<string, Point[]>? keep = null) =>
        RouteAll(state, keep, null).Routes;

    private static Routing RouteAll(DiagramState state, IReadOnlyDictionary<string, Point[]>? keep, Routing? earlier)
    {
        var passes = new List<Dictionary<string, Traced>> { new() };
        var first = passes[0];
        var searched = new HashSet<string>();
        var devices = state.Devices.ToDictionary(d => d.Id);
        var obstacles = new Obstacles(state.Devices);
        var used = new Occupancy();

        // Keep other wires off the first cell outside a connected terminal, where they would look connected to it.
        foreach (var end in state.Wires.SelectMany(w => new[] { w.From, w.To }).Distinct())
        {
            var (_, exit, _) = Leave(devices, end);
            used.Exits.Add(exit);
        }
        var routes = new Dictionary<string, Point[]>();
        if (keep is not null)
            foreach (var wire in state.Wires)
                if (keep.TryGetValue(wire.Id, out var route)) used.Occupy(routes[wire.Id] = route);
        var changes = earlier is null ? null : ChangesSince(earlier, state, used.Exits);
        var order = InOrder(state).Where(w => !routes.ContainsKey(w.Id)).ToList();
        foreach (var wire in order)
        {
            var before = Before(wire, 0);
            var traced = Update(wire, before, () => Trace(wire));
            used.Occupy((first[wire.Id] = traced).Route);
        }
        // A preview while dragging has to be quick.
        if (keep is not null)
        {
            foreach (var (id, traced) in first) routes[id] = traced.Route;
            return new Routing(routes, passes, used.Exits, state, searched.Count);
        }

        for (var pass = 1; pass < Passes; pass++)
        {
            var last = passes[pass - 1];
            passes.Add([]);
            foreach (var wire in order)
            {
                var now = last[wire.Id];
                used.Vacate(now.Route);
                var traced = Update(wire, Before(wire, pass), () =>
                {
                    // With more wires around, a route that meets none of them is still the best one.
                    if (!used.Meets(now.Route)) return now;
                    var again = Trace(wire);
                    return again with { Seen = again.Seen.And(now.Seen) };
                });
                used.Occupy((passes[pass][wire.Id] = traced).Route);
            }
        }
        foreach (var (id, traced) in passes[^1]) routes[id] = traced.Route;
        return new Routing(routes, passes, used.Exits, state, searched.Count);

        Traced Trace(DiagramWire wire)
        {
            searched.Add(wire.Id);
            var (from, to) = (Leave(devices, wire.From), Leave(devices, wire.To));
            var seen = Area.None;
            var route = RouteVia(from, to, wire.Path, obstacles, used, ref seen);
            return new Traced(from, to, wire.Path, seen, route);
        }

        Traced? Before(DiagramWire wire, int pass) =>
            changes is not null && earlier!.Passes[pass].TryGetValue(wire.Id, out var before) && (before.Path is null) == (wire.Path is null) ? before : null;

        Traced Update(DiagramWire wire, Traced? before, Func<Traced> trace)
        {
            if (before is not null && before.Path == wire.Path && before.From == Leave(devices, wire.From) && before.To == Leave(devices, wire.To)
                && !changes!.Exists(before.Seen.Overlaps)) return before;
            var traced = trace();
            // From here on, the later wires find other lines in their way than they did before.
            if (changes is null || (before is not null && before.Route.AsSpan().SequenceEqual(traced.Route))) return traced;
            if (before is not null) AddLines(changes, before.Route);
            AddLines(changes, traced.Route);
            return traced;
        }
    }

    // Wires that were moved by hand first: the others make way for them.
    private static IEnumerable<DiagramWire> InOrder(DiagramState state) => state.Wires.Where(w => w.Path is not null).Concat(state.Wires.Where(w => w.Path is null));

    // ---- What an edit can have affected ----
    // A search depends only on the cells it looked at. If none of those changed, it would find the same route again.

    private sealed record Routing(Dictionary<string, Point[]> Routes, List<Dictionary<string, Traced>> Passes,
        HashSet<(int X, int Y)> Exits, DiagramState State, int Searched);

    /// <param name="Seen">Covers every cell the search looked at.</param>
    private sealed record Traced((Point Terminal, (int X, int Y) Exit, int Direction) From,
        (Point Terminal, (int X, int Y) Exit, int Direction) To, WirePath? Path, Area Seen, Point[] Route);

    /// <summary>A block of cells, edges included.</summary>
    private readonly record struct Area(int Left, int Top, int Right, int Bottom)
    {
        public static Area None => new(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        public bool Overlaps(Area other) => Left <= other.Right && other.Left <= Right && Top <= other.Bottom && other.Top <= Bottom;
        public Area And(Area other) =>
            new(Math.Min(Left, other.Left), Math.Min(Top, other.Top), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
        public Area With(int x, int y, int around) =>
            new(Math.Min(Left, x - around), Math.Min(Top, y - around), Math.Max(Right, x + around), Math.Max(Bottom, y + around));
    }

    /// <summary>The areas that differ before any wire is routed. Null when the wires are in another order, so that nothing can be kept.</summary>
    private static List<Area>? ChangesSince(Routing earlier, DiagramState state, HashSet<(int X, int Y)> exits)
    {
        // A wire that was moved by hand, or no longer is, has another turn. It counts as one removed and one added.
        var wires = state.Wires.Select(w => (w.Id, w.Path is null)).ToHashSet();
        var had = earlier.State.Wires.Select(w => (w.Id, w.Path is null)).ToHashSet();
        if (!InOrder(earlier.State).Select(w => (w.Id, w.Path is null)).Where(wires.Contains)
            .SequenceEqual(InOrder(state).Select(w => (w.Id, w.Path is null)).Where(had.Contains))) return null;

        var changes = new List<Area>();
        var before = earlier.State.Devices.ToDictionary(d => d.Id);
        foreach (var device in state.Devices)
        {
            if (before.Remove(device.Id, out var old))
            {
                if (old.Bounds == device.Bounds && old.Rotation == device.Rotation && old.Definition == device.Definition) continue;
                AddDevice(old);
            }
            AddDevice(device);
        }
        foreach (var old in before.Values) AddDevice(old);
        foreach (var (x, y) in exits.Except(earlier.Exits).Concat(earlier.Exits.Except(exits))) changes.Add(new(x, y, x, y));
        foreach (var wire in earlier.State.Wires.Where(w => !wires.Contains((w.Id, w.Path is null))))
            foreach (var pass in earlier.Passes) AddLines(changes, pass[wire.Id].Route);
        return changes;

        void AddDevice(DiagramDevice d)
        {
            Add(Rect.Inflate(d.Bounds, Cell, Cell));
            if (Obstacles.NameOf(d) is { IsEmpty: false } name) Add(name);
        }
        void Add(Rect r) => changes.Add(new((int)Math.Floor(r.Left / Cell), (int)Math.Floor(r.Top / Cell),
            (int)Math.Ceiling(r.Right / Cell), (int)Math.Ceiling(r.Bottom / Cell)));
    }

    private static void AddLines(List<Area> changes, Point[] route)
    {
        for (var i = 1; i < route.Length; i++)
        {
            var (a, b) = (ToCell(route[i - 1]), ToCell(route[i]));
            changes.Add(Area.None.With(a.X, a.Y, 0).With(b.X, b.Y, 0));
        }
    }

    /// <summary>A route from a terminal to a free point, for the wire being drawn.</summary>
    public static Point[] Preview(DiagramState state, TerminalRef from, Point to)
    {
        var start = Leave(state.Devices.ToDictionary(d => d.Id), from);
        var seen = Area.None;
        return Route(start, (to, ToCell(to), -1), new Obstacles(state.Devices), new Occupancy(), ref seen);
    }

    private static (Point Terminal, (int X, int Y) Exit, int Direction) Leave(Dictionary<string, DiagramDevice> devices, TerminalRef end)
    {
        var device = devices[end.DeviceId];
        var terminal = device.Definition.FindTerminal(end.TerminalId)!;
        var point = device.PositionOf(terminal);
        var direction = device.SideOf(terminal) switch
        {
            TerminalSide.Right => 0, TerminalSide.Bottom => 1, TerminalSide.Left => 2, _ => 3,
        };
        var (dx, dy) = Directions[direction];
        // One whole cell clear of the device, also when the device is not on the lattice.
        var exit = ToCell(point);
        while ((exit.X * Cell - point.X) * dx + (exit.Y * Cell - point.Y) * dy < Cell) exit = (exit.X + dx, exit.Y + dy);
        return (point, exit, direction);
    }

    private static (int X, int Y) ToCell(Point p) => ((int)Math.Round(p.X / Cell), (int)Math.Round(p.Y / Cell));

    // Through the places the wire was moved to. Those that are under a device now are left out.
    private static Point[] RouteVia((Point Terminal, (int X, int Y) Exit, int Direction) from,
        (Point Terminal, (int X, int Y) Exit, int Direction) to, WirePath? path, Obstacles devices, Occupancy used, ref Area seen)
    {
        if (path is null) return Route(from, to, devices, used, ref seen);
        var points = new List<Point>();
        var start = from;
        foreach (var cell in path.Points.Select(ToCell))
        {
            seen = seen.With(cell.X, cell.Y, 1);
            var place = new Point(cell.X * Cell, cell.Y * Cell);
            if (devices.Bounds.Any(d => d.Contains(place)) || (points.Count > 0 && points[^1] == place)) continue;
            // Straight on where the user put it, also across other wires.
            if (points.Count > 0 && (points[^1].X == place.X || points[^1].Y == place.Y)
                && !devices.Bounds.Any(d => d.IntersectsWith(new Rect(points[^1], place))))
            {
                var last = ToCell(points[^1]);
                seen = seen.With(last.X, last.Y, 1);
                points.Add(place);
            }
            else points.AddRange(Route(start, (place, cell, -1), devices, used, ref seen));
            var step = points[^1] - points[^2];
            start = (place, cell, Math.Abs(step.X) > Math.Abs(step.Y) ? step.X > 0 ? 0 : 2 : step.Y > 0 ? 1 : 3);
        }
        points.AddRange(Route(start, to, devices, used, ref seen));
        var route = Simplify(points).ToList();
        // Out and back along the same line, after a device came closer than the place the wire was moved to.
        for (var i = 1; i < route.Count - 1; i++)
        {
            var (a, b, c) = (route[i - 1], route[i], route[i + 1]);
            if (!((a.X == b.X && b.X == c.X) || (a.Y == b.Y && b.Y == c.Y))) continue;
            route.RemoveAt(i);
            route = [.. Simplify(route)];
            i = 0;
        }
        return [.. route];
    }

    /// <summary>
    /// The path of a wire after one of its lines, from <paramref name="part"/> to the next corner, is moved sideways.
    /// Null when that line is too short to move.
    /// </summary>
    public static WirePath? MovePart(DiagramWire wire, Point[] route, int part, double offset)
    {
        var (a, b) = (route[part], route[part + 1]);
        var along = b - a;
        along.Normalize();
        // At a terminal the wire first leaves straight.
        var (start, end) = (part == 0 ? a + along * 2 * Cell : a, part == route.Length - 2 ? b - along * 2 * Cell : b);
        if ((end - start) * along < Cell) return null;
        var side = Math.Abs(along.X) > 0.5 ? new Vector(0, offset) : new Vector(offset, 0);
        double from = Along(a)!.Value, to = Along(b)!.Value;
        var kept = (wire.Path?.Points ?? []).Select(p => (Point: OnLattice(p), At: Along(OnLattice(p)))).ToList();
        return new WirePath([.. kept.Where(p => p.At < from).Select(p => p.Point), OnLattice(start + side), OnLattice(end + side),
            .. kept.Where(p => p.At > to).Select(p => p.Point)]);

        static Point OnLattice(Point p) => new(ToCell(p).X * Cell, ToCell(p).Y * Cell);
        double? Along(Point p)
        {
            var length = 0.0;
            for (var i = 1; i < route.Length; i++)
            {
                if (Rect.Inflate(new Rect(route[i - 1], route[i]), 0.01, 0.01).Contains(p)) return length + (p - route[i - 1]).Length;
                length += (route[i] - route[i - 1]).Length;
            }
            return null;
        }
    }

    private static Point[] Route((Point Terminal, (int X, int Y) Exit, int Direction) from,
        (Point Terminal, (int X, int Y) Exit, int Direction) to, Obstacles devices, Occupancy used, ref Area seen)
    {
        var cells = Search(from, to, devices, used, margin: 12, ref seen) ?? Search(from, to, devices, used, margin: 60, ref seen)
            ?? [from.Exit, (to.Exit.X, from.Exit.Y), to.Exit];
        var points = new List<Point> { from.Terminal };
        AddCorner(points, from);
        points.AddRange(cells.Select(c => new Point(c.X * Cell, c.Y * Cell)));
        var tail = new List<Point> { to.Terminal };
        if (to.Direction >= 0) AddCorner(tail, to);
        else tail.Add(new Point(to.Exit.X * Cell, to.Terminal.Y));
        tail.Reverse();
        points.AddRange(tail);
        return Simplify(points);
    }

    // For a terminal between lattice lines: straight out first, then across to the lattice.
    private static void AddCorner(List<Point> points, (Point Terminal, (int X, int Y) Exit, int Direction) end) =>
        points.Add(end.Direction is 0 or 2
            ? new Point(end.Exit.X * Cell, end.Terminal.Y)
            : new Point(end.Terminal.X, end.Exit.Y * Cell));

    internal static Point[] Simplify(IReadOnlyList<Point> points)
    {
        var result = new List<Point>();
        foreach (var point in points)
        {
            if (result.Count > 0 && result[^1] == point) continue;
            if (result.Count > 1 && ((result[^2].X == result[^1].X && result[^1].X == point.X && Between(result[^2].Y, result[^1].Y, point.Y))
                || (result[^2].Y == result[^1].Y && result[^1].Y == point.Y && Between(result[^2].X, result[^1].X, point.X))))
                result.RemoveAt(result.Count - 1);
            result.Add(point);
        }
        return [.. result];
        static bool Between(double a, double b, double c) => (b - a) * (c - b) >= 0;
    }

    // A* over (cell, direction of arrival).
    private static List<(int X, int Y)>? Search((Point Terminal, (int X, int Y) Exit, int Direction) from,
        (Point Terminal, (int X, int Y) Exit, int Direction) to, Obstacles devices, Occupancy used, int margin, ref Area seen)
    {
        int left = Math.Min(from.Exit.X, to.Exit.X) - margin, top = Math.Min(from.Exit.Y, to.Exit.Y) - margin;
        var width = Math.Max(from.Exit.X, to.Exit.X) + margin - left + 1;
        var height = Math.Max(from.Exit.Y, to.Exit.Y) + margin - top + 1;
        if ((long)width * height > MaxCells) return null;

        var blocked = new bool[width * height];
        var extra = new byte[width * height];
        foreach (var device in devices.Bounds)
        {
            Mark(Rect.Inflate(device, Cell, Cell), NearCost);
            int x1 = Math.Max(0, (int)Math.Ceiling(device.Left / Cell) - left), x2 = Math.Min(width - 1, (int)Math.Floor(device.Right / Cell) - left);
            int y1 = Math.Max(0, (int)Math.Ceiling(device.Top / Cell) - top), y2 = Math.Min(height - 1, (int)Math.Floor(device.Bottom / Cell) - top);
            for (var y = y1; y <= y2; y++)
                for (var x = x1; x <= x2; x++) blocked[y * width + x] = true;
        }

        foreach (var name in devices.Names) Mark(name, NameCost);

        void Mark(Rect r, byte cost)
        {
            int x1 = Math.Max(0, (int)Math.Ceiling(r.Left / Cell) - left), x2 = Math.Min(width - 1, (int)Math.Floor(r.Right / Cell) - left);
            int y1 = Math.Max(0, (int)Math.Ceiling(r.Top / Cell) - top), y2 = Math.Min(height - 1, (int)Math.Floor(r.Bottom / Cell) - top);
            for (var y = y1; y <= y2; y++)
                for (var x = x1; x <= x2; x++) extra[y * width + x] = Math.Max(extra[y * width + x], cost);
        }

        int Index((int X, int Y) c) => (c.Y - top) * width + c.X - left;
        int start = Index(from.Exit), goal = Index(to.Exit);
        blocked[start] = blocked[goal] = false;

        var cost = new int[width * height * 4];
        Array.Fill(cost, int.MaxValue);
        var previous = new int[cost.Length];
        var queue = new PriorityQueue<int, int>();
        void Visit(int state, int total, int parent)
        {
            if (total >= cost[state]) return;
            cost[state] = total;
            previous[state] = parent;
            var cell = state / 4;
            queue.Enqueue(state, total + Math.Abs(cell % width - (to.Exit.X - left)) + Math.Abs(cell / width - (to.Exit.Y - top)));
        }
        Visit(start * 4 + from.Direction, 0, -1);

        var end = -1;
        var done = new bool[cost.Length];
        while (queue.TryDequeue(out var state, out _))
        {
            if (done[state]) continue;
            done[state] = true;
            var cell = state / 4;
            var direction = state % 4;
            seen = seen.With(cell % width + left, cell / width + top, 1); // with the neighbours looked at below
            if (cell == goal)
            {
                end = state;
                break;
            }
            for (var d = 0; d < 4; d++)
            {
                if (d == (direction ^ 2)) continue; // no U-turns
                int x = cell % width + Directions[d].X, y = cell / width + Directions[d].Y;
                if (x < 0 || y < 0 || x >= width || y >= height || blocked[y * width + x]) continue;
                var next = (X: x + left, Y: y + top);
                var total = cost[state] + StepCost + extra[y * width + x] + (d == direction ? 0 : BendCost);
                if (used.HasEdge((cell % width + left, cell / width + top), d)) total += ShareCost;
                var nextCell = y * width + x;
                if (nextCell != goal)
                {
                    if (used.Exits.Contains(next)) total += TouchCost;
                    if (used.HasBend(next)) total += TouchCost;
                    else if (used.HasCell(next)) total += CrossCost;
                }
                // The far terminal is entered against its own direction.
                else if (to.Direction >= 0 && d != (to.Direction ^ 2)) total += d == to.Direction ? 4 * BendCost : BendCost;
                // Turning on another wire's line looks like a joint.
                if (d != direction && cell != start && used.HasCell((cell % width + left, cell / width + top))) total += TouchCost;
                Visit(nextCell * 4 + d, total, state);
            }
        }
        if (end < 0) return null;

        var path = new List<(int X, int Y)>();
        for (var state = end; state >= 0; state = previous[state]) path.Add((state / 4 % width + left, state / 4 / width + top));
        path.Reverse();
        return path;
    }

    /// <summary>What routes go around, and the names beside it that they rather do not cross.</summary>
    private sealed class Obstacles(IEnumerable<DiagramDevice> devices)
    {
        public Rect[] Bounds { get; } = [.. devices.Select(d => d.Bounds)];
        public Rect[] Names { get; } = [.. devices.Select(NameOf).Where(r => !r.IsEmpty)];

        // Of a fixed size: a new tag does not move any wire. A box has its name inside.
        public static Rect NameOf(DiagramDevice d) => d.Definition.Symbol is null ? Rect.Empty
            : d.Definition.Terminals.Any(t => d.SideOf(t) == TerminalSide.Left) ? new Rect(d.Position.X, d.Position.Y - 17, 40, 16)
            : new Rect(d.Position.X - 38, d.Position.Y + d.Size.Height / 2 - 10, 36, 22);
    }

    // Counted, so that one route can be taken out again.
    private sealed class Occupancy
    {
        private readonly Dictionary<(int X, int Y, bool Vertical), int> _edges = [];
        private readonly Dictionary<(int X, int Y), int> _cells = [], _bends = [];

        public HashSet<(int X, int Y)> Exits { get; } = [];
        public bool HasCell((int X, int Y) cell) => _cells.ContainsKey(cell);
        public bool HasBend((int X, int Y) cell) => _bends.ContainsKey(cell);
        public bool HasEdge((int X, int Y) from, int direction) => _edges.ContainsKey(Edge(from, direction));

        public void Occupy(Point[] route) => Add(route, 1);
        public void Vacate(Point[] route) => Add(route, -1);

        /// <summary>Whether a route has a cell in common with any that is in here.</summary>
        public bool Meets(Point[] route) => Enumerable.Range(1, route.Length - 1).Any(i => CellsOf(route[i - 1], route[i]).Any(c => HasCell(c.Cell)));

        private void Add(Point[] route, int count)
        {
            for (var i = 1; i < route.Length; i++)
            {
                if (i < route.Length - 1) Count(_bends, ToCell(route[i]), count);
                foreach (var (cell, direction, isLast) in CellsOf(route[i - 1], route[i]))
                {
                    Count(_cells, cell, count);
                    if (!isLast) Count(_edges, Edge(cell, direction), count);
                }
            }
        }

        private static IEnumerable<((int X, int Y) Cell, int Direction, bool IsLast)> CellsOf(Point from, Point to)
        {
            var (a, b) = (ToCell(from), ToCell(to));
            var direction = b.X > a.X ? 0 : b.Y > a.Y ? 1 : b.X < a.X ? 2 : 3;
            for (var cell = a; ; cell = (cell.X + Directions[direction].X, cell.Y + Directions[direction].Y))
            {
                var isLast = direction is 0 or 2 ? cell.X == b.X : cell.Y == b.Y;
                yield return (cell, direction, isLast);
                if (isLast) break;
            }
        }

        private static void Count<T>(Dictionary<T, int> counts, T key, int by) where T : notnull
        {
            var count = counts.GetValueOrDefault(key) + by;
            if (count == 0) counts.Remove(key);
            else counts[key] = count;
        }

        // Named by its upper or left end, so both ways along it are the same edge.
        private static (int, int, bool) Edge((int X, int Y) from, int direction) => direction switch
        {
            0 => (from.X, from.Y, false),
            1 => (from.X, from.Y, true),
            2 => (from.X - 1, from.Y, false),
            _ => (from.X, from.Y - 1, true),
        };
    }
}
