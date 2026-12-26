using System.Globalization;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Reads numbers that a user types. .NET skips thousands separators wherever they are, so that "1,5" is 15 in American English and "1.5" is 15 in German.
/// Here a separator has to be where one belongs, and anything else is no number.
/// </summary>
internal static class NumberText
{
    public static bool TryParse(string text, NumberStyles styles, CultureInfo culture, out decimal number) =>
        decimal.TryParse(text, styles, culture, out number) && HasGoodGroups(text, culture.NumberFormat);

    public static bool TryParse(string text, NumberStyles styles, CultureInfo culture, out double number) =>
        double.TryParse(text, styles, culture, out number) && HasGoodGroups(text, culture.NumberFormat);

    // Only for a text that .NET takes for a number.
    private static bool HasGoodGroups(string text, NumberFormatInfo format)
    {
        // The digits before the decimal separator. A currency can have dots in its name.
        var start = text.AsSpan().IndexOfAnyInRange('0', '9');
        if (start < 0) return true;
        var whole = text[start..];
        foreach (var end in new[] { format.NumberDecimalSeparator, format.CurrencyDecimalSeparator, "e", "E" })
            if (whole.IndexOf(end, StringComparison.Ordinal) is >= 0 and var at) whole = whole[..at];
        whole = whole[..(whole.AsSpan().LastIndexOfAnyInRange('0', '9') + 1)];

        // A space can be one that does not break the line.
        string[] separators = [format.NumberGroupSeparator, format.CurrencyGroupSeparator];
        if (separators.Any(s => s is " " or "\u00A0" or "\u202F")) separators = [.. separators, " ", "\u00A0", "\u202F"];
        var groups = whole.Split([.. separators.Where(s => s.Length > 0)], StringSplitOptions.None);
        if (groups.Length == 1) return true;
        // Nobody writes 0,750 for 750.
        if (groups[0].StartsWith('0')) return false;
        // Sizes go from the right, and the last one repeats: 1,234,567, but 12,34,567 in India. 0 means that the rest has no separator.
        var sizes = format.NumberGroupSizes is { Length: > 0 } own ? own : [3];
        for (var i = 0; i < groups.Length; i++)
        {
            var (size, length) = (sizes[Math.Min(i, sizes.Length - 1)], groups[^(i + 1)].Length);
            if (i == groups.Length - 1 ? length == 0 || size > 0 && length > size : size == 0 || length != size) return false;
        }
        return true;
    }
}
