namespace UILibrary.Wpf.Diagrams;

/// <summary>Checks <see cref="DeviceDefinition.TerminalChoices"/>: exactly one terminal of each group has a wire.</summary>
/// <remarks>A device without any wires is still being drawn, so it is not reported.</remarks>
public sealed class TerminalChoiceRule : IDiagramRule
{
    public IEnumerable<DiagramIssue> Check(DiagramState state)
    {
        foreach (var device in state.Devices.Where(d => d.Definition.TerminalChoices.Count > 0))
        {
            var wires = state.Wires.Where(w => w.Touches(device.Id)).ToList();
            if (wires.Count == 0) continue;
            foreach (var group in device.Definition.TerminalChoices)
            {
                bool Uses(TerminalRef end, string id) => end.DeviceId == device.Id && end.TerminalId == id;
                var used = group.Where(id => wires.Any(w => Uses(w.From, id) || Uses(w.To, id))).ToList();
                var name = $"{device.Tag} ({device.Definition.Name})";
                if (used.Count > 1)
                    yield return new(IssueSeverity.Error, UiTexts.Fill($"{name} has wires on {string.Join(UiTexts.Get(" and "), used)}. Only one of them may be used."), [device.Id]);
                else if (used.Count == 0)
                    yield return new(IssueSeverity.Warning, UiTexts.Fill($"{name} has no wire on {string.Join(UiTexts.Get(" or "), group)}. One of them is needed."), [device.Id]);
            }
        }
    }
}
