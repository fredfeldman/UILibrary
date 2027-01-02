using System.Collections.Immutable;
using System.Globalization;

namespace UILibrary.Wpf.Diagrams;

/// <summary>What a wire is used for. Kept apart from its color, which follows from a <see cref="WireColorProfile"/>.</summary>
public enum CircuitType { Unspecified, Power, AcControl, DcControl, Neutral, ProtectiveEarth,
    /// <summary>AC that stays live when the panel's disconnect is off.</summary>
    ExternallyPowered,
    /// <summary>The side of a DC circuit that is connected to ground, often 0 V.</summary>
    DcGrounded,
    /// <summary>DC that stays live when the panel's disconnect is off.</summary>
    ExternallyPoweredDc,
    /// <summary>The grounded wire of a circuit that stays live when the panel's disconnect is off.</summary>
    ExternallyPoweredNeutral,
}

public sealed record CircuitChoice(CircuitType Type, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Circuit types with display names, for a drop-down.</summary>
public static class CircuitTypes
{
    public static IReadOnlyList<CircuitChoice> All { get; } =
    [
        new(CircuitType.Unspecified, UiTexts.Get("Not specified")), new(CircuitType.Power, UiTexts.Get("Power")), new(CircuitType.AcControl, UiTexts.Get("AC control")),
        new(CircuitType.DcControl, UiTexts.Get("DC control")), new(CircuitType.Neutral, UiTexts.Get("Neutral")),
        new(CircuitType.ProtectiveEarth, UiTexts.Get("Protective earth")), new(CircuitType.ExternallyPowered, UiTexts.Get("Externally powered")),
        new(CircuitType.DcGrounded, UiTexts.Get("Grounded DC")), new(CircuitType.ExternallyPoweredDc, UiTexts.Get("Externally powered DC")),
        new(CircuitType.ExternallyPoweredNeutral, UiTexts.Get("Externally powered, grounded")),
    ];
}

public enum WireSizeUnit { SquareMillimeter, Awg, Kcmil }

/// <summary>
/// A conductor size in the unit it was specified in. Sizes are never converted: which metric size may stand in for an
/// AWG size is for the applicable standard to say.
/// </summary>
/// <param name="Value">For AWG 1/0 to 4/0 this is 0 to -3.</param>
public readonly record struct WireSize(double Value, WireSizeUnit Unit)
{
    public static WireSize Mm2(double value) => new WireSize(value, WireSizeUnit.SquareMillimeter).Checked();
    /// <summary>Use 0, -1, -2 and -3 for 1/0, 2/0, 3/0 and 4/0.</summary>
    public static WireSize Awg(int gauge) => new WireSize(gauge, WireSizeUnit.Awg).Checked();
    public static WireSize Kcmil(double value) => new WireSize(value, WireSizeUnit.Kcmil).Checked();

    /// <summary>Copper area by geometry, for drawing and sorting.</summary>
    public double Area => Unit switch
    {
        WireSizeUnit.Awg => Math.PI / 4 * Math.Pow(0.127 * Math.Pow(92, (36 - Value) / 39), 2),
        WireSizeUnit.Kcmil => Value * Math.PI / 4 * 0.0254 * 0.0254 * 1000,
        _ => Value,
    };

    /// <summary>"1.5 mm²", "14 AWG", "2/0 AWG" or "250 kcmil".</summary>
    public override string ToString() => ToString(CultureInfo.InvariantCulture);

    public string ToString(IFormatProvider culture) => Unit switch
    {
        WireSizeUnit.Awg => Value > 0 ? $"{(int)Value} AWG" : $"{1 - (int)Value}/0 AWG",
        WireSizeUnit.Kcmil => Value.ToString(culture) + " kcmil",
        _ => Value.ToString(culture) + " mm²",
    };

    /// <summary>Reads what <see cref="ToString()"/> writes. A plain number is mm².</summary>
    /// <exception cref="FormatException">The text is not a wire size.</exception>
    public static WireSize Parse(string text, IFormatProvider? culture = null)
    {
        const string help = "Enter a size such as 1.5 mm², 14 AWG, 2/0 AWG or 250 kcmil.";
        text = text.Trim();
        var unit = WireSizeUnit.SquareMillimeter;
        foreach (var (suffix, value) in new[] { ("mm²", unit), ("mm2", unit), ("AWG", WireSizeUnit.Awg), ("kcmil", WireSizeUnit.Kcmil) })
            if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                (text, unit) = (text[..^suffix.Length].Trim(), value);
                break;
            }
        var isAught = unit == WireSizeUnit.Awg && text.EndsWith("/0", StringComparison.Ordinal);
        if (!double.TryParse(isAught ? text[..^2] : text, NumberStyles.AllowDecimalPoint, culture ?? CultureInfo.InvariantCulture, out var number))
            throw new FormatException(help);
        if (isAught) number = number >= 1 ? 1 - number : double.NaN;
        else if (unit == WireSizeUnit.Awg && number < 1) number = double.NaN;
        var size = new WireSize(number, unit);
        return size.IsValid ? size : throw new FormatException(help);
    }

    internal bool IsValid => double.IsFinite(Value)
        && (Unit == WireSizeUnit.Awg ? Value == Math.Floor(Value) && Value is >= -3 and <= 60 : Value > 0);

    private WireSize Checked() => IsValid ? this : throw new ArgumentOutOfRangeException(nameof(Value), "Not a wire size.");
}

