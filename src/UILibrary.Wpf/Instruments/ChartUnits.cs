using System.Globalization;

namespace UILibrary.Wpf.Instruments;

/// <summary>The units that a refrigeration or air chart shows. What the app gives it is always in °C, bar, kJ/kg and g/kg.</summary>
public enum ChartUnits
{
    Metric,
    /// <summary>°F, psia, Btu/lb and grains of water per pound.</summary>
    UnitedStates,
}

/// <summary>Works out what is shown, and its texts.</summary>
internal sealed class UnitTexts
{
    private const double BtuPerPound = 1 / 2.326;

    public static readonly UnitTexts Metric = new(), UnitedStates = new()
    {
        Degree = "°F", Pressure = "psia", Enthalpy = "Btu/lb", Entropy = "Btu/(lb·°F)", Water = "gr/lb", Difference = "°F",
        PressureFactor = 14.503774, EnthalpyFactor = BtuPerPound, EntropyFactor = BtuPerPound / 1.8, WaterFactor = 7, DegreeFactor = 1.8, DegreeOffset = 32,
        // Tables in °F count the heat of dry air from 0 °F, and not from 0 °C.
        AirOffset = 1.006 / 1.8 * 32 * BtuPerPound, IsothermStep = 40, IsothermFrom = -80, IsothermTo = 400,
    };

    public static UnitTexts Of(ChartUnits units) => units == ChartUnits.UnitedStates ? UnitedStates : Metric;

    public string Degree { get; private init; } = "°C";
    public string Pressure { get; private init; } = "bar";
    public string Enthalpy { get; private init; } = "kJ/kg";
    public string Entropy { get; private init; } = "kJ/(kg·K)";
    public string Water { get; private init; } = "g/kg";
    public string Difference { get; private init; } = "K";
    public double PressureFactor { get; private init; } = 1;
    public double EnthalpyFactor { get; private init; } = 1;
    public double EntropyFactor { get; private init; } = 1;
    public double WaterFactor { get; private init; } = 1;
    public double DegreeFactor { get; private init; } = 1;
    public double DegreeOffset { get; private init; }
    public double AirOffset { get; private init; }
    public int IsothermStep { get; private init; } = 20;
    public int IsothermFrom { get; private init; } = -60;
    public int IsothermTo { get; private init; } = 200;

    private static string One(double value) => value.ToString("0.0", CultureInfo.CurrentCulture);
    public string DegreeText(double celsius) => $"{One(celsius * DegreeFactor + DegreeOffset)} {Degree}";
    public string DifferenceText(double kelvin) => $"{One(kelvin * DegreeFactor)} {Difference}";
    public double Celsius(double shown) => (shown - DegreeOffset) / DegreeFactor;
    public string PressureText(double bar) => $"{(bar * PressureFactor).ToString(bar * PressureFactor < 10 ? "0.00" : "0.0", CultureInfo.CurrentCulture)} {Pressure}";
    public string EnthalpyText(double value) => $"{One(value * EnthalpyFactor)} {Enthalpy}";
    public string EntropyText(double value) => $"{(value * EntropyFactor).ToString("0.000", CultureInfo.CurrentCulture)} {Entropy}";
    public string AirEnthalpyText(double value) => $"{One(value * EnthalpyFactor + AirOffset)} {Enthalpy}";
}
