using System.Collections.Immutable;

namespace UILibrary.Wpf.Diagrams;

public enum SheetCorner { BottomRight, BottomLeft, TopRight, TopLeft }

/// <summary>A line of the project details, such as "Revision" and "B".</summary>
public sealed record LegendDetail(string Name, string Value = "");

/// <summary>
/// A box in a corner of the sheet with project details, the symbols used and the wire colors used. The last two are
/// worked out from the diagram. It shows only on a <see cref="DiagramSheet"/>.
/// </summary>
public sealed record ProjectLegend
{
    /// <summary>The usual lines, not filled in.</summary>
    public static ImmutableList<LegendDetail> EmptyDetails { get; } =
        [new("Project"), new("Drawing no."), new("Revision"), new("Date"), new("Drawn by")];

    public ImmutableList<LegendDetail> Details { get; init; } = EmptyDetails;
    public bool ShowDetails { get; init; } = true;
    public bool ShowSymbols { get; init; } = true;
    public bool ShowWireColors { get; init; } = true;
    public SheetCorner Corner { get; init; }

    public bool Equals(ProjectLegend? other) => other is not null
        && (ShowDetails, ShowSymbols, ShowWireColors, Corner) == (other.ShowDetails, other.ShowSymbols, other.ShowWireColors, other.Corner)
        && Details.SequenceEqual(other.Details);
    public override int GetHashCode() => HashCode.Combine(ShowDetails, ShowSymbols, ShowWireColors, Corner, Details.Count);

    internal string? WhyInvalid() => Details is null || Details.Any(d => d?.Name is null || d.Value is null) ? UiTexts.Get("A project detail is incomplete.")
        : !Enum.IsDefined(Corner) ? UiTexts.Get("The legend has no such corner.") : null;
}
