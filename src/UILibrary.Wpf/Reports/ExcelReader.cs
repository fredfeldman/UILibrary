using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace UILibrary.Wpf.Reports;

/// <summary>Reads the values of a workbook. Names count without their namespace, because there are two sets of those.</summary>
internal static partial class ExcelReader
{
    private const int MaxColumns = 16_384;
    // A small file can grow without end when it is unpacked.
    private const long MaxPart = 1L << 30;

    private sealed record Sheet(string Name, string Part, bool IsHidden);

    public static IReadOnlyList<ReportTable> Read(Stream source)
    {
        try
        {
            using var zip = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
            var (sheets, starts1904) = ReadWorkbook(zip);
            var (texts, dates) = (ReadTexts(zip), ReadDateStyles(zip));
            var shown = sheets.Where(s => !s.IsHidden).ToList();
            return [.. (shown.Count > 0 ? shown : sheets).Select(s => UiImport.TableFrom(s.Name, ReadSheet(zip, s.Part, texts, dates, starts1904))).Where(t => t.Headers.Count > 0)];
        }
        catch (Exception e) when (e is XmlException or FormatException or OverflowException) { throw new InvalidDataException("The workbook is damaged: " + e.Message, e); }
        catch (InvalidDataException e) when (e.InnerException is null && !e.Message.StartsWith("The workbook", StringComparison.Ordinal))
        {
            throw new InvalidDataException("The workbook cannot be read. It is damaged, has a password, or is of another kind than .xlsx.", e);
        }
    }

    private static XmlReader? Open(ZipArchive zip, string part)
    {
        if (zip.GetEntry(part) is not { } entry) return null;
        if (entry.Length > MaxPart) throw new InvalidDataException("The workbook is too large to read.");
        return XmlReader.Create(entry.Open(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, CloseInput = true, IgnoreComments = true, IgnoreProcessingInstructions = true });
    }

    private static (List<Sheet> Sheets, bool Starts1904) ReadWorkbook(ZipArchive zip)
    {
        var parts = new Dictionary<string, string>();
        using (var x = Open(zip, "xl/_rels/workbook.xml.rels"))
            while (x?.Read() == true)
                if (x is { NodeType: XmlNodeType.Element, LocalName: "Relationship" } && x.GetAttribute("Id") is { } id && x.GetAttribute("Target") is { } target)
                    parts[id] = target.StartsWith('/') ? target[1..] : "xl/" + (target.StartsWith("./", StringComparison.Ordinal) ? target[2..] : target);

        using var book = Open(zip, "xl/workbook.xml") ?? throw new InvalidDataException("The workbook has no list of sheets.");
        var (sheets, starts1904) = (new List<Sheet>(), false);
        while (book.Read())
        {
            if (book.NodeType != XmlNodeType.Element) continue;
            if (book.LocalName == "workbookPr") starts1904 = IsTrue(book.GetAttribute("date1904"));
            if (book.LocalName != "sheet") continue;
            var (name, state, part) = (book.GetAttribute("name") ?? "", book.GetAttribute("state"), (string?)null);
            while (book.MoveToNextAttribute())
                if (book is { LocalName: "id", NamespaceURI.Length: > 0 }) part = parts.GetValueOrDefault(book.Value);
            // A sheet with only a chart has another kind of part, without rows.
            if (part is not null) sheets.Add(new Sheet(name, part, state is "hidden" or "veryHidden"));
        }
        return (sheets, starts1904);
    }

    private static bool IsTrue(string? value) => value is "1" or "true";

    private static List<string> ReadTexts(ZipArchive zip)
    {
        var texts = new List<string>();
        using var x = Open(zip, "xl/sharedStrings.xml");
        while (x?.Read() == true)
            if (x is { NodeType: XmlNodeType.Element, LocalName: "si" }) texts.Add(ReadText(x));
        return texts;
    }

