using System.Globalization;

namespace UILibrary.Wpf.Formulas;

internal enum FormulaTokenKind { Number, Text, Name, Sign, End }

internal readonly record struct FormulaToken(FormulaTokenKind Kind, string Text, int Start, int Length, object? Value = null)
{
    public int End => Start + Length;
}

/// <summary>Reads a formula from the outside in: comparison, joining, sum, product, sign, power, percent, value.</summary>
internal sealed class FormulaParser
{
    /// <summary>More than anybody writes, and far less than the stack holds.</summary>
    private const int Deepest = 200;

    private readonly string _text;
    private readonly Dictionary<string, FormulaFunction> _functions = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<FormulaToken> _tokens;
    private int _at, _depth;

    public FormulaParser(string text, IEnumerable<FormulaFunction>? functions)
    {
        _text = text;
        foreach (var function in FormulaFunction.Standard.Concat(functions ?? [])) _functions[function.Name] = function;
        _tokens = Split(text, out var mistake);
        if (mistake is not null) throw mistake;
    }

    public List<FormulaNameUse> Uses { get; } = [];

    private FormulaToken Now => _tokens[_at];

    public FormulaNode Read()
    {
        if (Is("=")) _at++;
        if (Now.Kind == FormulaTokenKind.End) throw new FormulaException(UiTexts.Get("The formula is empty."), _text.Length, 0, true);
        var root = Comparison();
        if (Now.Kind == FormulaTokenKind.End) return root;
        if (Is(")")) throw Wrong(UiTexts.Get("There is no opening bracket for this one."), Now);
        if (Is(",") && _at > 0 && _tokens[_at - 1].Kind == FormulaTokenKind.Number && _tokens[_at + 1].Kind == FormulaTokenKind.Number) throw Wrong(UiTexts.Get("Write numbers with a point, such as 1.5."), Now);
        if (Is(",")) throw Wrong(UiTexts.Get("A comma is only for the arguments of a function."), Now);
        throw Wrong(UiTexts.Fill($"An operator is missing before “{Now.Text}”."), Now);
    }

    private bool Is(params ReadOnlySpan<string> signs)
    {
        if (Now.Kind != FormulaTokenKind.Sign) return false;
        foreach (var sign in signs) if (Now.Text == sign) return true;
        return false;
    }

    private static FormulaException Wrong(string message, FormulaToken token) => new(message, token.Start, token.Length, token.Kind == FormulaTokenKind.End);

    private FormulaNode Comparison() => Chain(Joining, "=", "<>", "<", ">", "<=", ">=");
    private FormulaNode Joining() => Chain(Sum, "&");
    private FormulaNode Sum() => Chain(Product, "+", "-");
    private FormulaNode Product() => Chain(Sign, "*", "/");

    /// <summary>Operators of the same rank, from left to right.</summary>
    private FormulaNode Chain(Func<FormulaNode> part, params string[] signs)
    {
        var left = part();
        while (Is(signs))
        {
            var sign = _tokens[_at++];
            left = Checked(new OperatorNode(sign, left, part()));
        }
        return left;
    }

    private FormulaNode Sign()
    {
        if (!Is("-", "+")) return Power();
        var sign = _tokens[_at++];
        return Deeper(() => Checked(new SignNode(sign, Sign())));
    }

    // -2^2 is -4, and 2^3^2 is 2^9, as in mathematics.
    private FormulaNode Power()
    {
        var left = Percent();
        if (!Is("^")) return left;
        var sign = _tokens[_at++];
        return Deeper(() => Checked(new OperatorNode(sign, left, Is("-", "+") ? Sign() : Power())));
    }

    private FormulaNode Percent()
    {
        var node = Value();
        while (Is("%")) node = Checked(new PercentNode(_tokens[_at++], node));
        return node;
    }

