using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// The properties of a refrigerant, from tables. Pressures are absolute, in bar; temperatures in °C; enthalpy in kJ/kg and entropy in kJ/(kg·K), 200 and 1 for saturated liquid at 0 °C.
/// Outside the tables the answer is NaN. Good for showing and checking, not for the design of pressure equipment.
/// </summary>
[TypeConverter(typeof(Converter))]
public sealed class Refrigerant
{
    /// <summary>One pressure: temperature and entropy at places from the dome to the ends of the table.</summary>
    internal sealed class Level
    {
        public double Pressure, Coldest, Liquid, Vapor, Hottest; // the last four are enthalpies
        public required double[] LiquidT, LiquidS, VaporT, VaporS;

        public static Level Between(Level a, Level b, double part)
        {
            double Mix(double x, double y) => x + (y - x) * part;
            double[] All(double[] x, double[] y) => x.Zip(y, Mix).ToArray();
            return new()
            {
                Pressure = a.Pressure * Math.Pow(b.Pressure / a.Pressure, part), Coldest = Mix(a.Coldest, b.Coldest), Liquid = Mix(a.Liquid, b.Liquid), Vapor = Mix(a.Vapor, b.Vapor), Hottest = Mix(a.Hottest, b.Hottest),
                LiquidT = All(a.LiquidT, b.LiquidT), LiquidS = All(a.LiquidS, b.LiquidS), VaporT = All(a.VaporT, b.VaporT), VaporS = All(a.VaporS, b.VaporS),
            };
        }

        /// <summary>Temperature or entropy at an enthalpy.</summary>
        public double At(double h, bool isEntropy)
        {
            var (liquid, vapor) = isEntropy ? (LiquidS, VaporS) : (LiquidT, VaporT);
            if (h < Liquid) return Side(liquid, Liquid, Coldest);
            if (h > Vapor) return Side(vapor, Vapor, Hottest);
            // Wet: liquid and vapor in their shares.
            return Vapor > Liquid ? liquid[0] + (vapor[0] - liquid[0]) * (h - Liquid) / (Vapor - Liquid) : liquid[0];

            double Side(double[] values, double near, double far)
            {
                if (Math.Abs(h - near) < 0.05) return values[0]; // on the dome, but for rounding
                var x = (h - near) / (far - near);
                if (!(x <= 1 + 1e-9)) return double.NaN;
                var i = 1;
                while (i < values.Length - 1 && Steps[i] < x) i++;
                return values[i - 1] + (values[i] - values[i - 1]) * (x - Steps[i - 1]) / (Steps[i] - Steps[i - 1]);
            }
        }

        /// <summary>The enthalpy on one side of the dome where temperature or entropy has a value. NaN beyond the table.</summary>
        public double Find(double value, bool isEntropy, bool isVapor)
        {
            var values = isVapor ? isEntropy ? VaporS : VaporT : isEntropy ? LiquidS : LiquidT;
            var (near, far) = isVapor ? (Vapor, Hottest) : (Liquid, Coldest);
            var sign = isVapor ? 1 : -1;
            if (value * sign < values[0] * sign) return double.NaN;
            for (var i = 1; i < values.Length; i++)
                if (value * sign <= values[i] * sign)
                    return near + (far - near) * (values[i] == values[i - 1] ? Steps[i] : Steps[i - 1] + (Steps[i] - Steps[i - 1]) * (value - values[i - 1]) / (values[i] - values[i - 1]));
            return double.NaN;
        }
    }

    private static double[] Steps = [];
    private static readonly Lazy<IReadOnlyList<Refrigerant>> Loaded = new(Load);
    private readonly Level[] _levels;
    private Level? _last;

    private Refrigerant(string name, double criticalPressure, double criticalTemperature, Level[] levels) =>
        (Name, CriticalPressure, CriticalTemperature, _levels) = (name, criticalPressure, criticalTemperature, levels);

    /// <summary>All that are built in.</summary>
    public static IReadOnlyList<Refrigerant> All => Loaded.Value;

    /// <param name="name">Such as "R744". Capitals do not matter.</param>
    /// <exception cref="ArgumentException">It is not built in.</exception>
    public static Refrigerant Get(string name) => All.FirstOrDefault(r => r.Name.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"There is no data for the refrigerant '{name}'. There is for {string.Join(", ", All.Select(r => r.Name))}.");

    public string Name { get; }
    public double CriticalPressure { get; }
    public double CriticalTemperature { get; }
    public double LowestPressure => _levels[0].Pressure;
    public double HighestPressure => _levels[^1].Pressure;
    internal IReadOnlyList<Level> Levels => _levels;
    public override string ToString() => Name;

