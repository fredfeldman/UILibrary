using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Projects;

/// <summary>What gets warm in the panel of a project, for a <see cref="PanelHeat"/>.</summary>
/// <param name="Sources">The components on the plate and in the door whose heat is known, a source for each.</param>
/// <param name="Unknown">Those whose heat nobody entered. The estimate is too low by what they give off.</param>
public sealed record ProjectHeat(IReadOnlyList<HeatSource> Sources, IReadOnlyList<Component> Unknown)
{
    /// <summary>Takes <see cref="PartInfo.HeatLoss"/>, or else <see cref="DeviceDefinition.HeatLoss"/>. Terminal blocks and references to other sheets count only when it is set.</summary>
    public static ProjectHeat Of(ProjectIndex index)
    {
        var inside = index.Components.Where(c => index.PlaceOf(c) != MountingPlace.Field)
            .Select(c => (Component: c, Watts: index.PartOf(c).HeatLoss ?? c.Places.Select(p => p.Device.Definition.HeatLoss).FirstOrDefault(w => w is not null))).ToList();
        return new([.. inside.Where(c => c.Watts > 0).Select(c => new HeatSource($"{c.Component.Tag} {c.Component.Definition.Name}".Trim(), c.Watts!.Value))],
            [.. inside.Where(c => c.Watts is null && c.Component.Definition.Kind is not (DeviceKind.TerminalBlock or DeviceKind.OffPageReference)).Select(c => c.Component)]);
    }
}
