namespace UILibrary.Wpf.Instruments;

/// <summary>
/// Air with water vapor in it, from -60 to 90 °C. It treats both as ideal gases, with the vapor pressure of Hyland and Wexler. Pressures are absolute, in bar.
/// </summary>
public sealed record MoistAir
{
    /// <summary>The usual pressure at sea level, in bar.</summary>
    public const double SeaLevel = 1.01325;
    private const double Lowest = -60, Highest = 90, Ratio = 0.621945; // of the masses of water and dry air

    private MoistAir(double temperature, double water, double pressure) => (Temperature, Water, Pressure) = (temperature, water, pressure);

    /// <summary>In °C, as a dry thermometer shows it.</summary>
    public double Temperature { get; }
    /// <summary>Grams of water vapor for each kilogram of dry air.</summary>
    public double Water { get; }
    public double Pressure { get; }

    /// <param name="temperature">In °C.</param>
    /// <param name="humidity">Relative humidity in percent, 0 to 100.</param>
    /// <param name="pressure">In bar.</param>
    public static MoistAir FromHumidity(double temperature, double humidity, double pressure = SeaLevel)
    {
        Check(temperature, pressure);
        if (!(humidity >= 0 && humidity <= 100)) throw new ArgumentOutOfRangeException(nameof(humidity), "Relative humidity is from 0 to 100 percent.");
        return Made(temperature, WaterOf(SaturationPressure(temperature) * humidity / 100, pressure), pressure);
    }

    /// <param name="temperature">In °C.</param>
    /// <param name="water">Grams for each kilogram of dry air.</param>
    /// <param name="pressure">In bar.</param>
    public static MoistAir FromWater(double temperature, double water, double pressure = SeaLevel)
    {
        Check(temperature, pressure);
        if (!(water >= 0)) throw new ArgumentOutOfRangeException(nameof(water), "The water is not below zero.");
        // A little more than fits is from rounding.
        var most = MostWater(temperature, pressure);
        if (water > most * 1.0001) throw new ArgumentOutOfRangeException(nameof(water), $"Air of {temperature:0.#} °C holds at most {most:0.##} g/kg.");
        return Made(temperature, Math.Min(water, most), pressure);
    }

    /// <summary>From a dry and a wet thermometer, in °C.</summary>
    public static MoistAir FromWetBulb(double temperature, double wetBulb, double pressure = SeaLevel)
    {
        Check(temperature, pressure);
        Check(wetBulb, pressure);
        if (wetBulb > temperature) throw new ArgumentOutOfRangeException(nameof(wetBulb), "The wet thermometer is not warmer than the dry one.");
        if (WaterAt(temperature, wetBulb, pressure) is var water && water < 0) throw new ArgumentOutOfRangeException(nameof(wetBulb), "No air is so dry.");
        return Made(temperature, water, pressure);
    }

    /// <summary>What comes of two streams of air that meet, such as outside and return air. Null when it is fog.</summary>
    /// <param name="first">One stream.</param>
    /// <param name="firstMass">Its dry air, in any unit of mass or of mass per time.</param>
    /// <param name="second">The other stream, of the same pressure.</param>
    /// <param name="secondMass">Its dry air, in the same unit.</param>
    public static MoistAir? Mix(MoistAir first, double firstMass, MoistAir second, double secondMass)
    {
        if (!(firstMass >= 0) || !(secondMass >= 0) || !(firstMass + secondMass > 0) || double.IsInfinity(firstMass + secondMass)) throw new ArgumentException("The masses are not below zero, and one is above it.");
        if (first.Pressure != second.Pressure) throw new ArgumentException("Both streams have the same pressure.");
        var part = secondMass / (firstMass + secondMass);
        var water = first.Water + (second.Water - first.Water) * part;
        var enthalpy = first.Enthalpy + (second.Enthalpy - first.Enthalpy) * part;
        var temperature = (enthalpy - 2.501 * water) / (1.006 + 0.00186 * water);
        return water > MostWater(temperature, first.Pressure) * 1.0001 ? null : Made(temperature, water, first.Pressure);
    }

    private static MoistAir Made(double temperature, double water, double pressure) => new(temperature, water, pressure);

