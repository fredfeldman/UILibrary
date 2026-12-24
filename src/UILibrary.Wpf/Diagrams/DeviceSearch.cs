namespace UILibrary.Wpf.Diagrams;

/// <summary>Finds devices by words from their name, category, manufacturer and part number, by <see cref="DeviceDefinition.SearchWords"/>, and by other names people use for them.</summary>
public static class DeviceSearch
{
    // What a name or category contains, and what else people call it.
    private static readonly (string In, string Also)[] OtherNames =
    [
        ("variable frequency", "vfd inverter"),
        ("circuit breaker", "mcb miniature"),
        ("motor breaker", "mpcb motor protection starter"),
        ("overload", "olr thermal"),
        ("emergency stop", "estop e-stop"),
        ("transmitter", "transducer sensor probe"),
        ("temperature sensor", "thermistor rtd probe"),
        ("ntc", "thermistor"),
        ("stepper", "eev exv electronic expansion"),
        ("expansion valve", "eev exv"),
        ("solenoid", "coil"),
        ("24 v dc", "psu supply"),
        ("power suppl", "psu 24v"),
        ("surge", "spd arrester lightning"),
        ("lamp", "light indicator pilot"),
        ("push button", "pushbutton"),
        ("selector", "switch hoa"),
        ("terminal block", "din rail clamp"),
        ("compressor", "scroll motor"),
        ("current transformer", "ct"),
        ("time relay", "timer delay"),
        ("off-page", "link continue sheet connector"),
        ("float", "level"),
    ];

    /// <summary>How well a device matches, 0 being best. Null when a word is nowhere to be found.</summary>
    public static int? Score(DeviceDefinition device, string? search)
    {
        var words = (search ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return 0;
        var name = device.Name.ToLowerInvariant();
        var all = $"{name} {device.Category} {device.Manufacturer} {device.PartNumber}".ToLowerInvariant();
        all += " " + string.Join(' ', OtherNames.Where(n => all.Contains(n.In)).Select(n => n.Also)) + " " + device.SearchWords?.ToLowerInvariant();
        string? tight = null;
        var worst = 0;
        foreach (var word in words)
        {
            var at = name.IndexOf(word, StringComparison.Ordinal);
            if (at == 0 || at > 0 && !char.IsLetterOrDigit(name[at - 1])) continue;
            if (at > 0) worst = Math.Max(worst, 1);
            // "100c09" finds "100-C09". Only for part names: joined words would match by accident.
            else if (all.Contains(word) || word.Any(char.IsAsciiDigit) && word.Any(char.IsLetter) && (tight ??= Tight(all)).Contains(Tight(word))) worst = 2;
            else return null;
        }
        return worst;
    }

    private static string Tight(string text) => text.Replace(" ", "").Replace("-", "");
}
