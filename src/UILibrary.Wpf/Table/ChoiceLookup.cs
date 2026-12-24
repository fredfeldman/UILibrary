using System.Collections;
using System.Globalization;

namespace UILibrary.Wpf.Table;

/// <summary>Finds the text of a value in a list of choices, and the value of a text.</summary>
internal sealed class ChoiceLookup
{
    private readonly Dictionary<object, string> _texts = [];
    private readonly Dictionary<string, object?> _values = new(StringComparer.CurrentCultureIgnoreCase);

    public ChoiceLookup(IEnumerable items, string? displayPath, string? valuePath, CultureInfo culture)
    {
        CellReader? Reader(string? path) => string.IsNullOrEmpty(path) ? null : CellReader.At(path, culture);
        var (display, key) = (Reader(displayPath), Reader(valuePath));
        foreach (var item in items)
        {
            if (item is null) continue;
            var value = key is null ? item : key.Value(item);
            var text = display is null ? Convert.ToString(item, culture) ?? "" : display.Text(item);
            // Where two choices have the same value or the same text, the first counts.
            if (value is not null) _texts.TryAdd(value, text);
            _values.TryAdd(text, value);
        }
    }

    public string? TextOf(object value) => _texts.GetValueOrDefault(value);
    public bool Has(object value) => _texts.ContainsKey(value);
    public bool TryFind(string text, out object? value) => _values.TryGetValue(text, out value);
}
