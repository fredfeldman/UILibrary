using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UILibrary.Wpf.Table;

/// <summary>Continues numbers, dates and texts with a number in them, such as W101.</summary>
internal static partial class CellSeries
{
    [GeneratedRegex(@"^(.*?)(\d+)(\D*)$", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex LastNumber { get; }

    /// <summary>Gives the value at a place after the last of the seeds, from 1. Null when there is none, such as below zero.</summary>
    /// <param name="seeds">At least one value. The last two set the step.</param>
    /// <param name="step">Goes before the step of the seeds.</param>
    public static Func<int, object?> From(IReadOnlyList<object?> seeds, decimal? step = null)
    {
        var last = seeds[^1];
        var before = seeds.Count > 1 ? seeds[^2] : null;
        switch (last)
        {
            case string text when LastNumber.Match(text) is { Success: true } parts && Number(parts) is { } number:
                var by = step ?? (before is string other && LastNumber.Match(other) is { Success: true } first && Number(first) is { } from
                    && first.Groups[1].Value == parts.Groups[1].Value && first.Groups[3].Value == parts.Groups[3].Value ? number - from : 1);
                var width = parts.Groups[2].Length;
                return n => number + by * n is var next && (next < 0 || next != decimal.Truncate(next)) ? null
                    : parts.Groups[1].Value + next.ToString(CultureInfo.InvariantCulture).Split('.')[0].PadLeft(width, '0') + parts.Groups[3].Value;
            case DateTime date:
                var days = step is { } s ? TimeSpan.FromDays((double)s) : before is DateTime earlier ? date - earlier : TimeSpan.FromDays(1);
                return n => Try(() => date + days * n);
            case DateOnly day:
                var gap = step is { } d ? (int)d : before is DateOnly previous ? day.DayNumber - previous.DayNumber : 1;
                return n => Try(() => day.AddDays(gap * n));
            case not null when CellEditor.IsNumber(last.GetType()) && ToDecimal(last) is { } value:
                var difference = step ?? (before is not null && CellEditor.IsNumber(before.GetType()) && ToDecimal(before) is { } lower ? value - lower : 1);
                return n => Try(() => CellEditor.TryFit(value + difference * n, last.GetType(), out var fitted) ? fitted : null);
            default:
                return _ => last; // nothing to count, so it repeats
        }
    }

    private static decimal? Number(Match parts) => parts.Groups[2].Length <= 18 ? decimal.Parse(parts.Groups[2].Value, CultureInfo.InvariantCulture) : null;

    private static decimal? ToDecimal(object value)
    {
        try { return Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
        catch (OverflowException) { return null; }
    }

    private static object? Try(Func<object?> next)
    {
        try { return next(); }
        catch (Exception e) when (e is OverflowException or ArgumentOutOfRangeException) { return null; }
    }
}

/// <summary>Reads the text that spreadsheets put on the clipboard: tabs between cells, and quotes around cells with tabs, quotes or line breaks in them.</summary>
internal static class ClipboardTable
{
    public static List<List<string>> Parse(string text, char separator = '\t')
    {
        var rows = new List<List<string>>();
        if (text.Length == 0) return rows;
        var row = new List<string>();
        for (var i = 0; ;)
        {
            if (i < text.Length && text[i] == '"' && Quoted(text, i, separator) is var (content, after))
            {
                row.Add(content);
                i = after;
            }
            else
            {
                var end = text.IndexOfAny([separator, '\r', '\n'], i);
                if (end < 0) end = text.Length;
                row.Add(text[i..end]);
                i = end;
            }
            if (i < text.Length && text[i] == separator)
            {
                i++;
                continue;
            }
            rows.Add(row);
            row = [];
            if (i < text.Length) i += text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
            // The last line ends with a line break, which starts no other.
            if (i >= text.Length) return rows;
        }
    }

    /// <summary>A quoted cell and where it ends. Null for a cell that only starts with a quote, such as an inch mark: those come without quotes around them.</summary>
    private static (string Content, int End)? Quoted(string text, int start, char separator)
    {
        var content = new StringBuilder();
        for (var i = start + 1; i < text.Length; i++)
        {
            if (text[i] != '"') content.Append(text[i]);
            else if (i + 1 < text.Length && text[i + 1] == '"') content.Append(text[i++]);
            else return i + 1 == text.Length || text[i + 1] == separator || text[i + 1] is '\r' or '\n' ? (content.ToString(), i + 1) : null;
        }
        return null;
    }
}