    private static IReadOnlyList<Refrigerant> Load()
    {
        using var file = typeof(Refrigerant).Assembly.GetManifestResourceStream("Refrigerants.bin")!;
        using var reader = new BinaryReader(new GZipStream(file, CompressionMode.Decompress));
        int count = reader.ReadInt32(), levels = reader.ReadInt32(), nodes = reader.ReadInt32();
        Steps = Enumerable.Range(0, nodes).Select(i => Math.Pow(i / (nodes - 1.0), 1.5)).ToArray();
        double[] Row() => Enumerable.Range(0, nodes).Select(_ => (double)reader.ReadSingle()).ToArray();
        return Enumerable.Range(0, count).Select(_ => new Refrigerant(reader.ReadString(), reader.ReadSingle(), reader.ReadSingle(), Enumerable.Range(0, levels).Select(_ => new Level
        {
            Pressure = reader.ReadSingle(), Coldest = reader.ReadSingle(), Liquid = reader.ReadSingle(), Vapor = reader.ReadSingle(), Hottest = reader.ReadSingle(),
            LiquidT = Row(), LiquidS = Row(), VaporT = Row(), VaporS = Row(),
        }).ToArray())).ToArray();
    }

    internal Level? At(double pressure)
    {
        if (_last is { } last && last.Pressure == pressure) return last;
        if (!(pressure >= LowestPressure && pressure <= HighestPressure)) return null;
        var i = 1;
        while (i < _levels.Length - 1 && _levels[i].Pressure < pressure) i++;
        var level = Level.Between(_levels[i - 1], _levels[i], Math.Log(pressure / _levels[i - 1].Pressure) / Math.Log(_levels[i].Pressure / _levels[i - 1].Pressure));
        level.Pressure = pressure;
        return _last = level;
    }

    private Level? Below(double pressure) => pressure <= CriticalPressure ? At(pressure) : null;

    /// <summary>Where the first vapor bubble forms. For a blend this is below the <see cref="DewTemperature"/>. NaN above the critical pressure.</summary>
    public double BubbleTemperature(double pressure) => Below(pressure)?.LiquidT[0] ?? double.NaN;
    /// <summary>Where the last liquid is gone.</summary>
    public double DewTemperature(double pressure) => Below(pressure)?.VaporT[0] ?? double.NaN;
    public double BubblePressure(double temperature) => Pressure(temperature, l => l.LiquidT[0]);
    public double DewPressure(double temperature) => Pressure(temperature, l => l.VaporT[0]);

    private double Pressure(double temperature, Func<Level, double> of)
    {
        for (var i = 1; i < _levels.Length && _levels[i].Pressure <= CriticalPressure * 1.0001; i++)
            if (of(_levels[i - 1]) <= temperature && temperature <= of(_levels[i]))
                return _levels[i - 1].Pressure * Math.Pow(_levels[i].Pressure / _levels[i - 1].Pressure, (temperature - of(_levels[i - 1])) / (of(_levels[i]) - of(_levels[i - 1])));
        return double.NaN;
    }

    /// <summary>Enthalpy of vapor. A temperature below the dew point gives that of the dew point, so that a sensor that is a little wrong makes no liquid.</summary>
    public double VaporEnthalpy(double pressure, double temperature) => Enthalpy(pressure, temperature, true);
    /// <summary>Enthalpy of liquid. A temperature above the bubble point gives that of the bubble point. Above the critical pressure it is the same as <see cref="VaporEnthalpy"/>.</summary>
    public double LiquidEnthalpy(double pressure, double temperature) => Enthalpy(pressure, temperature, false);

    private double Enthalpy(double pressure, double temperature, bool isVapor)
    {
        if (At(pressure) is not { } level || !double.IsFinite(temperature)) return double.NaN;
        var middle = isVapor ? level.VaporT[0] : level.LiquidT[0];
        // There is no dome above the critical pressure, only one curve.
        if (pressure > CriticalPressure) return level.Find(temperature, false, temperature >= middle);
        if (isVapor ? temperature <= middle : temperature >= middle) return isVapor ? level.Vapor : level.Liquid;
        return level.Find(temperature, false, isVapor);
    }

    public double Temperature(double pressure, double enthalpy) => At(pressure)?.At(enthalpy, false) ?? double.NaN;
    public double Entropy(double pressure, double enthalpy) => At(pressure)?.At(enthalpy, true) ?? double.NaN;
    /// <summary>The share of vapor, from 0 to 1. NaN when it is not wet.</summary>
    public double Quality(double pressure, double enthalpy) => Below(pressure) is { } l && l.Vapor > l.Liquid && enthalpy >= l.Liquid && enthalpy <= l.Vapor ? (enthalpy - l.Liquid) / (l.Vapor - l.Liquid) : double.NaN;