    private static void Check(double temperature, double pressure)
    {
        if (!(temperature >= Lowest && temperature <= Highest)) throw new ArgumentOutOfRangeException(nameof(temperature), $"The temperature is from {Lowest} to {Highest} °C.");
        if (!(pressure >= 0.5 && pressure <= 2)) throw new ArgumentOutOfRangeException(nameof(pressure), "The pressure is absolute, from 0.5 to 2 bar.");
        if (SaturationPressure(temperature) > pressure * 0.95) throw new ArgumentOutOfRangeException(nameof(temperature), "Water nearly boils at this temperature and pressure.");
    }

    /// <summary>The usual pressure at a height above the sea in meters, in bar.</summary>
    public static double PressureAt(double altitude) => SeaLevel * Math.Pow(1 - 2.25577e-5 * altitude, 5.2559);

    /// <summary>The pressure of water vapor over water, or over ice below 0 °C, in bar.</summary>
    public static double SaturationPressure(double temperature)
    {
        var t = temperature + 273.15;
        return Math.Exp(temperature < 0
            ? -5.6745359e3 / t + 6.3925247 - 9.677843e-3 * t + 6.2215701e-7 * t * t + 2.0747825e-9 * t * t * t - 9.484024e-13 * t * t * t * t + 4.1635019 * Math.Log(t)
            : -5.8002206e3 / t + 1.3914993 - 4.8640239e-2 * t + 4.1764768e-5 * t * t - 1.4452093e-8 * t * t * t + 6.5459673 * Math.Log(t)) / 1e5;
    }

    private static double WaterOf(double vaporPressure, double pressure) => vaporPressure < pressure ? 1000 * Ratio * vaporPressure / (pressure - vaporPressure) : double.PositiveInfinity;

    /// <summary>The water that air can hold, in g/kg of dry air.</summary>
    public static double MostWater(double temperature, double pressure = SeaLevel) => WaterOf(SaturationPressure(temperature), pressure);

    /// <summary>The water of air whose wet thermometer shows this. Below 0 °C there is ice on it.</summary>
    internal static double WaterAt(double temperature, double wetBulb, double pressure)
    {
        var most = MostWater(wetBulb, pressure) / 1000;
        return 1000 * (wetBulb >= 0 ? ((2501 - 2.326 * wetBulb) * most - 1.006 * (temperature - wetBulb)) / (2501 + 1.86 * temperature - 4.186 * wetBulb)
            : ((2830 - 0.24 * wetBulb) * most - 1.006 * (temperature - wetBulb)) / (2830 + 1.86 * temperature - 2.1 * wetBulb));
    }

    /// <summary>The pressure of the vapor alone, in bar.</summary>
    public double VaporPressure => Pressure * Water / (1000 * Ratio + Water);
    /// <summary>Relative humidity in percent.</summary>
    public double Humidity => Math.Min(VaporPressure / SaturationPressure(Temperature) * 100, 100);
    /// <summary>In kJ for each kilogram of dry air, from dry air and liquid water of 0 °C.</summary>
    public double Enthalpy => 1.006 * Temperature + Water / 1000 * (2501 + 1.86 * Temperature);
    /// <summary>In cubic meters for each kilogram of dry air.</summary>
    public double Volume => 0.287042 * (Temperature + 273.15) * (1 + 1.607858 * Water / 1000) / (Pressure * 100);
    /// <summary>In °C: a colder surface gets wet, or frosted. NaN for air so dry that it is below -100 °C.</summary>
    public double DewPoint => VaporPressure is var pressure && pressure <= SaturationPressure(-100) ? double.NaN : Find(-100, Temperature, t => SaturationPressure(t) - pressure);
    /// <summary>What a wet thermometer shows, in °C.</summary>
    public double WetBulb => Find(-100, Temperature, t => WaterAt(Temperature, t, Pressure) - Water);

    /// <summary>Where a rising function is zero.</summary>
    private static double Find(double low, double high, Func<double, double> of)
    {
        for (var i = 0; i < 50; i++)
        {
            var middle = (low + high) / 2;
            if (of(middle) < 0) low = middle; else high = middle;
        }
        return (low + high) / 2;
    }
}
