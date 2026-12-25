using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Planning;

/// <summary>
/// Puts the steps of a flow chart in rows from top to bottom, each below the steps that lead to it, with few crossings. Lines run in the space
/// between the rows and through gaps kept free for them, so none goes behind a box. Ways back go up at the right.
/// </summary>
internal static class FlowLayout
{
    private const double Beside = 36, Track = 12, Stub = 14, ForText = 17;

    /// <summary>A step, or the place where a long line passes a row.</summary>
    private sealed class Spot(FlowStep? step, int row)
    {
        public FlowStep? Step { get; } = step;
        public int Row { get; } = row;
        public double Width = 8, Height, X;
        public FormattedText? Text, Detail;
        public List<Spot> Up { get; } = [];
        public List<Spot> Down { get; } = [];
        public Rect Place;
    }

    private sealed class Way(FlowStep from, FlowLink link, bool isBack)
    {
        public FlowStep From { get; } = from;
        public FlowLink Link { get; } = link;
        public bool IsBack { get; } = isBack;
        public List<Spot> Spots { get; } = []; // from the first to the last step, also for a way back
        public double Port, Lane;
        public List<Run> Runs { get; } = [];
    }

    /// <summary>A level piece of a line in the space above a row, between two vertical ones that go up or down from it.</summary>
    private sealed class Run(int gap, double from, bool isFromAbove, double to, bool isToBelow)
    {
        public int Gap { get; } = gap;
        public double From = from;
        public double To { get; } = to;
        public int Track = -1;
        public double Y;
        public IEnumerable<double> Above => [.. isFromAbove ? new[] { From } : [], .. isToBelow ? [] : new[] { To }];
        public IEnumerable<double> Below => [.. isFromAbove ? [] : new[] { From }, .. isToBelow ? new[] { To } : []];
        public bool IsStraight => isFromAbove && isToBelow && Math.Abs(From - To) < 0.5;
        public (double Left, double Right) Reach => (Math.Min(From, To) - 5, Math.Max(From, To) + 5);
    }

    /// <summary>The given steps, and all that their ways lead to.</summary>
    public static List<FlowStep> AllSteps(IEnumerable<FlowStep> steps)
    {
        var all = new List<FlowStep>();
        var seen = new HashSet<FlowStep>();
        foreach (var step in steps) if (seen.Add(step)) all.Add(step);
        for (var i = 0; i < all.Count; i++)
            foreach (var link in all[i].Next) if (seen.Add(link.To)) all.Add(link.To);
        return all;
    }

    public static BoxLayout Make(IEnumerable<FlowStep> from, PlanInk ink)
    {
        var layout = new BoxLayout();
        var steps = AllSteps(from);
        if (steps.Count == 0) return layout;
        var ways = FindWays(steps);
        var rows = MakeRows(steps, ways, ink);
        Order(rows);
        PlaceAcross(rows);

        // Lines leave a step at the bottom, side by side in the order of where they go.
        var spots = rows.SelectMany(r => r).Where(s => s.Step is not null).ToDictionary(s => s.Step!);
        var right = spots.Values.Max(s => s.X + s.Width / 2);
        right = Math.Max(right, rows.SelectMany(r => r).Max(s => s.X));
        var lane = 0;
        // The shortest way back is the innermost, so that they do not cross more than they have to.
        foreach (var way in ways.Where(w => w.IsBack).OrderBy(w => spots[w.From].Row - spots[w.Link.To].Row)) way.Lane = right + 26 + 12 * lane++;
        foreach (var group in ways.GroupBy(w => w.From)) SetPorts(spots[group.Key], [.. group], spots);

        foreach (var way in ways)
        {
            var (first, last) = (spots[way.From], spots[way.Link.To]);
            if (way.IsBack)
            {
                way.Runs.Add(new Run(first.Row + 1, first.X + way.Port, true, way.Lane, false));
                way.Runs.Add(new Run(last.Row, way.Lane, false, last.X, true));
                continue;
            }
            var x = first.X + way.Port;
            foreach (var spot in way.Spots.Skip(1))
            {
                way.Runs.Add(new Run(spot.Row, x, true, spot.X, true));
                x = spot.X;
            }
        }

        // Heights from top to bottom: the space above a row, then the row.
        var y = 0.0;
        for (var gap = 0; gap <= rows.Count; gap++)
        {
            var runs = ways.SelectMany(w => w.Runs).Where(r => r.Gap == gap).ToList();
            var tracks = SetTracks(runs.Where(r => !r.IsStraight).ToList());
            var hasText = ways.Exists(w => !string.IsNullOrEmpty(w.Link.Text) && spots[w.From].Row == gap - 1);
            var top = y + Stub + (hasText ? ForText : 0);
            foreach (var run in runs) run.Y = top + Math.Max(run.Track, 0) * Track;
            if (runs.Count > 0) y = Math.Max(top + Math.Max(tracks - 1, 0) * Track + Stub + 4, y + 40);
            if (gap == rows.Count) break;
            var tall = rows[gap].Max(s => s.Height);
            foreach (var spot in rows[gap]) spot.Place = new Rect(spot.X - spot.Width / 2, y + (tall - spot.Height) / 2, spot.Width, spot.Height);
            y += tall;
        }

        foreach (var step in steps) layout.Boxes.Add(new(step, spots[step].Place, spots[step].Text!, spots[step].Detail));
        foreach (var way in ways)
        {
            var (first, last) = (spots[way.From], spots[way.Link.To]);
            var points = new List<Point> { new(way.Runs[0].From, BottomAt(first, way.Runs[0].From - first.X)) };
            foreach (var run in way.Runs)
            {
                points.Add(new(run.From, run.Y));
                points.Add(new(run.To, run.Y));
            }
            points.Add(new(last.X, last.Place.Y));
            var isLeft = way.Port < -1;
            layout.Lines.Add(new(way.From, way.Link.To, Simple(points), true, string.IsNullOrEmpty(way.Link.Text) ? null : way.Link.Text,
                new Point(points[0].X + (isLeft ? -5 : 5), rows[first.Row].Max(s => s.Place.Bottom) + 3), isLeft));
        }
        return layout.Close();
    }

