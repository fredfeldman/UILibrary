using System.Globalization;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>Something in a panel that gets warm.</summary>
/// <param name="Name">Such as "Drive -U1".</param>
/// <param name="Watts">What one of them gives off at full load. It is in the data sheet, as power loss or heat dissipation.</param>
public sealed record HeatSource(string Name, double Watts)
{
    public int Count { get; init; } = 1;
    /// <summary>The share of the watts that counts, in percent: for a device that is not always on, or not at full load.</summary>
    public double Load { get; init; } = 100;
    public double Total => Watts * Count * Load / 100;
}

/// <summary>The outside of a panel, in millimeters, and how well it gives off heat.</summary>
public sealed record PanelBox(double Width, double Height, double Depth)
{
    /// <summary>The back is against a wall.</summary>
    public bool IsAgainstWall { get; init; }
    /// <summary>How many of its two sides stand against another panel: 0, 1 or 2.</summary>
    public int CoveredSides { get; init; }
    /// <summary>There is a roof or another panel right above it.</summary>
    public bool IsTopCovered { get; init; }
    /// <summary>Watts for each square meter and kelvin. 5.5, the default, is usual for painted sheet steel in still air. Ask the maker for other materials.</summary>
    public double Transfer { get; init; } = 5.5;

    /// <summary>The surface that gives off heat, in square meters. A covered side counts less than a free one, the top counts more, and the bottom does not count, as in IEC TR 60890.</summary>
    public double Surface => (Width * Height * (0.9 + (IsAgainstWall ? 0.5 : 0.9)) + Height * Depth * (0.9 * (2 - Math.Clamp(CoveredSides, 0, 2)) + 0.5 * Math.Clamp(CoveredSides, 0, 2)) + Width * Depth * (IsTopCovered ? 0.7 : 1.4)) / 1e6;
}

/// <summary>
/// An estimate of how warm it gets in a closed panel, and what helps. It takes the air inside as one temperature, so near the top it is warmer. It does not replace the test or the calculation that a standard asks for.
/// </summary>
public sealed class PanelHeat
{
    private const double DryAir = 287.05, HeatOfAir = 1006; // J/(kg·K)

    /// <param name="box">The panel.</param>
    /// <param name="outside">The highest temperature around the panel, in °C.</param>
    /// <param name="maximumInside">What the devices in it bear, in °C: the lowest of their data sheets.</param>
    /// <param name="sources">What gets warm in it.</param>
    public PanelHeat(PanelBox box, double outside, double maximumInside, params IEnumerable<HeatSource> sources)
    {
        ArgumentNullException.ThrowIfNull(box);
        if (!(box.Width > 0 && box.Height > 0 && box.Depth > 0 && box.Transfer > 0) || !double.IsFinite(box.Surface * box.Transfer)) throw new ArgumentException("The sizes and the transfer of a panel are above zero.", nameof(box));
        if (!double.IsFinite(outside) || !double.IsFinite(maximumInside)) throw new ArgumentException("Both temperatures are needed.");
        Sources = [.. sources];
        if (Sources.FirstOrDefault(s => !(s.Total >= 0) || double.IsInfinity(s.Total)) is { } wrong) throw new ArgumentException($"The heat of \"{wrong.Name}\" is not below zero.", nameof(sources));
        (Box, Outside, MaximumInside) = (box, outside, maximumInside);
    }

    public PanelBox Box { get; }
    public IReadOnlyList<HeatSource> Sources { get; }
    public double Outside { get; }
    public double MaximumInside { get; }

    /// <summary>What the sun adds on the walls, in watts.</summary>
    public double Sun { get; init; }
    /// <summary>What the fan moves with its filter in place, in m³/h. 0, the default, is a closed panel.</summary>
    public double Airflow { get; init; }
    /// <summary>What the cooler takes away at these temperatures, in watts. It holds <see cref="MaximumInside"/>, and gets no colder.</summary>
    public double Cooling { get; init; }
    /// <summary>What the heater against damp and frost gives, in watts.</summary>
    public double Heating { get; init; }
    /// <summary>Above the sea, in meters. A fan takes less heat away in thin air.</summary>
    public double Altitude { get; init; }

    /// <summary>Relative humidity around the panel in percent, at <see cref="Outside"/>. NaN, the default, looks for no condensation.</summary>
    public double Humidity { get; init; } = double.NaN;
    /// <summary>What it cools down to around the panel, in °C, such as at night. NaN, the default, looks for no condensation or frost.</summary>
    public double ColdestOutside { get; init; } = double.NaN;
    /// <summary>What the devices give off then, in watts. 0, the default, is the worst: everything is off.</summary>
    public double WattsWhenCold { get; init; }
    /// <summary>The lowest that the devices bear, in °C. NaN, the default, for none.</summary>
    public double MinimumInside { get; init; } = double.NaN;
    /// <summary>How far the air inside stays above the dew point, in kelvin. 5 by default.</summary>
    public double DewMargin { get; init; } = 5;

    /// <summary>All that the devices give off.</summary>
    public double Watts => Sources.Sum(s => s.Total);
    /// <summary>What the walls give off for each kelvin, in watts.</summary>
    public double WallTransfer => Box.Transfer * Box.Surface;

