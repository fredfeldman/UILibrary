using System.Globalization;
using System.IO;
using System.Windows;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class RefrigerantTests
{
    private sealed record Check(string Name, double P, double T, double H, double S, string Kind);

    // Calculated by CoolProp for places that are not in the tables.
    private static readonly Check[] Checks = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Refrigerants.csv")).Skip(1).Select(l => l.Split(','))
        .Select(c => new Check(c[0], N(c[1]), N(c[2]), N(c[3]), N(c[4]), c[5])).ToArray();
    private static double N(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    public static TheoryData<string> Names => new(Refrigerant.All.Select(r => r.Name));

    [Theory, MemberData(nameof(Names))]
    public void The_tables_agree_with_the_equations(string name)
    {
        var refrigerant = Refrigerant.Get(name);
        var checks = Checks.Where(c => c.Name == name).ToArray();
        Assert.True(checks.Length > 75);
        // The heat of evaporation, to which an error in enthalpy is small or not.
        var latent = refrigerant.VaporEnthalpy(refrigerant.DewPressure(0), -100) - refrigerant.LiquidEnthalpy(refrigerant.BubblePressure(0), 100);
        var wrong = new List<string>();
        void Compare(Check c, string what, double wanted, double got, double most) { if (!(Math.Abs(wanted - got) <= most)) wrong.Add($"{c.Kind} {c.P:0.##} bar {c.T:0.#} °C {what}: {wanted:0.###}, table {got:0.###}"); }
        foreach (var c in checks)
        {
            var isNearCritical = Math.Abs(c.P / refrigerant.CriticalPressure - 1) < 0.25;
            var (h, t, s) = isNearCritical ? (0.015, 1.0, 0.02) : (0.004, 0.3, 0.006);
            if (c.Kind == "single")
            {
                var isVapor = c.P > refrigerant.CriticalPressure || c.T > refrigerant.DewTemperature(c.P);
                Compare(c, "h", c.H, isVapor ? refrigerant.VaporEnthalpy(c.P, c.T) : refrigerant.LiquidEnthalpy(c.P, c.T), latent * h);
                Compare(c, "T", c.T, refrigerant.Temperature(c.P, c.H), t);
                Compare(c, "h(s)", c.H, refrigerant.EnthalpyAtEntropy(c.P, c.S), latent * h * 1.5);
            }
            else
            {
                var isDew = c.Kind == "dew";
                Compare(c, "T", c.T, isDew ? refrigerant.DewTemperature(c.P) : refrigerant.BubbleTemperature(c.P), 0.1);
                Compare(c, "p", c.P, isDew ? refrigerant.DewPressure(c.T) : refrigerant.BubblePressure(c.T), c.P * 0.003);
                Compare(c, "h", c.H, isDew ? refrigerant.VaporEnthalpy(c.P, -100) : refrigerant.LiquidEnthalpy(c.P, 300), latent * h);
            }
            Compare(c, "s", c.S, refrigerant.Entropy(c.P, c.H), latent / 273 * s * 2);
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} wrong:\n" + string.Join("\n", wrong.Take(12)));
    }

    [Theory]
    // Well-known numbers from outside CoolProp: the normal boiling points and critical points in ASHRAE Standard 34 and data sheets.
    [InlineData("R134a", -26.1, 101.1)]
    [InlineData("R717", -33.3, 132.4)]
    [InlineData("R290", -42.1, 96.7)]
    [InlineData("R600a", -11.7, 134.7)]
    [InlineData("R32", -51.7, 78.1)]
    [InlineData("R1234yf", -29.5, 94.7)]
    [InlineData("R404A", -46.2, 72.1)]
    public void Boiling_and_critical_points_are_the_known_ones(string name, double boiling, double critical)
    {
        var refrigerant = Refrigerant.Get(name);
        Assert.Equal(boiling, refrigerant.BubbleTemperature(1.01325), 0.5);
        Assert.Equal(critical, refrigerant.CriticalTemperature, 0.5);
    }

    [Fact]
    public void A_refrigerant_is_found_by_name_and_tells_what_it_does_not_know()
    {
        Assert.Same(Refrigerant.Get("R744"), Refrigerant.Get(" r744 "));
        Assert.Contains("R290", Assert.Throws<ArgumentException>(() => Refrigerant.Get("R999")).Message);
        Assert.Equal(18, Refrigerant.All.Count);
        var r744 = Refrigerant.Get("R744");
        foreach (var number in new[] { r744.BubbleTemperature(80), r744.DewPressure(40), r744.Temperature(1000, 300), r744.Temperature(20, 9999), r744.VaporEnthalpy(double.NaN, 5), r744.VaporEnthalpy(20, double.NaN), r744.EnthalpyAtEntropy(20, 99), r744.Quality(80, 300) })
            Assert.True(double.IsNaN(number));
        // R407C evaporates over several degrees.
        var glide = Refrigerant.Get("R407C");
        Assert.InRange(glide.DewTemperature(5) - glide.BubbleTemperature(5), 4, 8);
        Assert.Equal(0.25, glide.Quality(5, 0.75 * glide.LiquidEnthalpy(5, 99) + 0.25 * glide.VaporEnthalpy(5, -99)), 9);
    }

    [Theory, MemberData(nameof(Names))]
    public void Lines_of_equal_temperature_have_no_jumps(string name)
    {
        var refrigerant = Refrigerant.Get(name);
        var width = refrigerant.Levels.Max(l => l.Vapor) - refrigerant.Levels[0].Liquid;
        for (var t = -60; t <= 200; t += 20)
        {
            var points = UiPressureEnthalpyDiagram.Isotherm(refrigerant, t).ToList();
            for (var i = 1; i < points.Count; i++)
            {
                Assert.True(points[i].Pressure >= points[i - 1].Pressure * 0.9999, $"{t} °C goes back at {points[i].Pressure} bar");
                // Only across the dome, and a little when the liquid gets denser, does it go far.
                if (points[i].Pressure > refrigerant.CriticalPressure || points[i].Pressure < refrigerant.DewPressure(t) * 0.999)
                    Assert.True(Math.Abs(points[i].Enthalpy - points[i - 1].Enthalpy) < width * (t > refrigerant.CriticalTemperature - 8 && t < refrigerant.CriticalTemperature + 25 ? 0.3 : 0.12), $"{t} °C jumps at {points[i].Pressure:0.#} bar from {points[i - 1].Enthalpy:0} to {points[i].Enthalpy:0}");
            }
        }
    }

    [Fact]
    public void A_cycle_is_worked_out_from_what_is_measured()
    {
        var r = Refrigerant.Get("R134a");
        double low = r.DewPressure(-10), high = r.BubblePressure(40);
        var ideal = new RefrigerationCycle(r, low, high, -5, 35);
        Assert.True(ideal.IsValid);
        Assert.Equal((5.0, 5.0, 1.0), (Math.Round(ideal.Superheat, 6), Math.Round(ideal.Subcooling, 6), ideal.IsentropicEfficiency));
        Assert.Equal(r.Entropy(low, ideal.Points[0].Enthalpy), r.Entropy(high, ideal.Points[1].Enthalpy), 3);
        Assert.InRange(ideal.Cop, 4, 4.8); // Carnot has 5.26
        Assert.Equal(ideal.Points[2].Enthalpy, ideal.Points[3].Enthalpy);
        var real = new RefrigerationCycle(r, low, high, -5, 35, 65);
        Assert.InRange(real.IsentropicEfficiency, 0.6, 0.95);
        Assert.True(real.Cop < ideal.Cop);

        var gasCooler = new RefrigerationCycle(Refrigerant.Get("R744"), 26.5, 90, 0, 35, 100);
        Assert.True(gasCooler.IsValid && double.IsNaN(gasCooler.Subcooling));

        Assert.False(new RefrigerationCycle(r, high, low, -5, 35).IsValid);
        Assert.False(new RefrigerationCycle(r, low, high, double.NaN, 35).IsValid);
        Assert.False(new RefrigerationCycle(r, low, 900, -5, 35).IsValid);
        Assert.False(new RefrigerationCycle(r, low, high, 60, 35, 45).IsValid);
        Assert.True(double.IsNaN(new RefrigerationCycle(r, low, 900, -5, 35).Cop));
    }

    [Fact]
    public void The_diagram_shows_the_cycle_of_its_refrigerant() => Wpf.Run(window =>
    {
        var diagram = new UiPressureEnthalpyDiagram { Width = 700, Height = 420 };
        window.Content = diagram;
        Wpf.Settle();
        Assert.Equal("No refrigerant", diagram.Description);
        foreach (var refrigerant in Refrigerant.All)
        {
            diagram.Refrigerant = refrigerant;
            Wpf.Settle();
            Assert.Equal(refrigerant.Name + ", no cycle", diagram.Description);
        }
        var r = Refrigerant.Get("R290");
        diagram.Cycle = new(r, 3.45, 13.7, -2, 35, 65);
        Assert.EndsWith("no cycle", diagram.Description); // another refrigerant
        diagram.Refrigerant = null;
        Wpf.Settle();
        Assert.StartsWith("R290, 3.45 bar to 13.7 bar, superheat 8.", diagram.Description);
        // Equal factors of pressure are equal distances.
        Assert.Equal(diagram.YOf(2) - diagram.YOf(4), diagram.YOf(10) - diagram.YOf(20), 6);
        foreach (var (width, height) in new[] { (0.0, 0.0), (60, 60), (30, 400), (400, 30), (900, 700) })
        {
            (diagram.Width, diagram.Height, diagram.Minimum, diagram.Maximum) = (width, height, height > 60 ? 5 : double.NaN, height > 60 ? 1 : double.NaN);
            Wpf.Settle();
        }
        Assert.Same(r, System.ComponentModel.TypeDescriptor.GetConverter(typeof(Refrigerant)).ConvertFromString("R290")); // as in XAML
    });
}