    /// <summary>All letters of an element with formatted parts, without the reading help of Japanese.</summary>
    private static string ReadText(XmlReader x)
    {
        var text = new StringBuilder();
        using var inner = x.ReadSubtree();
        var skip = 0;
        while (inner.Read())
        {
            if (inner is { NodeType: XmlNodeType.Element, LocalName: "rPh", IsEmptyElement: false }) skip++;
            else if (inner is { NodeType: XmlNodeType.EndElement, LocalName: "rPh" }) skip--;
            else if (skip == 0 && inner.NodeType is (XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA)) text.Append(inner.Value);
        }
        // Excel writes a control character as _x000D_.
        return Escaped().Replace(text.ToString(), m => ((char)int.Parse(m.Groups[1].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
    }

    /// <summary>For each style of a cell whether it shows a date or a time.</summary>
    private static List<bool> ReadDateStyles(ZipArchive zip)
    {
        var (own, styles, inCells) = (new Dictionary<int, bool>(), new List<bool>(), false);
        using var x = Open(zip, "xl/styles.xml");
        while (x?.Read() == true)
        {
            if (x.LocalName == "cellXfs") inCells = x is { NodeType: XmlNodeType.Element, IsEmptyElement: false };
            if (x.NodeType != XmlNodeType.Element) continue;
            if (x.LocalName == "numFmt") own[Number(x.GetAttribute("numFmtId"))] = IsDate(x.GetAttribute("formatCode") ?? "");
            else if (inCells && x.LocalName == "xf")
            {
                var id = Number(x.GetAttribute("numFmtId"));
                styles.Add(own.TryGetValue(id, out var isDate) ? isDate : id is >= 14 and <= 22 or >= 27 and <= 36 or 45 or 47 or >= 50 and <= 58);
            }
        }
        return styles;

        static int Number(string? text) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    /// <summary>Whether a format has letters of a date outside of its fixed texts. Hours past 24, as in [h]:mm, are an amount of time and stay a number.</summary>
    internal static bool IsDate(string format) =>
        !Elapsed().IsMatch(format) && FixedText().Replace(format.Split(';')[0], "").IndexOfAny(['y', 'm', 'd', 'h', 's', 'Y', 'M', 'D', 'H', 'S']) >= 0;

    private static IEnumerable<object?[]> ReadSheet(ZipArchive zip, string part, List<string> texts, List<bool> dates, bool starts1904)
    {
        using var x = Open(zip, part);
        var row = new List<object?>();
        while (x?.Read() == true)
        {
            if (x is { NodeType: XmlNodeType.EndElement, LocalName: "row" } && row.Count > 0)
            {
                yield return [.. row];
                row.Clear();
            }
            if (x is not { NodeType: XmlNodeType.Element, LocalName: "c" }) continue;
            // A cell without its place follows the one before.
            var column = x.GetAttribute("r") is { } place ? ColumnOf(place) : row.Count;
            if (column >= MaxColumns) throw new InvalidDataException("The workbook has a cell outside of its sheet.");
            var (kind, style) = (x.GetAttribute("t"), int.TryParse(x.GetAttribute("s"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ? s : 0);
            var value = ReadCell(x, kind, style >= 0 && style < dates.Count && dates[style]);
            if (value is null) continue;
            while (row.Count <= column) row.Add(null);
            row[column] = value;
        }

        object? ReadCell(XmlReader x, string? kind, bool isDate)
        {
            if (x.IsEmptyElement) return null;
            string? text = null;
            using (var cell = x.ReadSubtree())
            {
                cell.Read();
                while (cell.Read())
                {
                    if (cell.NodeType != XmlNodeType.Element) continue;
                    if (cell.LocalName is "v" or "is") text = ReadText(cell);
                }
            }
            if (text is null) return null;
            switch (kind)
            {
                case "s": return int.Parse(text, CultureInfo.InvariantCulture) is var index && index >= 0 && index < texts.Count ? texts[index] : throw new InvalidDataException("The workbook has a cell without its text.");
                case "b": return IsTrue(text.Trim());
                case "d": return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : text;
                case "str" or "inlineStr" or "e": return text;
            }
            if (text.Trim() == "") return null;
            var number = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            return isDate ? DateOf(number, starts1904) : number;
        }
    }

    private static object DateOf(double days, bool starts1904)
    {
        if (days is >= 0 and < 1 && !starts1904) return TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(Math.Min(86_399, Math.Round(days * 86_400))));
        if (starts1904) days += 1462;
        // Excel takes 1900 for a leap year.
        else if (days < 60) days++;
        if (days is < 0 or >= 2_958_466) return days;
        // Rounded, because a time of day is seldom an exact fraction.
        var date = DateTime.FromOADate(Math.Floor(days));
        return date.AddSeconds(Math.Round((days - Math.Floor(days)) * 86_400, 3));
    }

    private static int ColumnOf(string place)
    {
        var column = 0;
        foreach (var letter in place)
        {
            if (!char.IsAsciiLetter(letter)) break;
            column = Math.Min(MaxColumns + 1, column * 26 + (char.ToUpperInvariant(letter) - 'A' + 1));
        }
        return Math.Max(0, column - 1);
    }

    [GeneratedRegex("_x([0-9A-Fa-f]{4})_")]
    private static partial Regex Escaped();
    [GeneratedRegex(@"\[[hms]+\]", RegexOptions.IgnoreCase)]
    private static partial Regex Elapsed();
    [GeneratedRegex("\"[^\"]*\"|\\[[^\\]]*\\]|\\\\.|_.|\\*.|General", RegexOptions.IgnoreCase)]
    private static partial Regex FixedText();
}