    /// <summary>All ways. One that leads back to a step on its own path is a way back, so that the rest has no circles.</summary>
    private static List<Way> FindWays(List<FlowStep> steps)
    {
        var back = new HashSet<(FlowStep, int)>();
        var state = new Dictionary<FlowStep, bool>(); // true while its ways are looked at
        foreach (var start in steps)
        {
            if (!state.TryAdd(start, true)) continue;
            var path = new Stack<(FlowStep Step, int Next)>([(start, 0)]);
            while (path.TryPop(out var at))
            {
                if (at.Next == at.Step.Next.Count) { state[at.Step] = false; continue; }
                path.Push((at.Step, at.Next + 1));
                var to = at.Step.Next[at.Next].To;
                if (state.TryAdd(to, true)) path.Push((to, 0));
                else if (state[to]) back.Add((at.Step, at.Next));
            }
        }
        return [.. steps.SelectMany(s => s.Next.Select((link, i) => new Way(s, link, back.Contains((s, i)))))];
    }

    private static List<List<Spot>> MakeRows(List<FlowStep> steps, List<Way> ways, PlanInk ink)
    {
        // The row of a step is one below the lowest step that leads to it.
        var row = steps.ToDictionary(s => s, _ => 0);
        var forward = ways.Where(w => !w.IsBack).ToLookup(w => w.From);
        var open = steps.ToDictionary(s => s, _ => 0);
        foreach (var way in ways.Where(w => !w.IsBack)) open[way.Link.To]++;
        var ready = new Queue<FlowStep>(steps.Where(s => open[s] == 0));
        while (ready.TryDequeue(out var step))
            foreach (var way in forward[step])
            {
                row[way.Link.To] = Math.Max(row[way.Link.To], row[step] + 1);
                if (--open[way.Link.To] == 0) ready.Enqueue(way.Link.To);
            }

        var rows = Enumerable.Range(0, row.Values.Max() + 1).Select(_ => new List<Spot>()).ToList();
        var spots = new Dictionary<FlowStep, Spot>();
        foreach (var step in steps)
        {
            var spot = spots[step] = new Spot(step, row[step]);
            SetSize(spot, ink);
            rows[spot.Row].Add(spot);
        }
        foreach (var way in ways)
        {
            way.Spots.Add(spots[way.From]);
            if (!way.IsBack)
                for (var i = spots[way.From].Row + 1; i < spots[way.Link.To].Row; i++)
                {
                    var pass = new Spot(null, i);
                    rows[i].Add(pass);
                    way.Spots.Add(pass);
                }
            way.Spots.Add(spots[way.Link.To]);
            if (way.IsBack) continue;
            for (var i = 1; i < way.Spots.Count; i++)
            {
                way.Spots[i - 1].Down.Add(way.Spots[i]);
                way.Spots[i].Up.Add(way.Spots[i - 1]);
            }
        }
        return rows;
    }