public sealed record WireColor(string Code, string Name)
{
    public override string ToString() => Code == "" ? Name : $"{Code} {Name}";
}

/// <summary>Conductor colors, by IEC 60757 code. Themes define how each plain color looks under <c>Ui.Brush.Wire.{code}</c>; a striped one is drawn in two of them.</summary>
public static class WireColors
{
    public static IReadOnlyList<WireColor> All { get; } =
    [
        new("BK", UiTexts.Get("Black")), new("BN", UiTexts.Get("Brown")), new("RD", UiTexts.Get("Red")), new("OG", UiTexts.Get("Orange")), new("YE", UiTexts.Get("Yellow")),
        new("GN", UiTexts.Get("Green")), new("BU", UiTexts.Get("Blue")), new("VT", UiTexts.Get("Violet")), new("GY", UiTexts.Get("Grey")), new("WH", UiTexts.Get("White")),
        new("PK", UiTexts.Get("Pink")), new("TQ", UiTexts.Get("Turquoise")), new("GNYE", UiTexts.Get("Green-yellow")),
        new("WHBU", UiTexts.Get("White with blue stripe")), new("WHOG", UiTexts.Get("White with orange stripe")), new("OGBU", UiTexts.Get("Orange with blue stripe")),
    ];

    /// <summary>The two colors of a wire with a stripe, or null.</summary>
    internal static (string Base, string Stripe)? StripeOf(string code) => code.Length == 4 ? (code[..2], code[2..]) : null;

    /// <summary>For editing <see cref="DiagramWire.ColorOverride"/>: the colors, after an empty code for "no override".</summary>
    public static IReadOnlyList<WireColor> OverrideChoices { get; } = [new("", UiTexts.Get("From profile")), .. All];

    internal static string Check(string code) => All.Any(c => c.Code == code)
        ? code
        : throw new ArgumentException($"Unknown wire color '{code}'. Use one of: {string.Join(", ", All.Select(c => c.Code))}.");
}

/// <summary>
/// Gives each circuit type a color. <c>WiringStandard.Colors</c> has those of UL 508A, NFPA 79 and IEC 60204-1; for another standard an app
/// supplies its own. A diagram saves its profile, so its colors do not change when opened elsewhere.
/// </summary>
public sealed class WireColorProfile
{
    /// <summary>No color coding: every wire is black.</summary>
    public static WireColorProfile Plain { get; } = new("No color coding", new Dictionary<CircuitType, string>());

    /// <param name="fallback">Color for circuit types that are not listed.</param>
    /// <param name="isExample">Marks a profile that only shows the feature. The inspector says so.</param>
    public WireColorProfile(string name, IReadOnlyDictionary<CircuitType, string> colors, string fallback = "BK", bool isExample = false)
    {
        Name = name;
        Colors = colors.ToImmutableSortedDictionary(c => c.Key, c => WireColors.Check(c.Value));
        Fallback = WireColors.Check(fallback);
        IsExample = isExample;
    }

    public string Name { get; }
    public IReadOnlyDictionary<CircuitType, string> Colors { get; }
    public string Fallback { get; }
    public bool IsExample { get; }

    public string ColorFor(CircuitType circuit) => Colors.GetValueOrDefault(circuit, Fallback);
}
