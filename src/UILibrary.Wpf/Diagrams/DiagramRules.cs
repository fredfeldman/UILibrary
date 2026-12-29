namespace UILibrary.Wpf.Diagrams;

public enum IssueSeverity { Info, Warning, Error }

/// <summary>Where a rule comes from, as its author gives it.</summary>
public sealed record StandardReference(string Standard, string? Edition = null, string? Clause = null)
{
    public override string ToString() => string.Join(", ", new[] { Standard, Edition, Clause }.Where(p => !string.IsNullOrEmpty(p)));
}

/// <summary>A finding on a diagram.</summary>
/// <param name="ItemIds">Ids of the devices and wires it concerns.</param>
public sealed record DiagramIssue(IssueSeverity Severity, string Message, IReadOnlyList<string> ItemIds)
{
    public StandardReference? Reference { get; init; }
    public override string ToString() => Reference is null ? Message : $"{Message} {Reference}";
}

/// <summary>
/// A check on a diagram. Add an app's own to <see cref="UiWiringDiagram.Rules"/>, or call <see cref="Check"/> directly.
/// It runs after every edit, so it should be quick. Finding nothing means only that this rule found nothing.
/// </summary>
public interface IDiagramRule
{
    IEnumerable<DiagramIssue> Check(DiagramState state);
}