    private FormulaNode Value()
    {
        var token = Now;
        switch (token.Kind)
        {
            case FormulaTokenKind.Number or FormulaTokenKind.Text:
                _at++;
                return new ValueNode(token.Value);
            case FormulaTokenKind.Name:
                _at++;
                var isPlain = _text[token.Start] != '[';
                if (isPlain && Is("(")) return Call(token);
                if (isPlain && token.Text.Equals("TRUE", StringComparison.OrdinalIgnoreCase)) return new ValueNode(true);
                if (isPlain && token.Text.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) return new ValueNode(false);
                Uses.Add(new(token.Text, token.Start, token.Length));
                return new NameNode(token);
            case FormulaTokenKind.Sign when token.Text == "(":
                _at++;
                return Deeper(() =>
                {
                    var inside = Comparison();
                    Close(token);
                    return inside;
                });
            case FormulaTokenKind.End: throw Wrong(UiTexts.Get("A value is missing at the end."), token);
            default: throw Wrong(UiTexts.Fill($"A value is missing before “{token.Text}”."), token);
        }
    }

    private FormulaNode Call(FormulaToken name)
    {
        if (!_functions.TryGetValue(name.Text, out var function)) throw Wrong(UiTexts.Fill($"There is no function “{name.Text}”."), name);
        var open = _tokens[_at++];
        return Deeper(() =>
        {
            var arguments = new List<FormulaNode>();
            if (!Is(")"))
            {
                arguments.Add(Comparison());
                while (Is(","))
                {
                    _at++;
                    arguments.Add(Comparison());
                }
            }
            Close(open);
            if (arguments.Count < function.Minimum) throw Wrong(UiTexts.Fill($"{function} needs more arguments."), name);
            if (arguments.Count > function.Maximum) throw Wrong(UiTexts.Fill($"{function} takes fewer arguments."), name);
            return Checked(new CallNode(name, function, [.. arguments]));
        });
    }

    private void Close(FormulaToken open)
    {
        if (Is(")")) _at++;
        else if (Now.Kind == FormulaTokenKind.End) throw new FormulaException(UiTexts.Get("The closing bracket is missing."), open.Start, open.Length, true);
        else throw Wrong(UiTexts.Fill($"An operator or a closing bracket is missing before “{Now.Text}”."), Now);
    }

    private FormulaNode Deeper(Func<FormulaNode> read)
    {
        if (++_depth > Deepest) throw Wrong(UiTexts.Get("The formula has too many parts inside each other."), Now);
        var node = read();
        _depth--;
        return node;
    }

    // Also a long sum is deep: each sign has all before it on its left.
    private static FormulaNode Checked(FormulaNode node) => node.Depth <= 5 * Deepest ? node : throw Wrong(UiTexts.Get("The formula is too long."), node.Token);

    internal static bool IsWord(string? text) => text is { Length: > 0 } && (char.IsLetter(text[0]) || text[0] == '_') && text.All(IsInWord) && text[^1] != '.';
    private static bool IsInWord(char c) => char.IsLetterOrDigit(c) || c is '_' or '.';
    internal static bool IsPlainName(string name) => IsWord(name) && !name.Equals("TRUE", StringComparison.OrdinalIgnoreCase) && !name.Equals("FALSE", StringComparison.OrdinalIgnoreCase);

