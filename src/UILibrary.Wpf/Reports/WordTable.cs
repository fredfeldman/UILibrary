using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Reports;

internal enum WordRowKind { Data, Group, Total }

/// <param name="Cells">A group and an empty table have one cell, over all columns.</param>
/// <param name="Level">How far a group, or a row of a tree list, is indented.</param>
/// <param name="Captions">What stands before each total, such as "Sum".</param>
internal sealed record WordRow(WordRowKind Kind, string[] Cells, int Level = 0, string[]? Captions = null);

/// <summary>A table as text, the way it is shown, with the width that each column needs on paper.</summary>
internal sealed class WordTable
{
    /// <summary>Limits of Word.</summary>
    private const int MostRows = 32_000, MostColumns = 63;
    /// <summary>In points. A table that needs more room than the page has gets smaller letters, down to the smallest.</summary>
    public const double LetterSize = 9, SmallestLetters = 5.5;
    /// <summary>In 1/96 inch, for both sides of a cell and its line.</summary>
    private const double CellPadding = 12;

    private double[] _whole = [], _word = [];

    public string? Title { get; private init; }
    public required string[] Headers { get; init; }
    public bool ShowHeaders { get; private init; } = true;
    public required bool[] IsRight { get; init; }
    /// <summary>The share of a column in the width that is left over, or 0.</summary>
    public required double[] Stars { get; init; }
    /// <summary>The column that shows the tree, or -1.</summary>
    public int TreeColumn { get; private init; } = -1;
    public required List<WordRow> Rows { get; init; }

    /// <summary>The width with every text on one line.</summary>
    public double NaturalWidth => _whole.Sum();

    /// <summary>The rows shown on screen, with their groups and totals.</summary>
    public static WordTable Read(UiTable table)
    {
        var culture = table.Language.GetSpecificCulture();
        var columns = TableData.ColumnsOf(table, culture);
        var formats = columns.Select(c => TableData.FormatOf(c.Column)).ToArray();
        var tree = table as UiTreeList;
        var rows = new List<WordRow>();
        if (table.Items.Groups is { } groups) AddGroups(groups, 0);
        else foreach (var row in table.Items) AddRow(row);
        if (rows.Count == 0) rows.Add(new(WordRowKind.Data, [table.EmptyText ?? ""]));

        table.RefreshSummaries();
        AddTotals(table.Summaries);
        return new WordTable
        {
            Title = table.Title, Headers = [.. columns.Select(c => TableData.TitleOf(c.Column))], ShowHeaders = table.HeadersVisibility.HasFlag(DataGridHeadersVisibility.Column),
            IsRight = [.. columns.Select(c => UiColumn.GetAlignment(c.Column) == HorizontalAlignment.Right)],
            Stars = [.. columns.Select(c => c.Column.Width.IsStar ? c.Column.Width.Value : 0)],
            TreeColumn = tree is null ? -1 : columns.FindIndex(c => UiTreeList.GetIsTreeColumn(c.Column)), Rows = rows,
        }.Measured();

        void AddGroups(IEnumerable<object> items, int level)
        {
            foreach (var item in items)
            {
                if (item is not CollectionViewGroup group)
                {
                    AddRow(item);
                    continue;
                }
                rows.Add(new(WordRowKind.Group, [Show(group.Name, null, culture)], level));
                AddGroups(group.Items, level + 1);
                AddTotals(table.SummariesOf(group));
            }
        }

        void AddTotals(IReadOnlyList<SummaryCell> cells)
        {
            var totals = columns.Select(c => cells.FirstOrDefault(s => s.Column == c.Column)).ToArray();
            if (totals.Any(t => t is not null)) rows.Add(new(WordRowKind.Total, [.. totals.Select(t => t?.Text ?? "")], 0, [.. totals.Select(t => t?.Caption ?? "")]));
        }

        void AddRow(object row)
        {
            if (row != CollectionView.NewItemPlaceholder) rows.Add(new(WordRowKind.Data, [.. columns.Select((c, i) => Show(c.Read(row), formats[i], culture))], tree?.LevelOf(row) ?? 0));
        }
    }

