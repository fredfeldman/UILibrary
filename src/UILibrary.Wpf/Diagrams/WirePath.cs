using System.Collections.Immutable;
using System.Windows;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// Places a wire was moved to by hand. The wire goes through them in order, from its From end to its To end; what lies
/// between them and the terminals is still routed automatically, so the wire stays connected when a device moves.
/// </summary>
public sealed class WirePath : IEquatable<WirePath>
{
    public WirePath(params IEnumerable<Point> points) => Points = [.. points];

    /// <summary>In diagram units.</summary>
    public ImmutableArray<Point> Points { get; }

    internal bool IsValid => Points.Length is > 0 and <= 200 && Points.All(p => Math.Abs(p.X) < 1e6 && Math.Abs(p.Y) < 1e6);
    internal WirePath Moved(Vector delta) => new(Points.Select(p => p + delta));

    public bool Equals(WirePath? other) => other is not null && Points.AsSpan().SequenceEqual(other.Points.AsSpan());
    public override bool Equals(object? obj) => Equals(obj as WirePath);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var point in Points) hash.Add(point);
        return hash.ToHashCode();
    }
}
