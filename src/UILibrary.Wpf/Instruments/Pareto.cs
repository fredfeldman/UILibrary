namespace UILibrary.Wpf.Instruments;

/// <summary>One thing that is compared in a <see cref="UiParetoChart"/>, such as a reason and how often it came.</summary>
public sealed record ParetoItem(string Name, double Value)
{
    /// <summary>How often each name comes in a list.</summary>
    public static IReadOnlyList<ParetoItem> Count(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return [.. names.GroupBy(n => n).Select(g => new ParetoItem(g.Key, g.Count()))];
    }
}

/// <param name="Share">Of all, from 0 to 1.</param>
/// <param name="RunningShare">Of this column and all before it, from 0 to 1.</param>
/// <param name="IsRest">Whether it stands for all that had no column of their own.</param>
public sealed record ParetoColumn(string Name, double Value, double Share, double RunningShare, bool IsRest);

/// <summary>Sorts things by their size and says how much the largest make together. What is not above zero is left out.</summary>
public sealed class ParetoAnalysis
{
    private readonly double[] _values;

    /// <param name="maximumColumns">With more things than this, the last column is the sum of the smallest.</param>
    public ParetoAnalysis(IEnumerable<ParetoItem> items, int maximumColumns = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumColumns, 2);
        // Sorting this way keeps the order of equal ones.
        ParetoItem[] all = [.. items.Where(i => double.IsFinite(i.Value) && i.Value > 0).OrderByDescending(i => i.Value)];
        _values = [.. all.Select(i => i.Value)];
        Total = _values.Sum();
        var own = all.Length > maximumColumns ? maximumColumns - 1 : all.Length;
        var columns = new List<ParetoColumn>();
        double running = 0;
        for (var i = 0; i < own; i++)
        {
            running += all[i].Value;
            columns.Add(new(all[i].Name, all[i].Value, all[i].Value / Total, i == all.Length - 1 ? 1 : running / Total, false));
        }
        if (own < all.Length)
        {
            var rest = _values[own..].Sum();
            columns.Add(new(UiTexts.Fill($"{all.Length - own} others"), rest, rest / Total, 1, true));
        }
        Columns = columns;
    }

    public double Total { get; }
    /// <summary>How many things there are, also those without a column of their own.</summary>
    public int Count => _values.Length;
    /// <summary>The largest first. The rest is always last, also when it is larger.</summary>
    public IReadOnlyList<ParetoColumn> Columns { get; }

    /// <summary>How many of the largest things it takes to make this share of all, from 0 to 1.</summary>
    public int CountFor(double share)
    {
        double running = 0;
        for (var i = 0; i < _values.Length; i++)
        {
            running += _values[i];
            if (running >= share * Total * (1 - 1e-12)) return i + 1;
        }
        return _values.Length;
    }
}
