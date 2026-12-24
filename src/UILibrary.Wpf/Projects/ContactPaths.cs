using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>Follows a circuit through what can open: contacts, fuses, breakers and disconnects. Loads and coils end it.</summary>
/// <remarks>
/// Contacts of one device are told apart by their group, or by the usual marks such as 13-14 and 11-12-14. A contact marked in another way, such as 1-5-9 on a
/// plug-in relay, is not followed.
/// </remarks>
public static class ContactPaths
{
    /// <summary>The net of a terminal and every net that contacts can join to it, nearest first. Nets for which <paramref name="stopAt"/> is true are given, but not followed further.</summary>
    public static IEnumerable<Net> From(ProjectIndex index, Component component, string terminal, Func<Net, bool> stopAt)
    {
        var first = index.NetOf(component, terminal);
        var (seen, next) = (new HashSet<Net> { first }, new Queue<Net>([first]));
        while (next.TryDequeue(out var net))
        {
            yield return net;
            if (stopAt(net)) continue;
            foreach (var t in net.Terminals.Where(t => t.Component != component))
                foreach (var other in OtherSides(t.Place.Device.Definition, t.Terminal))
                    if (index.NetOf(t.Component, other.Id) is var far && seen.Add(far)) next.Enqueue(far);
        }
    }

    /// <summary>The terminals that a contact, fuse or pole of the device can join to this one.</summary>
    public static IEnumerable<TerminalDefinition> OtherSides(DeviceDefinition device, TerminalDefinition terminal)
    {
        if (device.Kind == DeviceKind.TerminalBlock) // One with a fuse or a disconnect. The two ends of the others are one net.
            return device.Terminals.Where(t => t.Id != terminal.Id && t.Id[..^1] == terminal.Id[..^1]);
        if (terminal.Signal == SignalType.Mains)
            return int.TryParse(terminal.Id, out var pole) && device.Kind == DeviceKind.Other
                ? device.Terminals.Where(t => t.Signal == SignalType.Mains && t.Id == (pole % 2 == 1 ? pole + 1 : pole - 1).ToString()) : [];
        if (terminal.Signal != SignalType.Relay) return [];

        var contacts = device.Terminals.Where(t => t.Signal == SignalType.Relay && t.Group == terminal.Group).ToList();
        var others = contacts.Where(t => t != terminal);
        if (contacts.Count == 2) return others;
        if (contacts.Where(IsCommon).ToList() is [var common]) return terminal == common ? others : [common];
        return others.Where(t => AreOneContact(terminal.Id, t.Id, contacts));
    }

    private static bool IsCommon(TerminalDefinition t) => t.Label is "C" or "COM";

    // The last digit tells the function: 1-2 and 5-6 break, 3-4 and 7-8 make, and in a changeover contact 1 or 5 is the common of 2 and 4, or 6 and 8.
    private static bool AreOneContact(string a, string b, IReadOnlyList<TerminalDefinition> contacts)
    {
        if (a.Length != 2 || b.Length != 2 || a[0] != b[0]) return false;
        bool Has(char last) => contacts.Any(t => t.Id == $"{a[0]}{last}");
        return (a[1] < b[1] ? $"{a[1]}{b[1]}" : $"{b[1]}{a[1]}") switch
        {
            "12" or "34" or "56" or "78" => true,
            "14" => !Has('3'),
            "58" => !Has('7'),
            _ => false,
        };
    }

    /// <summary>Whether a terminal carries a voltage of its own device, or one that its device needs.</summary>
    public static bool IsLive(NetTerminal t) => t.Terminal.Signal switch
    {
        SignalType.ExtraLowVoltage or SignalType.Battery or SignalType.SensorSupply or SignalType.AnalogOutput or SignalType.Motor or SignalType.DcLink => true,
        SignalType.Mains => !OtherSides(t.Place.Device.Definition, t.Terminal).Any() && t.Place.Device.Definition.JoinedTerminals.Count == 0,
        _ => false,
    };
}
