# Formulas

[All documentation](README.md)

![Four fields with formulas and their results, one with a mistake, and the values they use](images/formulas.png)

`UiFormulaField` is a text field for a formula that the user writes. It suggests names and functions, shows the result at the right, and says what is wrong and where.

```xml
<ui:UiFormulaField Label="Load with reserve" Unit="A" Names="{Binding Names}" ResultKind="Number" ResultFormat="0.0"
                   Text="{Binding Rule}" />
```

```csharp
Names =
[
    new FormulaName("Motor current", 8.4, "In A, from the plate of the motor"),
    new FormulaName("Count", 3),
];
```

- `Names` are what a formula can use. A change of a `Value` works the formula out again. A value of `null` is not known yet: the formula is right, and has no result.
- `Result` is a `double`, a `string`, a `bool`, or null. `Formula` is null while there is a mistake.
- `ResultKind` allows only numbers, only texts, or only true and false.
- `ResultFormat` and `Unit` are for a result that is a number.
- `ShowResult="False"` takes the result away, for a rule that is used on many things.
- A mistake shows under the field, where an `ErrorText` or a binding error of the app goes before it. While the user is still typing, a formula that is only not finished gets no message.

Bind `Text` as usual: your data gets it with Enter or when the focus leaves, also with a mistake in it. Look at `Mistake` before you save.

| Key | Does |
|---|---|
| Up, Down | Choose a line of the list |
| Tab, Enter | Take the chosen line. A function comes with its brackets |
| Escape | Closes the list |
| Ctrl+Space, F4 | Open the list |

## What can be in a formula

A formula is written the same in every country: a point in numbers, and a comma between arguments. A semicolon does too.

| | |
|---|---|
| Calculate | `+` `-` `*` `/` `^` and `%`, as in `Load * 10%`. `-2 ^ 2` is -4, as in mathematics, and not 4 as in Excel |
| Compare | `=` `<>` `<` `>` `<=` `>=`. In texts, large and small letters are the same |
| Join texts | `"C" & 16` |
| Values | `1.5`, `"text"`, `TRUE`, `FALSE` |
| Names | `Load`, or `[Motor current]` with spaces or other signs |

| Functions | |
|---|---|
| Choose | `IF(condition, then, else)`, `AND`, `OR`, `NOT`, `IFEMPTY(value, other)` for a value that is not known. `IF` and `IFEMPTY` work out only what they need |
| Several numbers | `SUM`, `AVERAGE`, `MIN`, `MAX` |
| Round | `ROUND(number, digits)`, `ROUNDUP`, `ROUNDDOWN`. A half goes away from zero |
| Mathematics | `ABS`, `SQRT`, `MOD`, `EXP`, `LN`, `LOG`, `PI()`, and `SIN`, `COS`, `TAN` in degrees |
| Texts | `LEN`, `UPPER`, `LOWER`, `CONTAINS(text, part)`, `TEXT(number, digits)` |

Numbers are calculated as `double`, with about 15 digits. That is right for engineering, but not for bookkeeping.

A formula can only calculate. It cannot open files or run code of your app, except for the functions that you give it, so one from a file of a stranger does no harm.

## Your own functions

```csharp
Field.Functions =
[
    new FormulaFunction("NEXTSIZE", "current", "The next larger breaker.",
        a => a[0] is double current && sizes.FirstOrDefault(s => s >= current) is > 0 and var size
            ? size
            : throw new ArgumentException("There is no breaker for this current.")),
];
```

The second text names the arguments, for the hint and to count them: `"number, [digits]"` has one that can be left out, and `"number, ..."` takes any number of them. The message of an `ArgumentException` is what the user reads.

## Without the field

`Formula` reads a formula once and works it out for as many things as you like, such as the rows of a table:

```csharp
var rule = Formula.Parse("IF(Load > 16, \"C20\", \"C16\")");
foreach (var device in devices)
    device.Breaker = (string?)rule.Evaluate(name => name == "Load" ? device.Load : null);
```

The function that gives the values gets each name as it stands in the formula. `rule.Names` has them all, to check them first. `Parse` and `Evaluate` throw a `FormulaException` with a message for the user and its place in the text. `TryParse` does not throw.