    /// <summary>The pieces of the text, up to the first that is no piece of a formula. The last one is always the end.</summary>
    internal static List<FormulaToken> Split(string text, out FormulaException? mistake)
    {
        mistake = null;
        var tokens = new List<FormulaToken>();
        var i = 0;
        while (i < text.Length)
        {
            var (start, c) = (i, text[i]);
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            if (char.IsAsciiDigit(c) || c == '.' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]))
            {
                while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
                if (i < text.Length && text[i] == '.') i++;
                while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
                if (i < text.Length && text[i] is 'e' or 'E')
                {
                    var digits = i + 1 < text.Length && text[i + 1] is '+' or '-' ? i + 2 : i + 1;
                    if (digits < text.Length && char.IsAsciiDigit(text[digits]))
                    {
                        i = digits;
                        while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
                    }
                }
                var number = double.Parse(text.AsSpan(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
                if (!double.IsFinite(number)) return Stop(UiTexts.Get("This number is too large."), i - start, out mistake);
                tokens.Add(new(FormulaTokenKind.Number, text[start..i], start, i - start, number));
            }
            else if (char.IsLetter(c) || c == '_')
            {
                while (i < text.Length && IsInWord(text[i])) i++;
                while (text[i - 1] == '.') i--;
                tokens.Add(new(FormulaTokenKind.Name, text[start..i], start, i - start));
            }
            else if (c == '[')
            {
                i = text.IndexOf(']', i) + 1;
                if (i == 0) return Stop(UiTexts.Get("The closing square bracket of this name is missing."), text.Length - start, out mistake, true);
                if (string.IsNullOrWhiteSpace(text[(start + 1)..(i - 1)])) return Stop(UiTexts.Get("There is no name between the square brackets."), i - start, out mistake);
                tokens.Add(new(FormulaTokenKind.Name, text[(start + 1)..(i - 1)].Trim(), start, i - start));
            }
            else if (c is '"' or '“' or '”')
            {
                // Word processors make their own quotation marks. Two in a row are one in the text.
                var made = new System.Text.StringBuilder();
                for (i++; ; i++)
                {
                    if (i >= text.Length) return Stop(UiTexts.Get("The closing quotation mark of this text is missing."), text.Length - start, out mistake, true);
                    if (text[i] is '"' or '“' or '”')
                    {
                        if (i + 1 >= text.Length || text[i + 1] != '"' || text[i] != '"') break;
                        i++;
                    }
                    made.Append(text[i]);
                }
                i++;
                tokens.Add(new(FormulaTokenKind.Text, text[start..i], start, i - start, made.ToString()));
            }
            else
            {
                var two = i + 1 < text.Length ? text.Substring(i, 2) : "";
                var sign = two switch { "<>" or "!=" => "<>", "<=" => "<=", ">=" => ">=", "==" => "=", _ => null };
                i += sign is null ? 1 : 2;
                sign ??= c switch
                {
                    '+' or '-' or '*' or '/' or '^' or '%' or '&' or '=' or '<' or '>' or '(' or ')' or ',' => c.ToString(),
                    ';' => ",",
                    '×' or '·' => "*",
                    '÷' => "/",
                    '−' or '–' => "-",
                    '≤' => "<=",
                    '≥' => ">=",
                    '≠' => "<>",
                    _ => null,
                };
                if (sign is null) return Stop(UiTexts.Fill($"“{c}” has no meaning in a formula."), 1, out mistake);
                tokens.Add(new(FormulaTokenKind.Sign, sign, start, i - start));
            }

            List<FormulaToken> Stop(string message, int length, out FormulaException found, bool isUnfinished = false)
            {
                found = new(message, start, length, isUnfinished);
                tokens.Add(new(FormulaTokenKind.End, "", start, 0));
                return tokens;
            }
        }
        tokens.Add(new(FormulaTokenKind.End, "", text.Length, 0));
        return tokens;
    }
}

internal abstract class FormulaNode(FormulaToken token, int depth)
{
    public FormulaToken Token { get; } = token;
    public int Depth { get; } = depth;
    public abstract object? Evaluate(Func<string, object?> value);

    protected FormulaException Wrong(string message) => new(message, Token.Start, Token.Length);

    protected double Finite(double number) => double.IsFinite(number) ? number : throw Wrong(UiTexts.Get("The result is too large, or no number."));

    protected double Number(object value, string sign) => value is double number ? number : throw Wrong(UiTexts.Fill($"“{sign}” needs numbers, and {Kind(value)} is none."));

    private static string Kind(object value) => value is string text ? UiTexts.Fill($"the text “{(text.Length > 20 ? text[..20] + "…" : text)}”") : (bool)value ? "TRUE" : "FALSE";
}

internal sealed class ValueNode(object? value) : FormulaNode(default, 1)
{
    public override object? Evaluate(Func<string, object?> _) => value;
}

