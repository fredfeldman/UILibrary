namespace UILibrary.Wpf.Instruments;

/// <summary>Energy that goes from one place to another, such as from the grid to the compressors.</summary>
public sealed record EnergyLink(string From, string To, double Value);

/// <summary>A place in an <see cref="EnergyFlow"/>.</summary>
public sealed class EnergyNode
{
    internal EnergyNode(string name, int index) => (Name, Index) = (name, index);

    public string Name { get; }
    internal int Index { get; }
    /// <summary>All that comes to it. 0 for a source.</summary>
    public double In { get; internal set; }
    /// <summary>All that goes on from it. 0 for an end.</summary>
    public double Out { get; internal set; }
    /// <summary>The larger one of <see cref="In"/> and <see cref="Out"/>.</summary>
    public double Value => Math.Max(In, Out);
    /// <summary>What comes in and does not go on, such as a loss that nobody measures. Below zero when more goes out than comes in. 0 for sources and ends.</summary>
    public double Difference => In > 0 && Out > 0 && Math.Abs(In - Out) > Value * 1e-9 ? In - Out : 0;
    /// <summary>From 0 at the left. A place is to the right of all that it gets energy from, and ends are at the right.</summary>
    public int Column { get; internal set; }
}

/// <summary>From where to where energy goes. Links between the same two places are added up, and those that are not above zero are left out.</summary>
public sealed class EnergyFlow
{
    /// <exception cref="ArgumentException">The energy goes around in a circle. Give the place where it comes back a name of its own, such as "Recovered heat".</exception>
    public EnergyFlow(params IEnumerable<EnergyLink> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        Links = [.. links.Where(l => double.IsFinite(l.Value) && l.Value > 0).GroupBy(l => (l.From, l.To)).Select(g => new EnergyLink(g.Key.From, g.Key.To, g.Sum(l => l.Value)))];
        var nodes = new Dictionary<string, EnergyNode>();
        foreach (var link in Links)
        {
            Of(link.From).Out += link.Value;
            Of(link.To).In += link.Value;
        }
        Nodes = [.. nodes.Values];

        // Each round sets the places that have all their sources in a column already.
        var open = Links.GroupBy(l => l.To).ToDictionary(g => g.Key, g => g.Count());
        var from = Links.ToLookup(l => l.From);
        var ready = new Queue<EnergyNode>(Nodes.Where(n => n.In == 0));
        var done = 0;
        while (ready.TryDequeue(out var node))
        {
            done++;
            foreach (var link in from[node.Name])
            {
                var next = nodes[link.To];
                next.Column = Math.Max(next.Column, node.Column + 1);
                if (--open[link.To] == 0) ready.Enqueue(next);
            }
        }
        if (done < Nodes.Count) throw new ArgumentException($"The energy goes around in a circle: {string.Join(", ", open.Where(o => o.Value > 0).Select(o => o.Key))}.", nameof(links));
        ColumnCount = Nodes.Count == 0 ? 0 : Nodes.Max(n => n.Column) + 1;
        foreach (var end in Nodes.Where(n => n.Out == 0)) end.Column = ColumnCount - 1;

        EnergyNode Of(string name) => nodes.TryGetValue(name, out var node) ? node : nodes[name] = new(name, nodes.Count);
    }

    public IReadOnlyList<EnergyLink> Links { get; }
    /// <summary>In the order in which the links name them.</summary>
    public IReadOnlyList<EnergyNode> Nodes { get; }
    public int ColumnCount { get; }
    /// <summary>All that comes from the sources.</summary>
    public double Total => Nodes.Where(n => n.In == 0).Sum(n => n.Out);
    public EnergyNode? this[string name] => Nodes.FirstOrDefault(n => n.Name == name);
}

/// <summary>Where the places and the bands of an <see cref="EnergyFlow"/> are, from top to bottom.</summary>
internal sealed class EnergyFlowLayout
{
    private readonly double[] _y;

    public EnergyFlowLayout(EnergyFlow flow, double height, double wantedGap)
    {
        _y = new double[flow.Nodes.Count];
        var columns = Enumerable.Range(0, flow.ColumnCount).Select(c => flow.Nodes.Where(n => n.Column == c).ToList()).ToArray();
        if (columns.Length == 0) return;
        // At least half of the height is for the energy.
        var gap = Math.Min(wantedGap, columns.Max(c => c.Count) > 1 ? height / 2 / (columns.Max(c => c.Count) - 1) : wantedGap);
        PerValue = columns.Min(c => (height - gap * (c.Count - 1)) / c.Sum(n => n.Value));
        foreach (var column in columns) Stack(column, gap, height);
        // A place goes near to those that it has links with: first from the left, and then from the right.
        var byName = flow.Nodes.ToDictionary(n => n.Name);
        for (var round = 0; round < 24; round++)
        {
            var isForward = round % 2 == 0;
            foreach (var column in isForward ? columns.Skip(1) : columns.Reverse().Skip(1))
            {
                var wanted = column.ToDictionary(n => n, n => Wanted(n, isForward));
                foreach (var node in column) _y[node.Index] = wanted[node];
                Settle([.. column.OrderBy(n => _y[n.Index] + n.Value * PerValue / 2).ThenBy(n => n.Index)], gap, height);
            }
        }
        // The bands leave and arrive in the order of the places at their other ends, so that they cross little.
        Bands = new (double, double)[flow.Links.Count];
        var numbered = flow.Links.Select((link, i) => (Link: link, Index: i)).ToArray();
        foreach (var node in flow.Nodes)
        {
            var y = _y[node.Index];
            foreach (var (link, i) in numbered.Where(l => l.Link.From == node.Name).OrderBy(l => _y[byName[l.Link.To].Index])) { Bands[i].From = y; y += link.Value * PerValue; }
            y = _y[node.Index];
            foreach (var (link, i) in numbered.Where(l => l.Link.To == node.Name).OrderBy(l => _y[byName[l.Link.From].Index])) { Bands[i].To = y; y += link.Value * PerValue; }
        }

        double Wanted(EnergyNode node, bool isForward)
        {
            var links = flow.Links.Where(l => (isForward ? l.To : l.From) == node.Name).ToArray();
            if (links.Length == 0) return _y[node.Index];
            var middle = links.Sum(l => byName[isForward ? l.From : l.To] is var other ? (_y[other.Index] + other.Value * PerValue / 2) * l.Value : 0) / links.Sum(l => l.Value);
            return middle - node.Value * PerValue / 2;
        }
    }

    /// <summary>Pixels for each unit of energy.</summary>
    public double PerValue { get; }
    /// <summary>The upper edge of each band at its two ends.</summary>
    public (double From, double To)[] Bands { get; } = [];
    public double Top(EnergyNode node) => _y[node.Index];
    public double Height(EnergyNode node) => node.Value * PerValue;

    private void Stack(List<EnergyNode> column, double gap, double height)
    {
        var y = (height - column.Sum(n => n.Value * PerValue) - gap * (column.Count - 1)) / 2;
        foreach (var node in column) { _y[node.Index] = y; y += node.Value * PerValue + gap; }
    }

    // Pushes apart what overlaps, first down and then back up from the lower edge.
    private void Settle(EnergyNode[] column, double gap, double height)
    {
        double y = 0;
        foreach (var node in column) { _y[node.Index] = Math.Max(_y[node.Index], y); y = _y[node.Index] + node.Value * PerValue + gap; }
        y = height;
        foreach (var node in column.Reverse()) { _y[node.Index] = Math.Min(_y[node.Index], y - node.Value * PerValue); y = _y[node.Index] - gap; }
    }
}