    /// <summary>What a cubic meter of air per hour takes away for each kelvin, in watts.</summary>
    private double AirTransfer => MoistAir.PressureAt(Altitude) * 1e5 / (DryAir * (Outside + 273.15)) * HeatOfAir / 3600;

    /// <summary>In °C, when everything has been on for hours.</summary>
    public double Inside
    {
        get
        {
            double At(double watts) => Outside + watts / (WallTransfer + Airflow * AirTransfer);
            var warm = At(Watts + Sun);
            return Cooling > 0 ? Math.Min(warm, Math.Max(At(Watts + Sun - Cooling), MaximumInside)) : warm;
        }
    }

    /// <summary>What the walls give off then, in watts. Below 0, heat comes in through them.</summary>
    public double WattsThroughWalls => (Inside - Outside) * WallTransfer;

    /// <summary>The fan that keeps <see cref="MaximumInside"/>, in m³/h. 0 when none is needed, and infinite when it is as warm outside.</summary>
    public double NeededAirflow => NeededCooling <= 0 ? 0 : MaximumInside <= Outside ? double.PositiveInfinity : NeededCooling / ((MaximumInside - Outside) * AirTransfer);

    /// <summary>The cooler that keeps <see cref="MaximumInside"/> in a closed panel, in watts. 0 when none is needed.</summary>
    public double NeededCooling => Math.Max(Watts + Sun - (MaximumInside - Outside) * WallTransfer, 0);

    /// <summary>Of the air around the panel, in °C. NaN without a humidity.</summary>
    public double DewPoint => Humidity is > 0 and <= 100 && Outside is >= -60 and <= 90 ? MoistAir.FromHumidity(Outside, Humidity).DewPoint : double.NaN;

    /// <summary>The coldest that it gets inside, in °C. NaN without <see cref="ColdestOutside"/>.</summary>
    public double ColdestInside => ColdestOutside + (WattsWhenCold + Heating) / WallTransfer;

    /// <summary>The heater that keeps the panel dry and free of frost, in watts. 0 when none is needed, or when it is not known.</summary>
    public double NeededHeating => LowestWanted is var wanted && double.IsFinite(wanted) && double.IsFinite(ColdestOutside) ? Math.Max((wanted - ColdestOutside) * WallTransfer - WattsWhenCold, 0) : 0;

    // A panel breathes, and cold air holds little water: its dew point is at most its own temperature.
    private double LowestWanted
    {
        get
        {
            var dry = Math.Min(DewPoint, ColdestOutside) + DewMargin;
            return double.IsNaN(dry) ? MinimumInside : double.IsNaN(MinimumInside) ? dry : Math.Max(dry, MinimumInside);
        }
    }

    /// <summary>What is not as it should be, and what helps. The worst first.</summary>
    public IReadOnlyList<InstrumentFinding> Check() => Check(ChartUnits.Metric);

    internal IReadOnlyList<InstrumentFinding> Check(ChartUnits units)
    {
        var u = UnitTexts.Of(units);
        var found = new List<InstrumentFinding>();
        var inside = Inside;
        if (inside > MaximumInside + 0.05)
        {
            found.Add(new(Tone.Danger, UiTexts.Fill($"Too warm inside: {u.DegreeText(inside)}, and {u.DegreeText(MaximumInside)} is allowed")));
            found.Add(new(Tone.Accent, double.IsFinite(NeededAirflow) ? UiTexts.Fill($"A fan of {AirText(NeededAirflow, units)} or a cooler of {WattText(NeededCooling)} is enough")
                : UiTexts.Fill($"It is too warm outside for a fan. A cooler of {WattText(NeededCooling)} is enough")));
        }
        // An estimate this close to the limit says little.
        else if (Cooling <= 0 && inside > MaximumInside - 3) found.Add(new(Tone.Warning, UiTexts.Fill($"Close to the limit: {u.DegreeText(inside)}, and {u.DegreeText(MaximumInside)} is allowed")));
        if (Cooling > 0 && Airflow > 0) found.Add(new(Tone.Warning, UiTexts.Get("The fan blows out the air that the cooler cools")));
        if (Cooling > 0 && inside < DewPoint) found.Add(new(Tone.Warning, UiTexts.Fill($"Colder inside than the dew point of {u.DegreeText(DewPoint)}: water comes when the door opens")));
        if (NeededHeating > Heating + 0.5)
            found.Add(new(Tone.Warning, ColdestInside < MinimumInside ? UiTexts.Fill($"Too cold inside when it is cold outside: {u.DegreeText(ColdestInside)}. A heater of {WattText(NeededHeating)} is enough")
                : UiTexts.Fill($"Water may condense when it gets cold. A heater of {WattText(NeededHeating)} keeps it dry")));
        return [.. found.OrderByDescending(f => f.Tone == Tone.Accent ? Tone.Neutral : f.Tone)];
    }

    // Rounded up, as it says what is enough.
    private static string WattText(double watts) => (Math.Ceiling(watts / 5) * 5).ToString("#,0", CultureInfo.CurrentCulture) + " W";
    private static string AirText(double air, ChartUnits units) => units == ChartUnits.UnitedStates
        ? Math.Ceiling(air * 0.588578).ToString("#,0", CultureInfo.CurrentCulture) + " cfm" : Math.Ceiling(air).ToString("#,0", CultureInfo.CurrentCulture) + " m³/h";
}
