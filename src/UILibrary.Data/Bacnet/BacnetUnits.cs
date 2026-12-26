namespace UILibrary.Data.Bacnet;

/// <summary>How the unit numbers of the standard are written. Those that are rare in cooling, heating and air are missing.</summary>
internal static class BacnetUnits
{
    private static readonly Dictionary<int, string> Texts = new()
    {
        [0] = "m²", [1] = "ft²", [2] = "mA", [3] = "A", [4] = "Ω", [5] = "V", [6] = "kV", [7] = "MV", [8] = "VA", [9] = "kVA", [10] = "MVA", [11] = "var",
        [12] = "kvar", [13] = "Mvar", [14] = "°", [16] = "J", [17] = "kJ", [18] = "Wh", [19] = "kWh", [20] = "Btu", [21] = "therm", [22] = "ton·h", [23] = "J/kg",
        [24] = "Btu/lb", [25] = "1/h", [26] = "1/min", [27] = "Hz", [28] = "g/kg", [29] = "% RH", [30] = "mm", [31] = "m", [32] = "in", [33] = "ft", [34] = "W/ft²",
        [35] = "W/m²", [36] = "lm", [37] = "lx", [38] = "fc", [39] = "kg", [40] = "lb", [41] = "t", [42] = "kg/s", [43] = "kg/min", [44] = "kg/h", [45] = "lb/min",
        [46] = "lb/h", [47] = "W", [48] = "kW", [49] = "MW", [50] = "Btu/h", [51] = "hp", [52] = "TR", [53] = "Pa", [54] = "kPa", [55] = "bar", [56] = "psi",
        [57] = "cmH₂O", [58] = "inH₂O", [59] = "mmHg", [60] = "cmHg", [61] = "inHg", [62] = "°C", [63] = "K", [64] = "°F", [67] = "yr", [68] = "mo", [69] = "wk", [70] = "d",
        [71] = "h", [72] = "min", [73] = "s", [74] = "m/s", [75] = "km/h", [76] = "ft/s", [77] = "ft/min", [78] = "mph", [79] = "ft³", [80] = "m³", [82] = "L",
        [83] = "gal", [84] = "cfm", [85] = "m³/s", [87] = "L/s", [88] = "L/min", [89] = "gpm", [90] = "°", [96] = "ppm", [97] = "ppb", [98] = "%", [99] = "%/s",
        [100] = "1/min", [101] = "1/s", [104] = "rpm", [116] = "cm²", [117] = "Btu/lb", [118] = "cm", [119] = "lb/s", [120] = "°F", [121] = "K", [122] = "kΩ", [123] = "MΩ",
        [124] = "mV", [125] = "kJ/kg", [126] = "MJ", [129] = "kHz", [130] = "MHz", [131] = "1/h", [132] = "mW", [133] = "hPa", [134] = "mbar", [135] = "m³/h",
        [136] = "L/h", [146] = "MWh", [149] = "kJ/kg", [159] = "ms", [193] = "km", [194] = "µm", [195] = "g", [196] = "mg", [199] = "dB",
    };

    public static string? Text(int number) => Texts.GetValueOrDefault(number);
}
