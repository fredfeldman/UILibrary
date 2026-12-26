using System.Globalization;
using System.IO;
using System.Text;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Reports;

/// <summary>Reads tables from Excel workbooks and CSV files. <see cref="UiTable.ImportRows"/> puts them into a table on screen.</summary>
public static class UiImport
{
    internal const string FileFilter = "Tables (*.xlsx;*.xlsm;*.csv;*.tsv;*.txt)|*.xlsx;*.xlsm;*.csv;*.tsv;*.txt|All files (*.*)|*.*";

    /// <summary>
    /// Reads a file by its extension: the visible sheets of an .xlsx or .xlsm workbook, or the one table of a text file. It may be open in Excel.
    /// A file that is damaged or of another kind gives an <see cref="InvalidDataException"/>.
    /// </summary>
    public static IReadOnlyList<ReportTable> Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".xlsx" or ".xlsm" => ReadExcel(file),
            ".xls" or ".xlsb" or ".ods" => throw new InvalidDataException($"\"{Path.GetFileName(path)}\" is a workbook of another kind. Save it as .xlsx in Excel first."),
            _ => [ReadCsv(file, Path.GetFileNameWithoutExtension(path))],
        };
    }

    /// <summary>
    /// The visible sheets of a workbook that have something in them. The first row with a value has the headings. Values are texts, numbers as <see cref="double"/>,
    /// <see cref="DateTime"/>, <see cref="TimeOnly"/> and <see cref="bool"/>. A formula gives the result that Excel saved.
    /// </summary>
    /// <param name="source">A stream that can seek, such as a file.</param>
    public static IReadOnlyList<ReportTable> ReadExcel(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ExcelReader.Read(source);
    }

    /// <summary>
    /// The rows of a CSV file as texts. The first line that is not empty has the headings. Commas, semicolons, tabs and bars are recognized as separators, and UTF-8, UTF-16 and the
    /// older encoding of the region as letters.
    /// </summary>
    public static ReportTable ReadCsv(Stream source, string name = "Table")
    {
        ArgumentNullException.ThrowIfNull(source);
        using var content = new MemoryStream();
        source.CopyTo(content);
        var text = Decode(content.ToArray());
        char? separator = null;
        // Excel writes and reads this first line.
        if (text.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && text.Length > 4 && text[4] is not ('\r' or '\n'))
        {
            separator = text[4];
            text = text[5..].TrimStart('\r', '\n');
        }
        return TableFrom(name, ClipboardTable.Parse(text, separator ?? SeparatorOf(text)).Select(r => r.ToArray<object?>()));
    }

    private static string Decode(byte[] bytes)
    {
        if (bytes is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes is [0xFE, 0xFF, ..]) return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        var start = bytes is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0;
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, start, bytes.Length - start); }
        catch (DecoderFallbackException) { }
        // Excel saves "CSV" without UTF-8 this way.
        var page = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return (CodePagesEncodingProvider.Instance.GetEncoding(page) ?? Encoding.Latin1).GetString(bytes);
    }

    /// <summary>The sign that parts the headings and most of the first lines into the same number of cells.</summary>
    private static char SeparatorOf(string text)
    {
        // Enough lines to tell, without reading a large file several times.
        var start = text[..Math.Min(text.Length, 20_000)];
        var best = (Char: ',', Same: 0, Width: 1);
        foreach (var candidate in new[] { ';', '\t', ',', '|' })
        {
            var rows = ClipboardTable.Parse(start, candidate).Where(r => r.Exists(c => c != "")).Take(20).ToList();
            if (rows.Count == 0 || rows[0].Count < 2) continue;
            // The last line can be cut off.
            var same = rows.Count(r => r.Count == rows[0].Count);
            if (same > best.Same || same == best.Same && rows[0].Count > best.Width) best = (candidate, same, rows[0].Count);
        }
        return best.Char;
    }

    /// <summary>Takes the first row that is not empty as the headings, and leaves out empty rows and empty columns at the end.</summary>
    internal static ReportTable TableFrom(string name, IEnumerable<object?[]> rows)
    {
        var filled = rows.Where(r => r.Any(c => c is not (null or ""))).ToList();
        if (filled.Count == 0) return new ReportTable(name, [], []);
        var width = filled.Max(r => Array.FindLastIndex(r, c => c is not (null or "")) + 1);
        string[] headers = [.. Enumerable.Range(0, width).Select(c => (Convert.ToString(filled[0].ElementAtOrDefault(c), CultureInfo.CurrentCulture) ?? "").Trim())];
        return new ReportTable(name, headers, [.. filled.Skip(1).Select(r =>
        {
            var row = new object?[width];
            Array.Copy(r, row, Math.Min(width, r.Length));
            return row;
        })]);
    }
}
