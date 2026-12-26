namespace UILibrary.Wpf.Instruments;

public enum ThermocoupleType { B, E, J, K, N, R, S, T }

/// <summary>
/// Voltage and temperature of thermocouples. The numbers are the reference functions on ITS-90 from NIST Standard Reference Database 60, which is NIST Monograph 175.
/// </summary>
public static class Thermocouple
{
    private sealed record Part(double From, double To, double[] Factors);

    // Millivolts for degrees Celsius, from the constant term up.
    private static readonly Dictionary<ThermocoupleType, Part[]> Parts = new()
    {
        [ThermocoupleType.B] =
        [
            new(0, 630.615, [0, -0.24650818346E-3, 0.59040421171E-5, -0.13257931636E-8, 0.15668291901E-11, -0.1694452924E-14, 0.62990347094E-18]),
            new(630.615, 1820, [-0.38938168621E1, 0.2857174747E-1, -0.84885104785E-4, 0.15785280164E-6, -0.16835344864E-9, 0.11109794013E-12, -0.44515431033E-16, 0.98975640821E-20, -0.93791330289E-24]),
        ],
        [ThermocoupleType.E] =
        [
            new(-270, 0, [0, 0.58665508708E-1, 0.45410977124E-4, -0.77998048686E-6, -0.25800160843E-7, -0.59452583057E-9, -0.93214058667E-11, -0.10287605534E-12, -0.80370123621E-15, -0.43979497391E-17, -0.16414776355E-19, -0.39673619516E-22, -0.55827328721E-25, -0.34657842013E-28]),
            new(0, 1000, [0, 0.5866550871E-1, 0.45032275582E-4, 0.28908407212E-7, -0.33056896652E-9, 0.6502440327E-12, -0.19197495504E-15, -0.12536600497E-17, 0.21489217569E-20, -0.14388041782E-23, 0.35960899481E-27]),
        ],
        [ThermocoupleType.J] =
        [
            new(-210, 760, [0, 0.50381187815E-1, 0.3047583693E-4, -0.8568106572E-7, 0.13228195295E-9, -0.17052958337E-12, 0.20948090697E-15, -0.12538395336E-18, 0.15631725697E-22]),
            new(760, 1200, [0.29645625681E3, -0.14976127786E1, 0.31787103924E-2, -0.31847686701E-5, 0.15720819004E-8, -0.30691369056E-12]),
        ],
        [ThermocoupleType.K] =
        [
            new(-270, 0, [0, 0.39450128025E-1, 0.23622373598E-4, -0.32858906784E-6, -0.49904828777E-8, -0.67509059173E-10, -0.57410327428E-12, -0.31088872894E-14, -0.10451609365E-16, -0.19889266878E-19, -0.16322697486E-22]),
            new(0, 1372, [-0.17600413686E-1, 0.38921204975E-1, 0.18558770032E-4, -0.99457592874E-7, 0.31840945719E-9, -0.56072844889E-12, 0.56075059059E-15, -0.32020720003E-18, 0.97151147152E-22, -0.12104721275E-25]),
        ],
        [ThermocoupleType.N] =
        [
            new(-270, 0, [0, 0.26159105962E-1, 0.10957484228E-4, -0.93841111554E-7, -0.46412039759E-10, -0.26303357716E-11, -0.22653438003E-13, -0.76089300791E-16, -0.93419667835E-19]),
            new(0, 1300, [0, 0.25929394601E-1, 0.1571014188E-4, 0.43825627237E-7, -0.25261169794E-9, 0.64311819339E-12, -0.10063471519E-14, 0.99745338992E-18, -0.60863245607E-21, 0.20849229339E-24, -0.30682196151E-28]),
        ],
        [ThermocoupleType.R] =
        [
            new(-50, 1064.18, [0, 0.528961729765E-2, 0.139166589782E-4, -0.238855693017E-7, 0.356916001063E-10, -0.462347666298E-13, 0.500777441034E-16, -0.373105886191E-19, 0.157716482367E-22, -0.281038625251E-26]),
            new(1064.18, 1664.5, [0.295157925316E1, -0.252061251332E-2, 0.159564501865E-4, -0.764085947576E-8, 0.205305291024E-11, -0.293359668173E-15]),
            new(1664.5, 1768.1, [0.152232118209E3, -0.268819888545, 0.171280280471E-3, -0.345895706453E-7, -0.934633971046E-14]),
        ],
        [ThermocoupleType.S] =
        [
            new(-50, 1064.18, [0, 0.540313308631E-2, 0.12593428974E-4, -0.232477968689E-7, 0.322028823036E-10, -0.331465196389E-13, 0.255744251786E-16, -0.125068871393E-19, 0.271443176145E-23]),
            new(1064.18, 1664.5, [0.132900444085E1, 0.334509311344E-2, 0.654805192818E-5, -0.164856259209E-8, 0.129989605174E-13]),
            new(1664.5, 1768.1, [0.146628232636E3, -0.258430516752, 0.163693574641E-3, -0.330439046987E-7, -0.943223690612E-14]),
        ],
        [ThermocoupleType.T] =
        [
            new(-270, 0, [0, 0.38748106364E-1, 0.44194434347E-4, 0.11844323105E-6, 0.20032973554E-7, 0.90138019559E-9, 0.22651156593E-10, 0.36071154205E-12, 0.38493939883E-14, 0.28213521925E-16, 0.14251594779E-18, 0.48768662286E-21, 0.1079553927E-23, 0.13945027062E-26, 0.79795153927E-30]),
            new(0, 400, [0, 0.38748106364E-1, 0.3329222788E-4, 0.20618243404E-6, -0.21882256846E-8, 0.10996880928E-10, -0.30815758772E-13, 0.4547913529E-16, -0.27512901673E-19]),
        ],
    };

    /// <summary>In degrees Celsius, the lowest temperature for which the voltage is given.</summary>
    public static double Minimum(ThermocoupleType type) => Parts[type][0].From;
    public static double Maximum(ThermocoupleType type) => Parts[type][^1].To;
    /// <summary>Type B has almost no voltage below 50 °C, and the same one at two temperatures. All others are clear over their whole range.</summary>
    internal static double LowestClear(ThermocoupleType type) => type == ThermocoupleType.B ? 50 : Minimum(type);

    /// <summary>The voltage in mV with the cold end at 0 °C. NaN outside of the range.</summary>
    public static double Millivolts(ThermocoupleType type, double celsius)
    {
        if (!(celsius >= Minimum(type) && celsius <= Maximum(type))) return double.NaN;
        var part = Parts[type].First(p => celsius <= p.To);
        var sum = 0.0;
        for (var i = part.Factors.Length - 1; i >= 0; i--) sum = sum * celsius + part.Factors[i];
        // Only type K has this, above 0 °C.
        if (type == ThermocoupleType.K && part.From == 0) sum += 0.1185976 * Math.Exp(-0.1183432E-3 * Math.Pow(celsius - 126.9686, 2));
        return sum;
    }

    /// <summary>The temperature of the hot end in °C, for a voltage in mV and the temperature of the cold end. NaN outside of the range.</summary>
    public static double Celsius(ThermocoupleType type, double millivolts, double coldEnd = 0) =>
        SignalScale.Solve(t => Millivolts(type, t), LowestClear(type), Maximum(type), millivolts + Millivolts(type, coldEnd));
}
