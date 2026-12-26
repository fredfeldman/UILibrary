using System.Windows;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// The temperature of one side of a heat exchanger on its way through, over the share of the heat, from 0 at its own inlet to 1 at its outlet. It assumes that the pressure stays the same.
/// </summary>
public sealed class HeatStream
{
    /// <param name="points">X is the share of the heat, from 0 to 1, each one larger than the last. Y is the temperature in °C.</param>
    public HeatStream(string name, IEnumerable<Point> points)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, Points) = (name, [.. points]);
        if (Points.Count < 2 || Points[0].X != 0 || Points[^1].X != 1 || Points.Zip(Points.Skip(1)).Any(p => !(p.Second.X > p.First.X)))
            throw new ArgumentException("The points go from a share of 0 to 1, each one larger than the last.", nameof(points));
    }

    /// <summary>A side that neither boils nor condenses, such as water, brine or dry air. An outlet like the inlet is a steady temperature.</summary>
    public HeatStream(string name, double inlet, double outlet) : this(name, [new(0, inlet), new(1, outlet)]) { }

    public string Name { get; }
    public IReadOnlyList<Point> Points { get; }
    public double Inlet => Points[0].Y;
    public double Outlet => Points[^1].Y;
    public bool HasSignal => Points.All(p => double.IsFinite(p.Y));

    /// <summary>A refrigerant between two enthalpies in kJ/kg, at an absolute pressure in bar. It takes the steady or gliding temperature of boiling and condensing from the tables.</summary>
    public static HeatStream OfRefrigerant(string name, Refrigerant refrigerant, double pressure, double inletEnthalpy, double outletEnthalpy)
    {
        ArgumentNullException.ThrowIfNull(refrigerant);
        var way = outletEnthalpy - inletEnthalpy;
        if (!double.IsFinite(way) || way == 0) return new(name, double.NaN, double.NaN);
        var shares = Enumerable.Range(0, 41).Select(i => i / 40.0).ToList();
        // The corners at the ends of boiling and condensing.
        foreach (var corner in new[] { refrigerant.LiquidEnthalpy(pressure, refrigerant.BubbleTemperature(pressure)), refrigerant.VaporEnthalpy(pressure, refrigerant.DewTemperature(pressure)) })
            if ((corner - inletEnthalpy) / way is > 0 and < 1 and var share) shares.Add(share);
        return new(name, shares.Order().Distinct().Select(s => new Point(s, refrigerant.Temperature(pressure, inletEnthalpy + way * s))));
    }

    /// <summary>The refrigerant in the evaporator, with the suction line, from a cycle.</summary>
    public static HeatStream Evaporating(string name, RefrigerationCycle cycle) => OfRefrigerant(name, cycle.Refrigerant, cycle.Points[0].Pressure, cycle.Points[3].Enthalpy, cycle.Points[0].Enthalpy);
    /// <summary>The refrigerant in the condenser or gas cooler, from a cycle.</summary>
    public static HeatStream Condensing(string name, RefrigerationCycle cycle) => OfRefrigerant(name, cycle.Refrigerant, cycle.Points[1].Pressure, cycle.Points[1].Enthalpy, cycle.Points[2].Enthalpy);

    /// <summary>The temperature at a share of the heat.</summary>
    public double At(double share)
    {
        if (!double.IsFinite(share)) return double.NaN;
        var i = 1;
        while (i < Points.Count - 1 && Points[i].X < share) i++;
        var (a, b) = (Points[i - 1], Points[i]);
        return b.X > a.X ? a.Y + (b.Y - a.Y) * Math.Clamp((share - a.X) / (b.X - a.X), 0, 1) : b.Y;
    }
}

public enum HeatFlow
{
    /// <summary>The two sides go against each other. The best use of the surface.</summary>
    Counter,
    /// <summary>Both go in at the same end.</summary>
    Parallel,
}

/// <summary>A place in a heat exchanger. The share of the heat counts from the inlet of the hot side.</summary>
public readonly record struct HeatPoint(double Share, double Hot, double Cold)
{
    /// <summary>In kelvin. Heat only goes over where it is above zero.</summary>
    public double Difference => Hot - Cold;
}

/// <summary>What the two sides of a heat exchanger do together.</summary>
public sealed class HeatExchange
{
    public HeatExchange(HeatStream hot, HeatStream cold, HeatFlow flow = HeatFlow.Counter)
    {
        ArgumentNullException.ThrowIfNull(hot);
        ArgumentNullException.ThrowIfNull(cold);
        (Hot, Cold, Flow) = (hot, cold, flow);
        Points = [.. hot.Points.Select(p => p.X).Concat(cold.Points.Select(p => Turned(p.X))).Order().Distinct().Select(At)];
        HasSignal = hot.HasSignal && cold.HasSignal;
        Pinch = HasSignal ? Points.MinBy(p => p.Difference) : new(double.NaN, double.NaN, double.NaN);
        IsPossible = HasSignal && Pinch.Difference > 0;
        MeanDifference = IsPossible ? 1 / Points.Zip(Points.Skip(1)).Sum(p => (p.Second.Share - p.First.Share) / LogMean(p.First.Difference, p.Second.Difference)) : double.NaN;
    }

    public HeatStream Hot { get; }
    public HeatStream Cold { get; }
    public HeatFlow Flow { get; }
    /// <summary>The corners of both sides, from the inlet of the hot side to its outlet. Between them the lines are straight.</summary>
    public IReadOnlyList<HeatPoint> Points { get; }
    public bool HasSignal { get; }
    /// <summary>False when the cold side would be as warm as the hot one somewhere. Then a sensor is wrong, or the flow goes the other way.</summary>
    public bool IsPossible { get; }
    /// <summary>Where the two come closest.</summary>
    public HeatPoint Pinch { get; }
    /// <summary>
    /// The mean temperature difference in kelvin, for a surface that is equally good everywhere. For two straight lines it is the logarithmic mean. With boiling or condensing it is right too, because it is worked out part by part.
    /// </summary>
    public double MeanDifference { get; }

    private double Turned(double share) => Flow == HeatFlow.Counter ? 1 - share : share;
    public HeatPoint At(double share) => new(share, Hot.At(share), Cold.At(Turned(share)));

    /// <summary>What the surface is worth in kW/K, for the heat in kW that goes over. When it falls over the months at a like load, the surface may be dirty.</summary>
    public double Conductance(double heat) => heat / MeanDifference;

    /// <summary>The logarithmic mean of two differences above zero.</summary>
    public static double LogMean(double a, double b) => !(a > 0 && b > 0) ? double.NaN : Math.Abs(a - b) < 1e-6 * Math.Max(a, b) ? (a + b) / 2 : (a - b) / Math.Log(a / b);
}