internal sealed class NameNode(FormulaToken token) : FormulaNode(token, 1)
{
    public override object? Evaluate(Func<string, object?> value)
    {
        var found = value(Token.Text);
        switch (found)
        {
            case null or string or bool: return found;
            case double number: return Finite(number);
            case Enum or char or Guid: return found.ToString();
            // By way of its text, so that 0.1f is 0.1 and not 0.10000000149.
            case float number: return Finite(double.Parse(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
            case byte or sbyte or short or ushort or int or uint or long or ulong or decimal: return Convert.ToDouble(found, CultureInfo.InvariantCulture);
            default: throw Wrong(UiTexts.Fill($"The value of “{Token.Text}” is no number, text, or true or false."));
        }
    }
}

internal sealed class SignNode(FormulaToken token, FormulaNode of) : FormulaNode(token, of.Depth + 1)
{
    public override object? Evaluate(Func<string, object?> value) => of.Evaluate(value) is { } found ? Token.Text == "-" ? -Number(found, "-") : Number(found, "+") : null;
}

internal sealed class PercentNode(FormulaToken token, FormulaNode of) : FormulaNode(token, of.Depth + 1)
{
    public override object? Evaluate(Func<string, object?> value) => of.Evaluate(value) is { } found ? Number(found, "%") / 100 : null;
}

internal sealed class OperatorNode(FormulaToken token, FormulaNode left, FormulaNode right) : FormulaNode(token, Math.Max(left.Depth, right.Depth) + 1)
{
    public override object? Evaluate(Func<string, object?> value)
    {
        var (a, b) = (left.Evaluate(value), right.Evaluate(value));
        if (a is null || b is null) return null;
        var sign = Token.Text;
        switch (sign)
        {
            case "&": return FormulaFunction.Text(a) + FormulaFunction.Text(b);
            case "=": return Compare(a, b) == 0;
            case "<>": return Compare(a, b) != 0;
            case "<": return Order(a, b) < 0;
            case ">": return Order(a, b) > 0;
            case "<=": return Order(a, b) <= 0;
            case ">=": return Order(a, b) >= 0;
        }
        var (x, y) = (Number(a, sign), Number(b, sign));
        return Finite(sign switch
        {
            "+" => x + y,
            "-" => x - y,
            "*" => x * y,
            "/" => y != 0 ? x / y : throw Wrong(UiTexts.Get("A division by zero has no result.")),
            _ => Math.Pow(x, y),
        });
    }

    private int Order(object a, object b) => a.GetType() == b.GetType() && a is not bool ? Compare(a, b) : throw Wrong(UiTexts.Fill($"“{Token.Text}” compares two numbers or two texts."));

    private static int Compare(object a, object b) => (a, b) switch
    {
        // 0.1 + 0.2 is 0.3, although the last digits differ in the computer.
        (double x, double y) => Math.Abs(x - y) <= 1e-13 * Math.Max(Math.Abs(x), Math.Abs(y)) ? 0 : x.CompareTo(y),
        (string x, string y) => string.Compare(x, y, StringComparison.OrdinalIgnoreCase),
        (bool x, bool y) => x.CompareTo(y),
        _ => 1, // A number is never a text.
    };
}

internal sealed class CallNode(FormulaToken token, FormulaFunction function, FormulaNode[] arguments) : FormulaNode(token, arguments.Select(a => a.Depth).DefaultIfEmpty(0).Max() + 1)
{
    public override object? Evaluate(Func<string, object?> value)
    {
        var (isIf, isAnd, isOr, isIfEmpty) = (function == FormulaFunction.Standard[0], function == FormulaFunction.Standard[1], function == FormulaFunction.Standard[2], function == FormulaFunction.Standard[3]);
        var found = new List<object?>();
        foreach (var argument in arguments)
        {
            found.Add(argument.Evaluate(value));
            if (isIf && found is [null]) return null;
            if (isIfEmpty && found is [not null]) return found[0];
            if (found[^1] is not bool yes) continue;
            // The way not taken may well have no result: IF(Count = 0, 0, Sum / Count) or AND(Count > 0, Sum / Count > 5).
            if (isIf && found.Count == 1) return arguments[yes ? 1 : 2].Evaluate(value);
            if (isAnd && !yes || isOr && yes) return yes;
        }
        object? result;
        try { result = function.Run(found); }
        catch (ArgumentException e) { throw Wrong($"{function.Name}: {e.Message}"); }
        return result switch
        {
            null or string or bool => result,
            double number => Finite(number),
            byte or sbyte or short or ushort or int or uint or long or ulong or decimal or float => Finite(Convert.ToDouble(result, CultureInfo.InvariantCulture)),
            _ => throw Wrong(UiTexts.Fill($"{function.Name} gave a {result.GetType().Name}, which is no value for a formula.")),
        };
    }
}