    private static void SetSize(Spot spot, PlanInk ink)
    {
        var step = spot.Step!;
        var (text, detail, size) = BoxLayout.Measure(ink, step, step.Shape == FlowShape.Decision ? 120 : BoxLayout.TextWidth);
        (spot.Text, spot.Detail) = (text, detail);
        (spot.Width, spot.Height) = (Math.Max(size.Width + 2 * BoxLayout.Pad, BoxLayout.Smallest), Math.Max(size.Height + 2 * 9, 36));
        if (step.Shape == FlowShape.Decision)
        {
            // The corners of the text lie on the edges of the diamond.
            spot.Width = Math.Max(size.Width * 1.7 + 16, 130);
            spot.Height = Math.Max((size.Height + 6) / (1 - size.Width / spot.Width), 60);
        }
        else if (step.Shape == FlowShape.Terminal) spot.Width = Math.Max(spot.Width, size.Width + spot.Height * 0.8);
        else if (step.Shape == FlowShape.Data) spot.Width += 2 * Slant;
        // Whole pixels, so that a line down the middle of two boxes is straight.
        (spot.Width, spot.Height) = (Math.Ceiling(spot.Width / 2) * 2, Math.Ceiling(spot.Height));
    }

    public const double Slant = 12;

    /// <summary>Sorts each row by the middle of its neighbors, down and up again a few times, and keeps the best.</summary>
    private static void Order(List<List<Spot>> rows)
    {
        var best = rows.Select(r => r.ToArray()).ToArray();
        var fewest = rows.Zip(rows.Skip(1)).Sum(p => Crossings(p.First));
        for (var round = 0; round < 12 && fewest > 0; round++)
        {
            var isDown = round % 2 == 0;
            for (var n = 1; n < rows.Count; n++)
            {
                var row = rows[isDown ? n : rows.Count - 1 - n];
                var other = rows[isDown ? n - 1 : rows.Count - n];
                var place = other.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => (double)p.i);
                var own = row.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => (double)p.i);
                var sorted = row.OrderBy(s => (isDown ? s.Up : s.Down) is { Count: > 0 } near ? near.Average(t => place[t]) : own[s]).ToArray();
                row.Clear();
                row.AddRange(sorted);
            }
            var now = rows.Zip(rows.Skip(1)).Sum(p => Crossings(p.First));
            if (now >= fewest) continue;
            (fewest, best) = (now, rows.Select(r => r.ToArray()).ToArray());
        }
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Clear();
            rows[i].AddRange(best[i]);
        }

        int Crossings(List<Spot> row)
        {
            if (row.Count == 0) return 0;
            var below = rows[row[0].Row + 1].Select((s, i) => (s, i)).ToDictionary(p => p.s, p => p.i);
            var ends = row.SelectMany((s, i) => s.Down.Select(d => (From: i, To: below[d]))).ToArray();
            var count = 0;
            for (var i = 0; i < ends.Length; i++)
                for (var j = i + 1; j < ends.Length; j++)
                    if ((ends[i].From - ends[j].From) * (ends[i].To - ends[j].To) < 0) count++;
            return count;
        }
    }

    private static void PlaceAcross(List<List<Spot>> rows)
    {
        foreach (var row in rows)
        {
            double x = 0;
            foreach (var spot in row)
            {
                spot.X = x + spot.Width / 2;
                x += spot.Width + Beside;
            }
        }
        // Each row goes to the middle of its neighbors in turn. Long lines pull harder, so that they become straight.
        for (var round = 0; round < 24; round++)
        {
            var isDown = round % 2 == 0;
            for (var n = 0; n < rows.Count; n++)
            {
                var row = rows[isDown ? n : rows.Count - 1 - n];
                if (row.Count == 0) continue;
                // At the end all neighbors count, so that a step with one way in and two ways out stands between them.
                List<Spot> Near(Spot s) => round >= 20 ? [.. s.Up, .. s.Down] : isDown ? s.Up : s.Down;
                double Pull(Spot a, Spot b) => a.Step is null && b.Step is null ? 8 : a.Step is null || b.Step is null ? 2 : 1;
                var wanted = row.Select(s => Near(s) is { Count: > 0 } near ? near.Sum(t => t.X * Pull(s, t)) / near.Sum(t => Pull(s, t)) : s.X).ToArray();
                var weights = row.Select(s => Near(s) is { Count: > 0 } near ? near.Sum(t => Pull(s, t)) : 0.1).ToArray();
                var distances = row.Zip(row.Skip(1), (a, b) => (a.Width + b.Width) / 2 + Beside * (a.Step is null || b.Step is null ? 0.6 : 1)).ToArray();
                var places = BoxLayout.Spread(wanted, weights, distances);
                for (var i = 0; i < row.Count; i++) row[i].X = places[i];
            }
        }
        // What is nearly straight becomes straight.
        foreach (var row in rows)
            for (var i = 0; i < row.Count; i++)
            {
                row[i].X = Math.Round(row[i].X);
                if (row[i].Up is not { Count: 1 } up || Math.Abs(up[0].X - row[i].X) is 0 or > 12) continue;
                var x = up[0].X;
                var fitsLeft = i == 0 || x - row[i - 1].X >= (row[i - 1].Width + row[i].Width) / 2 + 12;
                var fitsRight = i == row.Count - 1 || row[i + 1].X - x >= (row[i + 1].Width + row[i].Width) / 2 + 12;
                if (fitsLeft && fitsRight) row[i].X = x;
            }
    }

    private static void SetPorts(Spot spot, List<Way> ways, Dictionary<FlowStep, Spot> spots)
    {
        double Goal(Way way) => way.IsBack ? double.MaxValue : way.Spots[1].X;
        var sorted = ways.OrderBy(Goal).ToList();
        if (sorted.Count == 1) return;
        // A line straight down stays in the middle, and the others go left and right of it.
        var middle = sorted.FindIndex(w => Math.Abs(Goal(w) - spot.X) < 1);
        void Share(List<Way> part, double from, double to)
        {
            for (var i = 0; i < part.Count; i++) part[i].Port = Math.Round(spot.Width * (part.Count == 1 ? (from + to) / 2 : from + (to - from) * i / (part.Count - 1)));
        }
        if (middle < 0) Share(sorted, -0.25, 0.25);
        else
        {
            Share(sorted[..middle], -0.34, -0.17);
            Share(sorted[(middle + 1)..], 0.17, 0.34);
        }
    }

    /// <summary>The bottom edge of the outline, at some way from its middle.</summary>
    private static double BottomAt(Spot spot, double from)
    {
        if (spot.Step!.Shape == FlowShape.Decision) return spot.Place.Bottom - spot.Place.Height / 2 * Math.Min(Math.Abs(from) / (spot.Width / 2), 1);
        if (spot.Step.Shape != FlowShape.Terminal) return spot.Place.Bottom;
        var round = spot.Place.Height / 2;
        var past = Math.Abs(from) - (spot.Width / 2 - round);
        return past <= 0 ? spot.Place.Bottom : spot.Place.Y + round + Math.Sqrt(Math.Max(round * round - past * past, 0));
    }

    /// <summary>Gives the level pieces heights at which none lies on another. Returns how many heights there are.</summary>
    private static int SetTracks(List<Run> runs)
    {
        // A piece whose line goes up has to be above one whose line goes down at the same place, or the two lines would lie on each other.
        bool IsAbove(Run a, Run b) => a != b && a.Above.Any(x => b.Below.Any(z => Math.Abs(x - z) < 5));
        var left = runs.OrderBy(r => r.Reach.Left).ToList();
        while (left.Count > 0)
        {
            var next = left.Find(r => !left.Exists(o => IsAbove(o, r)));
            if (next is null)
            {
                // Two that need to be above each other: one of them starts a little to the side.
                next = left[0];
                next.From += 7;
            }
            left.Remove(next);
            var placed = runs.Where(r => r.Track >= 0).ToList();
            var track = placed.Where(o => IsAbove(o, next)).Select(o => o.Track + 1).DefaultIfEmpty(0).Max();
            while (placed.Exists(o => o.Track == track && o.Reach.Left < next.Reach.Right && next.Reach.Left < o.Reach.Right)) track++;
            next.Track = track;
        }
        return runs.Select(r => r.Track + 1).DefaultIfEmpty(0).Max();
    }

    /// <summary>Without the points that lie on a straight line between their neighbors.</summary>
    private static Point[] Simple(List<Point> points)
    {
        var simple = new List<Point>();
        foreach (var point in points)
        {
            if (simple.Count > 0 && (simple[^1] - point).Length < 0.5) continue;
            if (simple.Count > 1 && Math.Abs(Vector.CrossProduct(simple[^1] - simple[^2], point - simple[^1])) < 0.5) simple.RemoveAt(simple.Count - 1);
            simple.Add(point);
        }
        return [.. simple];
    }
}
