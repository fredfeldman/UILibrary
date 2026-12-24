using System.Text.RegularExpressions;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <param name="Source">Document and PDF page. Null marks a guess that the user has to confirm.</param>
public sealed record PhysicalSize(string? Variant, double Width, double Height, double Clearance, bool OnRail, string? Source);

/// <summary>Outline sizes in millimeters: those of <see cref="DeviceDefinition.Sizes"/>, or else a guess to start from.</summary>
public static class PhysicalData
{
    /// <summary>End the source of a size with this when it is known only in part. It then shows as a guess.</summary>
    public const string NotStated = "not stated";

    /// <summary>The sizes a device comes in, the first one being the default.</summary>
    public static IReadOnlyList<PhysicalSize> SizesOf(DeviceDefinition definition) => definition.Sizes is { Count: > 0 } sizes ? sizes : [Guess(definition)];

    private static PhysicalSize Guess(DeviceDefinition d)
    {
        var (width, height, rail) = d switch
        {
            { Id: "breaker-1p" or "fuse" } => (18, 90, true),
            { Id: "terminal" or "terminal-pe" } => (8, 60, true),
            { Category: "Terminal blocks" } => (6 * Math.Max(1, d.Terminals.Count / 2) + 10, 60, true),
            { Category: "Supply" or "Power supplies" } => (60, 125, true),
            { Category: "Drives and starters" } => (150, 300, false),
            { Category: "Circuit breakers" } => (BreakerWidth(d), 90, true),
            { Category: "Surge protection" } => (d.Terminals.Count switch { <= 2 => 18, <= 4 => 36, _ => 72 }, 90, true),
            { Category: "Protection" } => (54, 90, true),
            _ => (45, 90, true),
        };
        return new PhysicalSize(null, width, height, 0, rail, null);
    }

    // 18 mm for a pole or neutral and 9 mm for a block of auxiliary contacts.
    private static double BreakerWidth(DeviceDefinition d)
    {
        var poles = (Regex.Match(d.Name, @"(\d) poles?\b") is { Success: true } m ? m.Groups[1].Value[0] - '0' : 1) + (d.Name.Contains("neutral") ? 1 : 0);
        return 18 * poles + (d.Terminals.Count > 2 * poles ? 9 : 0);
    }

    public static LayoutItem ItemFor(Component component, PhysicalSize? size = null)
    {
        size ??= SizesOf(component.Definition)[0];
        return new LayoutItem(component.Key, 0, 0, size.Width, size.Height)
        {
            ClearAbove = size.Clearance, ClearBelow = size.Clearance, OnRail = size.OnRail, SizeSource = size.Source, Variant = size.Variant,
        };
    }
}