    public static WordTable Of(ReportTable table)
    {
        var culture = CultureInfo.CurrentCulture;
        return new WordTable
        {
            Title = table.Name, Headers = [.. table.Headers],
            IsRight = [.. table.Headers.Select((_, c) => table.Rows.Any(r => r[c] is not null) && table.Rows.All(r => r[c] is null or byte or short or int or long or float or double or decimal))],
            Stars = new double[table.Headers.Count],
            Rows = [.. table.Rows.Select(r => new WordRow(WordRowKind.Data, [.. r.Select(v => Show(v, v is DateTime { TimeOfDay.Ticks: 0 } ? "d" : null, culture))]))],
        }.Measured();
    }

    private static string Show(object? value, string? format, CultureInfo culture)
    {
        if (value is bool flag) return flag ? "☑" : "☐";
        if (format?.StartsWith("{}", StringComparison.Ordinal) == true) format = format[2..];
        return string.IsNullOrEmpty(format) || value is null ? Convert.ToString(value, culture) ?? ""
            : format.Contains('{') ? string.Format(culture, format, value)
            : value is IFormattable formattable ? formattable.ToString(format, culture) : value.ToString() ?? "";
    }

    private WordTable Measured()
    {
        if (Headers.Length > MostColumns) throw new InvalidOperationException($"Word holds at most {MostColumns} columns, and the table shows {Headers.Length}. Hide some, or save it for Excel.");
        if (Rows.Count > MostRows) throw new InvalidOperationException($"Word holds at most {MostRows:N0} rows, and the table shows {Rows.Count:N0}. Filter it first, or save it for Excel.");
        var (plain, bold) = (new Typeface("Calibri"), new Typeface(new FontFamily("Calibri"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal));
        (_whole, _word) = (new double[Headers.Length], new double[Headers.Length]);
        for (var c = 0; c < Headers.Length; c++)
        {
            var cells = Rows.Where(r => r.Kind == WordRowKind.Data && r.Cells.Length == Headers.Length).Select(r => r.Cells[c]).Distinct().ToList();
            var strong = Rows.Where(r => r.Kind == WordRowKind.Total).Select(r => $"{r.Captions![c]} {r.Cells[c]}");
            if (ShowHeaders) strong = strong.Append(Headers[c]);
            var deepest = c == TreeColumn ? Rows.Max(r => r.Level) * Indent : 0;
            _whole[c] = CellPadding + deepest + Math.Max(Widest(cells.SelectMany(t => t.Split('\n')), plain), Widest(strong, bold));
            // A number is never broken. Text breaks at a space or after a hyphen.
            _word[c] = IsRight[c] ? _whole[c] : CellPadding + deepest + Math.Max(Widest(cells.SelectMany(Words), plain), Widest(strong.SelectMany(Words), bold));
        }
        return this;

        // Only the longest ones are measured. Word spaces letters a little wider than WPF does.
        static double Widest(IEnumerable<string> texts, Typeface face) => texts.OrderByDescending(t => t.Length).Take(40)
            .Select(t => new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, LetterSize * 96 / 72, Brushes.Black, 1).WidthIncludingTrailingWhitespace).DefaultIfEmpty(0).Max() * 1.03;
        static IEnumerable<string> Words(string text) => text.Split([' ', '\n', '\t']).SelectMany(w => w.Split('-').Select((part, i) => i == 0 ? part : "-" + part));
    }

    /// <summary>In 1/96 inch, for one level.</summary>
    public const double Indent = 12;

    /// <summary>Shares the width of the page: as much as each column needs, or less where text can go on in a next line.</summary>
    public (double[] Widths, double LetterSize) Fit(double room)
    {
        double whole = _whole.Sum(), word = _word.Sum(), stars = Stars.Sum();
        if (whole <= room) return ([.. _whole.Select((w, c) => stars > 0 ? w + (room - whole) * Stars[c] / stars : w)], LetterSize);
        if (word <= room) return ([.. _whole.Select((w, c) => _word[c] + (room - word) * (w - _word[c]) / (whole - word))], LetterSize);
        // The letters shrink, the edges of the cells do not.
        var edges = CellPadding * _word.Length;
        var scale = Math.Max(0, (room - edges) / (word - edges));
        return (scale > 0 ? [.. _word.Select(w => CellPadding + (w - CellPadding) * scale)] : [.. _word.Select(_ => room / _word.Length)],
            Math.Max(SmallestLetters, Math.Floor(LetterSize * scale * 2) / 2));
    }
}