    /// <summary>The enthalpy at a pressure and an entropy, such as after a compression without losses.</summary>
    public double EnthalpyAtEntropy(double pressure, double entropy)
    {
        if (At(pressure) is not { } level) return double.NaN;
        double liquid = level.LiquidS[0], vapor = level.VaporS[0];
        if (entropy < liquid) return level.Find(entropy, true, false);
        if (entropy >= vapor) return level.Find(entropy, true, true);
        return level.Liquid + (level.Vapor - level.Liquid) * (entropy - liquid) / (vapor - liquid);
    }

    private sealed class Converter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string);
        public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => Get((string)value);
    }
}

/// <summary>A corner of a <see cref="RefrigerationCycle"/>. The pressure is absolute, in bar.</summary>
public readonly record struct CyclePoint(string Name, double Enthalpy, double Pressure);

/// <summary>A simple refrigeration cycle with one compressor stage, from what a controller measures: evaporator, compressor, condenser or gas cooler, valve.</summary>
public sealed class RefrigerationCycle
{
    /// <param name="refrigerant">What is in it.</param>
    /// <param name="evaporatingPressure">Absolute, in bar. Add 1.013 to that of a gauge.</param>
    /// <param name="condensingPressure">Absolute, in bar. That of the gas cooler when it is above the critical pressure.</param>
    /// <param name="suctionTemperature">Before the compressor.</param>
    /// <param name="liquidTemperature">Before the valve.</param>
    /// <param name="dischargeTemperature">After the compressor. Left out, the compression has no losses.</param>
    public RefrigerationCycle(Refrigerant refrigerant, double evaporatingPressure, double condensingPressure, double suctionTemperature, double liquidTemperature, double? dischargeTemperature = null)
    {
        ArgumentNullException.ThrowIfNull(refrigerant);
        Refrigerant = refrigerant;
        var suction = refrigerant.VaporEnthalpy(evaporatingPressure, suctionTemperature);
        _ideal = refrigerant.EnthalpyAtEntropy(condensingPressure, refrigerant.Entropy(evaporatingPressure, suction));
        var discharge = dischargeTemperature is { } measured ? refrigerant.VaporEnthalpy(condensingPressure, measured) : _ideal;
        var liquid = refrigerant.LiquidEnthalpy(condensingPressure, liquidTemperature);
        Points = [new(UiTexts.Get("Suction"), suction, evaporatingPressure), new(UiTexts.Get("Discharge"), discharge, condensingPressure), new(UiTexts.Get("Before the valve"), liquid, condensingPressure), new(UiTexts.Get("After the valve"), liquid, evaporatingPressure)];
        Superheat = suctionTemperature - refrigerant.DewTemperature(evaporatingPressure);
        Subcooling = refrigerant.BubbleTemperature(condensingPressure) - liquidTemperature;
    }

    private readonly double _ideal;

    public Refrigerant Refrigerant { get; }
    public IReadOnlyList<CyclePoint> Points { get; }
    /// <summary>False when a pressure or a temperature is missing or outside the table, or when they do not fit together.</summary>
    public bool IsValid => Points.All(p => double.IsFinite(p.Enthalpy)) && Points[1].Pressure > Points[0].Pressure && Compression > 0 && Cooling > 0;
    /// <summary>In kelvin. Below 0 means that liquid may reach the compressor, or that a sensor is wrong.</summary>
    public double Superheat { get; }
    /// <summary>In kelvin. NaN above the critical pressure.</summary>
    public double Subcooling { get; }
    /// <summary>What a kilogram takes up in the evaporator and the suction line, in kJ.</summary>
    public double Cooling => Points[0].Enthalpy - Points[3].Enthalpy;
    /// <summary>What the compressor gives to a kilogram, in kJ.</summary>
    public double Compression => Points[1].Enthalpy - Points[0].Enthalpy;
    /// <summary>Cooling for each unit of compression, without motor losses, fans and pumps.</summary>
    public double Cop => IsValid ? Cooling / Compression : double.NaN;
    /// <summary>The compression without losses as a share of the real one. Above 1 cannot be, unless the compressor is cooled or a sensor is wrong.</summary>
    public double IsentropicEfficiency => IsValid ? (_ideal - Points[0].Enthalpy) / Compression : double.NaN;
}
