using System.Globalization;

namespace UILibrary.Wpf.Formulas;

/// <summary>A function for formulas. Those of an app work like the standard ones.</summary>
public sealed class FormulaFunction
{
    private readonly Func<IReadOnlyList<object?>, object?> _run;
    private readonly bool _takesUnknown;

    /// <param name="name">Letters, digits and underscores, with a letter first.</param>
    /// <param name="arguments">Their names, for the hint while typing. "..." at the end takes any number of the last one, and square brackets mean that it can be left out.</param>
    /// <param name="description">One short sentence.</param>
    /// <param name="run">Gets a double, a string or a bool for each argument. It is not called while one is unknown. For a mistake of the user throw an <see cref="ArgumentException"/> with a message.</param>
    public FormulaFunction(string name, string arguments, string description, Func<IReadOnlyList<object?>, object?> run) : this(name, arguments, description, false, run) { }

    private FormulaFunction(string name, string arguments, string description, bool takesUnknown, Func<IReadOnlyList<object?>, object?> run)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(run);
        if (!FormulaParser.IsWord(name)) throw new ArgumentException(UiTexts.Fill($"“{name}” is no name for a function."), nameof(name));
        (Name, Arguments, Description, _takesUnknown, _run) = (name, arguments, description, takesUnknown, run);
        var parts = arguments.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        Maximum = parts.Remove("...") ? int.MaxValue : parts.Count;
        Minimum = parts.Count(p => !p.StartsWith('['));
    }

    public string Name { get; }
    public string Arguments { get; }
    public string Description { get; }
    internal int Minimum { get; }
    internal int Maximum { get; }

    /// <summary>The functions that every formula has.</summary>
    public static IReadOnlyList<FormulaFunction> Standard { get; } =
    [
        // IF, AND, OR and IFEMPTY stay the first four: they look only at the arguments they need, see CallNode.
        new("IF", "condition, then, else", UiTexts.Get("Takes one of two values."), true, a => a[0] is null ? null : Truth(a, 0) ? a[1] : a[2]),
        new("AND", "condition, ...", UiTexts.Get("True when all conditions are true."), true, a => Both(a, false)),
        new("OR", "condition, ...", UiTexts.Get("True when one of the conditions is true."), true, a => Both(a, true)),
        new("IFEMPTY", "value, other", UiTexts.Get("The other value when the first one is not known."), true, a => a[0] ?? a[1]),
        new("NOT", "condition", UiTexts.Get("Turns true into false."), a => !Truth(a, 0)),
        new("SUM", "number, ...", UiTexts.Get("Adds numbers up."), a => Numbers(a).Sum()),
        new("AVERAGE", "number, ...", UiTexts.Get("The average of numbers."), a => Numbers(a).Average()),
        new("MIN", "number, ...", UiTexts.Get("The smallest number."), a => Numbers(a).Min()),
        new("MAX", "number, ...", UiTexts.Get("The largest number."), a => Numbers(a).Max()),
        new("ABS", "number", UiTexts.Get("The number without its sign."), a => Math.Abs(Number(a, 0))),
        new("ROUND", "number, [digits]", UiTexts.Get("Rounds to so many digits after the point. A half goes away from zero."), a => Round(a, (n, f) => Math.Round(n * f, MidpointRounding.AwayFromZero) / f)),
        new("ROUNDUP", "number, [digits]", UiTexts.Get("Rounds away from zero."), a => Round(a, (n, f) => (n < 0 ? Math.Floor(n * f) : Math.Ceiling(n * f)) / f)),
        new("ROUNDDOWN", "number, [digits]", UiTexts.Get("Rounds toward zero."), a => Round(a, (n, f) => Math.Truncate(n * f) / f)),
        new("MOD", "number, divisor", UiTexts.Get("What is left after a division. It has the sign of the divisor."), a => Rest(Number(a, 0), Number(a, 1))),
        new("SQRT", "number", UiTexts.Get("The square root."), a => Number(a, 0) is >= 0 and var n ? Math.Sqrt(n) : throw new ArgumentException(UiTexts.Get("A negative number has no square root."))),
        new("EXP", "number", UiTexts.Get("e to the power of the number."), a => Math.Exp(Number(a, 0))),
        new("LN", "number", UiTexts.Get("The natural logarithm."), a => Log(Number(a, 0), Math.Log)),
        new("LOG", "number", UiTexts.Get("The logarithm to base 10."), a => Log(Number(a, 0), Math.Log10)),
        new("PI", "", "3.14159…", _ => Math.PI),
        new("SIN", "degrees", UiTexts.Get("The sine of an angle in degrees."), a => Math.Sin(Angle(a))),
        new("COS", "degrees", UiTexts.Get("The cosine of an angle in degrees."), a => Math.Cos(Angle(a))),
        new("TAN", "degrees", UiTexts.Get("The tangent of an angle in degrees."), a => Math.Tan(Angle(a))),
        new("LEN", "text", UiTexts.Get("The number of characters."), a => (double)Text(a[0]).Length),
        new("UPPER", "text", UiTexts.Get("The text in large letters."), a => Text(a[0]).ToUpperInvariant()),
        new("LOWER", "text", UiTexts.Get("The text in small letters."), a => Text(a[0]).ToLowerInvariant()),
        new("CONTAINS", "text, part", UiTexts.Get("True when the part is somewhere in the text. Large and small letters are the same."), a => Text(a[0]).Contains(Text(a[1]), StringComparison.OrdinalIgnoreCase)),
        new("TEXT", "number, [digits]", UiTexts.Get("The number as a text, with so many digits after the point."), a => a.Count == 1 ? Text(Number(a, 0)) : Number(a, 0).ToString("F" + Digits(a, 0), CultureInfo.InvariantCulture)),
    ];

    internal object? Run(IReadOnlyList<object?> arguments) => !_takesUnknown && arguments.Contains(null) ? null : _run(arguments);

    /// <summary>A text for each value, the same in every country.</summary>
    internal static string Text(object? value) => value switch
    {
        double number => Tidy(number).ToString("0.###############", CultureInfo.InvariantCulture),
        bool yes => yes ? "TRUE" : "FALSE",
        _ => value as string ?? "",
    };

    /// <summary>Without the last digits, where 0.1 + 0.2 differs from 0.3.</summary>
    private static double Tidy(double number) => number == 0 || Math.Abs(number) is < 1e-15 or >= 1e15 ? number : double.Parse(number.ToString("G14", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static double Number(IReadOnlyList<object?> all, int index) => all[index] is double number ? number : throw new ArgumentException(UiTexts.Fill($"Argument {index + 1} has to be a number."));
    private static IEnumerable<double> Numbers(IReadOnlyList<object?> all) => Enumerable.Range(0, all.Count).Select(i => Number(all, i));
    private static bool Truth(IReadOnlyList<object?> all, int index) => all[index] is bool yes ? yes : throw new ArgumentException(UiTexts.Fill($"Argument {index + 1} has to be true or false, such as Load > 16."));
    private static double Angle(IReadOnlyList<object?> all) => Number(all, 0) * Math.PI / 180;
    private static double Log(double number, Func<double, double> log) => number > 0 ? log(number) : throw new ArgumentException(UiTexts.Get("Only a number above zero has a logarithm."));
    private static double Rest(double number, double by) => by != 0 ? number - by * Math.Floor(number / by) : throw new ArgumentException(UiTexts.Get("A division by zero has no result."));

    /// <summary>One value that decides is enough, also when others are not known.</summary>
    private static object? Both(IReadOnlyList<object?> all, bool decides)
    {
        for (var i = 0; i < all.Count; i++) if (all[i] is not null && Truth(all, i) == decides) return decides;
        return all.Contains(null) ? null : !decides;
    }

    private static int Digits(IReadOnlyList<object?> all, int least) =>
        all.Count < 2 ? 0 : Number(all, 1) is var digits && digits >= least && digits <= 15 && digits == Math.Floor(digits) ? (int)digits : throw new ArgumentException(UiTexts.Fill($"The digits have to be a whole number from {least} to 15."));

    // As a decimal, 1.005 is just that. As a double it is a little less, and would be rounded down.
    private static double Round(IReadOnlyList<object?> all, Func<decimal, decimal, decimal> round)
    {
        var (number, digits) = (Number(all, 0), Digits(all, -15));
        if (Math.Abs(number) >= 1e12) return digits < 0 || digits == 0 ? Math.Round(number) : number;
        var factor = 1m;
        for (var i = 0; i < Math.Abs(digits); i++) factor *= 10;
        try { return (double)(digits >= 0 ? round((decimal)number, factor) : round((decimal)number / factor, 1) * factor); }
        catch (OverflowException) { return number; } // so many digits that there is nothing to round
    }

    public override string ToString() => $"{Name}({Arguments})";
}
