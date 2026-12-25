using UILibrary.Wpf.Formulas;

namespace UILibrary.Wpf.Tests;

public class FormulaTests
{
    private static readonly Dictionary<string, object?> Values = new()
    {
        ["Load"] = 12.5m, ["Count"] = 3, ["Name"] = "Pump", ["Runs"] = true, ["Later"] = null, ["Cable length"] = 0.1f, ["-K1.Load"] = 4L, ["Date"] = DateTime.Today, ["Zero"] = 0,
    };

    private static object? Run(string text) => Formula.Parse(text).Evaluate(Values);
    private static FormulaException Fails(string text) => Assert.Throws<FormulaException>(() => Run(text));

    [Theory]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("=(1 + 2) * 3", 9)]
    [InlineData("10 - 3 - 2", 5)]
    [InlineData("16 / 4 / 2", 2)]
    [InlineData("-2 ^ 2", -4)]
    [InlineData("(-2) ^ 2", 4)]
    [InlineData("2 ^ 3 ^ 2", 512)]
    [InlineData("2 ^ -1", 0.5)]
    [InlineData("- - 3", 3)]
    [InlineData("50%", 0.5)]
    [InlineData("200 * 10%", 20)]
    [InlineData(".5 + 1.", 1.5)]
    [InlineData("1.5e3 + 1E-1", 1500.1)]
    [InlineData("2 × 3 ÷ 4 − 1", 0.5)]
    [InlineData("Load * count", 37.5)]
    [InlineData("[Cable length] * 10", 1)]
    [InlineData("[-K1.Load] + [ Load ]", 16.5)]
    [InlineData("SUM(1, 2; 3)", 6)]
    [InlineData("AVERAGE(1, 2, 6)", 3)]
    [InlineData("Max(1, 5) - MIN(4, 2, 3)", 3)]
    [InlineData("ROUND(2.5)", 3)]
    [InlineData("ROUND(-2.5)", -3)]
    [InlineData("ROUND(1.005, 2)", 1.01)]
    [InlineData("ROUND(1234, -2)", 1200)]
    [InlineData("ROUND(1.5, 15)", 1.5)]
    [InlineData("ROUNDUP(1.21, 1)", 1.3)]
    [InlineData("ROUNDUP(-1.21, 1)", -1.3)]
    [InlineData("ROUNDUP(0.1 + 0.2, 1)", 0.3)]
    [InlineData("ROUNDDOWN(1.29, 1)", 1.2)]
    [InlineData("ROUND(1e13 + 0.4)", 1e13)]
    [InlineData("MOD(-1, 3)", 2)]
    [InlineData("ABS(-3) + SQRT(16)", 7)]
    [InlineData("SIN(30) + COS(60) + TAN(45)", 2)]
    [InlineData("LOG(1000) + LN(EXP(2))", 5)]
    [InlineData("PI() * 0", 0)]
    [InlineData("LEN(\"a\"\"b\")", 3)]
    public void Numbers(string text, double result) => Assert.Equal(result, Assert.IsType<double>(Run(text)), 1e-9);

    [Theory]
    [InlineData("1 < 2", true)]
    [InlineData("0.1 + 0.2 = 0.3", true)]
    [InlineData("0.1 + 0.2 > 0.3", false)]
    [InlineData("0.1 + 0.2 <= 0.3", true)]
    [InlineData("1 <> 1", false)]
    [InlineData("1 != 2", true)]
    [InlineData("3 ≥ 3", true)]
    [InlineData("name == \"PUMP\"", true)]
    [InlineData("\"b\" > \"A\"", true)]
    [InlineData("1 = \"1\"", false)]
    [InlineData("AND(Runs, Load > 5)", true)]
    [InlineData("OR(FALSE, NOT(true))", false)]
    [InlineData("CONTAINS(Name, \"um\")", true)]
    // What is known already decides.
    [InlineData("AND(FALSE, Later)", false)]
    [InlineData("AND(Later, FALSE)", false)]
    [InlineData("OR(Later, TRUE)", true)]
    public void Truths(string text, bool result) => Assert.Equal(result, Run(text));

    [Theory]
    [InlineData("\"C\" & 16", "C16")]
    [InlineData("0.1 + 0.2 & \"\"", "0.3")]
    [InlineData("1 / 3 & \"\"", "0.33333333333333")]
    [InlineData("1.5 & Runs", "1.5TRUE")]
    [InlineData("IF(Load > 16, \"C20\", \"C16\")", "C16")]
    [InlineData("UPPER(Name) & LOWER(\"X\")", "PUMPx")]
    [InlineData("TEXT(2.5, 2)", "2.50")]
    [InlineData("“curly”", "curly")]
    [InlineData("\"=1+(\"", "=1+(")]
    public void Texts(string text, string result) => Assert.Equal(result, Run(text));

    [Theory]
    [InlineData("Later + 1")]
    [InlineData("-Later")]
    [InlineData("Later%")]
    [InlineData("Later & \"x\"")]
    [InlineData("SUM(1, Later)")]
    [InlineData("IF(Later, 1, 2)")]
    [InlineData("AND(TRUE, Later)")]
    public void A_value_that_is_not_known_leaves_the_result_open(string text) => Assert.Null(Run(text));

    [Fact]
    public void Another_value_can_stand_in_and_the_way_not_taken_does_not_matter()
    {
        Assert.Equal(6.0, Run("IFEMPTY(Later, 5) + 1"));
        Assert.Equal(0.0, Run("IF(Zero = 0, 0, 1 / Zero)"));
        Assert.Equal(false, Run("AND(Zero > 0, 1 / Zero > 5)"));
        Assert.Equal(true, Run("OR(Zero = 0, 1 / Zero > 5)"));
    }

    [Theory]
    [InlineData("", "empty", 0, 0, true)]
    [InlineData("=", "empty", 1, 0, true)]
    [InlineData("1 +", "value is missing at the end", 3, 0, true)]
    [InlineData("(1 + 2", "closing bracket", 0, 1, true)]
    [InlineData("MAX(1, ", "value is missing", 7, 0, true)]
    [InlineData("\"abc", "closing quotation", 0, 4, true)]
    [InlineData("[abc", "closing square", 0, 4, true)]
    [InlineData("1 + * 2", "before “*”", 4, 1, false)]
    [InlineData("1 2", "operator is missing", 2, 1, false)]
    [InlineData("1,5", "with a point", 1, 1, false)]
    [InlineData("1)", "no opening bracket", 1, 1, false)]
    [InlineData("(1 2)", "operator or a closing", 3, 1, false)]
    [InlineData("a $ b", "no meaning", 2, 1, false)]
    [InlineData("[ ]", "no name", 0, 3, false)]
    [InlineData("MAXI(1)", "no function “MAXI”", 0, 4, false)]
    [InlineData("1 + ROUND()", "more arguments", 4, 5, false)]
    [InlineData("ABS(1, 2)", "fewer arguments", 0, 3, false)]
    [InlineData("1e999", "too large", 0, 5, false)]
    public void Mistakes_have_a_place(string text, string message, int start, int length, bool isUnfinished)
    {
        Assert.False(Formula.TryParse(text, out var formula, out var error));
        Assert.Null(formula);
        Assert.Contains(message, error.Message);
        Assert.Equal((start, length, isUnfinished), (error.Start, error.Length, error.IsUnfinished));
    }

    [Theory]
    [InlineData("1 + Nobody", "no name “Nobody”", 4, 6)]
    [InlineData("1 / Zero", "division by zero", 2, 1)]
    [InlineData("MOD(1, 0)", "MOD: A division by zero", 0, 3)]
    [InlineData("1 + Name", "“+” needs numbers, and the text “Pump” is none", 2, 1)]
    [InlineData("-Runs", "TRUE is none", 0, 1)]
    [InlineData("1 < Name", "two numbers or two texts", 2, 1)]
    [InlineData("SQRT(0 - 1)", "SQRT: A negative", 0, 4)]
    [InlineData("IF(1, 2, 3)", "true or false", 0, 2)]
    [InlineData("ROUND(1, 0.5)", "whole number", 0, 5)]
    [InlineData("10 ^ 999", "too large", 3, 1)]
    [InlineData("(-8) ^ 0.5", "no number", 5, 1)]
    [InlineData("Date + 1", "no number, text", 0, 4)]
    public void What_cannot_be_worked_out_says_why(string text, string message, int start, int length)
    {
        var error = Fails(text);
        Assert.Contains(message, error.Message);
        Assert.Equal((start, length), (error.Start, error.Length));
    }

    [Fact]
    public void A_very_deep_or_long_formula_is_refused_and_does_not_end_the_app()
    {
        foreach (var text in new[]
        {
            new string('(', 100_000), new string('-', 100_000) + "1", string.Concat(Enumerable.Repeat("ABS(", 50_000)), string.Join("+", Enumerable.Repeat("1", 50_000)),
            string.Join("^", Enumerable.Repeat("1", 50_000)), "1" + new string('%', 50_000), string.Join("&", Enumerable.Repeat("1", 50_000)),
        })
            Assert.Matches("too many parts|too long", Fails(text).Message);
        Assert.Equal(500.0, Run(string.Join("+", Enumerable.Repeat("1", 500))));
        Assert.Equal(1.0, Run(new string('(', 150) + "1" + new string(')', 150)));
    }

    [Fact]
    public void Any_text_gives_a_formula_or_a_mistake_inside_the_text()
    {
        var random = new Random(1);
        string[] pieces = ["1", "2.5", "Load", "Name", "Later", "(", ")", ",", "+", "-", "*", "/", "^", "%", "&", "=", "<", ">", "\"", "[", "]", "IF(", "MAX(", "ROUND(", " ", ".", "é", "€", "TRUE"];
        for (var i = 0; i < 20_000; i++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 12)).Select(_ => pieces[random.Next(pieces.Length)]));
            try { Run(text); }
            catch (FormulaException e) { Assert.True(e.Start >= 0 && e.Length >= 0 && e.Start + e.Length <= text.Length, $"{text}: {e.Start}, {e.Length}"); }
        }
    }

    [Fact]
    public void The_names_are_known_before_it_is_worked_out()
    {
        var formula = Formula.Parse("Load + load * [Cable length] + LEN(\"Name\")");
        Assert.Equal(["Load", "Cable length"], formula.Names);
        Assert.Equal("Load", Formula.Write("Load"));
        Assert.Equal("[Cable length]", Formula.Write("Cable length"));
        Assert.Equal("[true]", Formula.Write("true"));
        Assert.Equal("[1a]", Formula.Write("1a"));
        Assert.Throws<ArgumentException>(() => Formula.Write("a]b"));
        Assert.Equal(7.0, Formula.Parse("1 + [true]").Evaluate(name => name == "true" ? 6 : null));
        Assert.Equal(3.0, Formula.Parse("1 + 2").Evaluate());
    }

    [Fact]
    public void An_app_can_add_functions()
    {
        FormulaFunction[] own = [new("NEXT", "size, [step], ...", "The next one.", a => a.Count), new("MAX", "a", "Its own.", _ => 1m), new("BAD", "", "Gives a date.", _ => DateTime.Today)];
        Assert.Equal(3.0, Formula.Parse("next(1, 2, 3)", own).Evaluate());
        Assert.Equal(1.0, Formula.Parse("MAX(7)", own).Evaluate());
        Assert.Throws<FormulaException>(() => Formula.Parse("NEXT()", own));
        Assert.Contains("DateTime", Assert.Throws<FormulaException>(() => Formula.Parse("BAD()", own).Evaluate()).Message);
        Assert.Throws<ArgumentException>(() => new FormulaFunction("NOT GOOD", "", "", _ => 1));
        Assert.Throws<ArgumentException>(() => new FormulaFunction("", "", "", _ => 1));
    }

    [Fact]
    public void It_reads_the_same_in_every_country()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new("de-DE");
            Assert.Equal(1.5, Run("1.5"));
            Assert.Equal("1.5", Run("1.5 & \"\""));
        }
        finally { Thread.CurrentThread.CurrentCulture = before; }
    }
}
