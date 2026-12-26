using System.Diagnostics.CodeAnalysis;

namespace UILibrary.Wpf.Formulas;

/// <summary>
/// A formula such as <c>IF(Load &gt; 16, "C20", "C16")</c>, read once and worked out as often as needed. It knows numbers, texts and true or false, and does nothing but calculate,
/// so a formula of a stranger does no harm. It is written the same in every country: a point in numbers and a comma between arguments.
/// </summary>
public sealed class Formula
{
    private readonly FormulaNode _root;

    private Formula(string text, FormulaNode root, IReadOnlyList<FormulaNameUse> uses)
    {
        (Text, _root, Uses) = (text, root, uses);
        Names = [.. uses.Select(u => u.Name).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>As it was written.</summary>
    public string Text { get; }
    /// <summary>The names in it, each once. Large and small letters do not count.</summary>
    public IReadOnlyList<string> Names { get; }
    internal IReadOnlyList<FormulaNameUse> Uses { get; }

    /// <param name="text">The formula. An equals sign in front may be there.</param>
    /// <param name="functions">More functions than <see cref="FormulaFunction.Standard"/>. One with the same name takes its place.</param>
    /// <exception cref="FormulaException">It has a mistake.</exception>
    public static Formula Parse(string text, IEnumerable<FormulaFunction>? functions = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var parser = new FormulaParser(text, functions);
        var root = parser.Read();
        return new Formula(text, root, parser.Uses);
    }

    public static bool TryParse(string text, [NotNullWhen(true)] out Formula? formula, [NotNullWhen(false)] out FormulaException? error, IEnumerable<FormulaFunction>? functions = null)
    {
        (formula, error) = (null, null);
        try
        {
            formula = Parse(text, functions);
            return true;
        }
        catch (FormulaException e)
        {
            error = e;
            return false;
        }
    }

    /// <summary>Works it out.</summary>
    /// <param name="value">Gives the value of a name: any kind of number, a text, true or false, or null when it is not known yet.</param>
    /// <returns>A double, a string, a bool, or null when a value that it needs is not known.</returns>
    /// <exception cref="FormulaException">It cannot be worked out, such as a division by zero.</exception>
    public object? Evaluate(Func<string, object?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return _root.Evaluate(value);
    }

    /// <summary>Works it out with these values. A name that is not among them is a mistake.</summary>
    public object? Evaluate(IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Evaluate(name =>
        {
            if (values.TryGetValue(name, out var found)) return found;
            foreach (var (key, other) in values) if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return other;
            var use = Uses.First(u => string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase));
            throw FormulaException.UnknownName(use);
        });
    }

    /// <summary>Works out a formula without names.</summary>
    public object? Evaluate() => Evaluate(new Dictionary<string, object?>());

    /// <summary>A name as it has to be written in a formula: in square brackets when it has spaces or other signs, or is also a word of the language.</summary>
    public static string Write(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains(']')) throw new ArgumentException(UiTexts.Get("A name in a formula cannot have a closing square bracket."), nameof(name));
        return FormulaParser.IsPlainName(name) ? name : $"[{name}]";
    }

    public override string ToString() => Text;
}

internal readonly record struct FormulaNameUse(string Name, int Start, int Length);

/// <summary>A mistake in a formula, in words for the user, with its place in the text.</summary>
public sealed class FormulaException : Exception
{
    internal FormulaException(string message, int start, int length, bool isUnfinished = false) : base(message) => (Start, Length, IsUnfinished) = (start, length, isUnfinished);

    /// <summary>Where the mistake is in the text.</summary>
    public int Start { get; }
    /// <summary>Zero at the end of the text.</summary>
    public int Length { get; }
    /// <summary>The formula only stops too early, as it does while somebody types it.</summary>
    public bool IsUnfinished { get; }

    internal static FormulaException UnknownName(FormulaNameUse use) => new(UiTexts.Fill($"There is no name “{use.Name}”."), use.Start, use.Length);
}
