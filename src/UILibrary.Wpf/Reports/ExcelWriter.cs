using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace UILibrary.Wpf.Reports;

/// <summary>Writes a workbook: on each sheet a bold, frozen heading row with filters above the rows. No formulas.</summary>
internal static partial class ExcelWriter
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
        Package = "http://schemas.openxmlformats.org/package/2006/relationships", Office = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
    private const int MaxRows = 1_048_576, MaxText = 32_767, FirstStyle = 2, FirstFormat = 164;
    // Excel counts days from here without the 1900 leap day error.
    private static readonly DateTime FirstDate = new(1900, 3, 1), LastDate = new(9999, 12, 31);
    private const string ShortDate = "14", DateAndTime = "22"; // built in, and shown the way the user's region does

    public static void Write(TableData data, Stream target) => Write([data], target);

    public static void Write(IReadOnlyList<TableData> tables, Stream target)
    {
        if (tables.Count == 0) throw new ArgumentException("A workbook needs at least one table.", nameof(tables));
        foreach (var data in tables)
            if (data.Rows.Count + 1 > MaxRows) throw new InvalidOperationException($"Excel holds at most {MaxRows - 1:N0} rows below the headings, and the table shows {data.Rows.Count:N0}. Filter it first, or save as CSV.");
        var formats = new List<string>(); // in the order of their styles
        using var zip = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        Part("[Content_Types].xml", x =>
        {
            x.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
            Element(x, "Default", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
            Element(x, "Default", ("Extension", "xml"), ("ContentType", "application/xml"));
            Element(x, "Override", ("PartName", "/xl/workbook.xml"), ("ContentType", Office + "sheet.main+xml"));
            Element(x, "Override", ("PartName", "/xl/styles.xml"), ("ContentType", Office + "styles+xml"));
            for (var n = 1; n <= tables.Count; n++) Element(x, "Override", ("PartName", $"/xl/worksheets/sheet{Number(n)}.xml"), ("ContentType", Office + "worksheet+xml"));
        });
        Part("_rels/.rels", x =>
        {
            x.WriteStartElement("Relationships", Package);
            Element(x, "Relationship", ("Id", "rId1"), ("Type", Relations + "/officeDocument"), ("Target", "xl/workbook.xml"));
        });
        Part("xl/_rels/workbook.xml.rels", x =>
        {
            x.WriteStartElement("Relationships", Package);
            for (var n = 1; n <= tables.Count; n++) Element(x, "Relationship", ("Id", "rId" + Number(n)), ("Type", Relations + "/worksheet"), ("Target", $"worksheets/sheet{Number(n)}.xml"));
            Element(x, "Relationship", ("Id", "rId" + Number(tables.Count + 1)), ("Type", Relations + "/styles"), ("Target", "styles.xml"));
        });
        Part("xl/workbook.xml", x =>
        {
            x.WriteStartElement("workbook", Main);
            x.WriteStartElement("sheets", Main);
            var names = SheetNames(tables);
            for (var n = 1; n <= names.Count; n++)
            {
                x.WriteStartElement("sheet", Main);
                x.WriteAttributeString("name", names[n - 1]);
                x.WriteAttributeString("sheetId", Number(n));
                x.WriteAttributeString("r", "id", Relations, "rId" + Number(n));
                x.WriteEndElement();
            }
        });
        for (var n = 1; n <= tables.Count; n++) Part($"xl/worksheets/sheet{Number(n)}.xml", x => WriteSheet(x, tables[n - 1], formats));
        Part("xl/styles.xml", x => WriteStyles(x, formats));

        void Part(string path, Action<XmlWriter> write)
        {
            using var stream = zip.CreateEntry(path).Open();
            using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
            xml.WriteStartDocument(true);
            write(xml);
        }
    }

    private static void WriteSheet(XmlWriter x, TableData data, List<string> formats)
    {
        x.WriteStartElement("worksheet", Main);
        x.WriteStartElement("sheetViews", Main);
        x.WriteStartElement("sheetView", Main);
        x.WriteAttributeString("workbookViewId", "0");
        Element(x, "pane", ("ySplit", "1"), ("topLeftCell", "A2"), ("activePane", "bottomLeft"), ("state", "frozen"));
        x.WriteEndElement();
        x.WriteEndElement();
        if (data.Headers.Count > 0)
        {
            x.WriteStartElement("cols", Main);
            for (var c = 0; c < data.Headers.Count; c++)
            {
                // The first rows tell enough about the width.
                var longest = data.Rows.Take(500).Select(r => Convert.ToString(r[c], CultureInfo.InvariantCulture)!.Length).Append(data.Headers[c].Length + 3).Max();
                Element(x, "col", ("min", Number(c + 1)), ("max", Number(c + 1)), ("width", Number(Math.Clamp(longest + 2, 8, 60))), ("customWidth", "1"));
            }
            x.WriteEndElement();
        }
        x.WriteStartElement("sheetData", Main);
        WriteRow(1, [.. data.Headers]);
        for (var r = 0; r < data.Rows.Count; r++) WriteRow(r + 2, data.Rows[r]);
        x.WriteEndElement();
        if (data.Rows.Count > 0 && data.Headers.Count > 0) Element(x, "autoFilter", ("ref", $"A1:{Column(data.Headers.Count - 1)}{data.Rows.Count + 1}"));

        void WriteRow(int row, object?[] cells)
        {
            x.WriteStartElement("row", Main);
            x.WriteAttributeString("r", Number(row));
            for (var c = 0; c < cells.Length; c++)
                if (cells[c] is { } value) WriteCell(row, c, value);
            x.WriteEndElement();
        }

        void WriteCell(int row, int column, object value)
        {
            var (kind, text, format) = row == 1 ? ("text", (string)value, null) : CellOf(value, data.Formats[column], data.Culture);
            if (text == "") return;
            if (text.Length > MaxText) throw new InvalidOperationException($"The text in \"{data.Headers[column]}\", row {row - 1:N0}, is too long for Excel. Save as CSV.");
            x.WriteStartElement("c", Main);
            x.WriteAttributeString("r", $"{Column(column)}{row}");
            if (row == 1) x.WriteAttributeString("s", "1");
            else if (format is not null)
            {
                if (!formats.Contains(format)) formats.Add(format);
                x.WriteAttributeString("s", Number(FirstStyle + formats.IndexOf(format)));
            }
            if (kind == "text")
            {
                // Always as text: a tag such as -K1 must not become a formula.
                x.WriteAttributeString("t", "inlineStr");
                x.WriteStartElement("is", Main);
                x.WriteStartElement("t", Main);
                x.WriteAttributeString("xml", "space", null, "preserve");
                x.WriteString(Clean(text));
                x.WriteEndElement();
                x.WriteEndElement();
            }
            else
            {
                if (kind == "bool") x.WriteAttributeString("t", "b");
                x.WriteElementString("v", Main, text);
            }
            x.WriteEndElement();
        }
    }

    private static (string Kind, string Text, string? Format) CellOf(object value, string? format, CultureInfo culture)
    {
        switch (value)
        {
            case bool flag: return ("bool", flag ? "1" : "0", null);
            case DateOnly day: return Date(day.ToDateTime(default), ShortDate);
            case DateTimeOffset moment: return Date(moment.LocalDateTime, DateAndTime);
            case DateTime time: return Date(time, time.TimeOfDay == TimeSpan.Zero ? ShortDate : DateAndTime);
            case Enum: break;
            case double.NaN or double.PositiveInfinity or double.NegativeInfinity or float.NaN or float.PositiveInfinity or float.NegativeInfinity: break;
            case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                var text = Convert.ToString(value, CultureInfo.InvariantCulture)!;
                // Excel keeps 15 digits, so a longer number is only safe as text.
                if (value is not (float or double) && text.Count(char.IsDigit) > 15) break;
                return ("number", text, NumberFormat(format, culture));
        }
        return ("text", Convert.ToString(value, culture) ?? "", null);

        (string, string, string?) Date(DateTime time, string style) => time >= FirstDate && time <= LastDate
            ? ("number", time.ToOADate().ToString("R", CultureInfo.InvariantCulture), style) : ("text", time.ToString(culture), null);
    }

    /// <summary>The Excel form of a column's StringFormat, such as "N2", "C2" or "{0:0}%". Null when there is none.</summary>
    internal static string? NumberFormat(string? format, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(format)) return null;
        var (before, after) = ("", "");
        if (format.Contains('{'))
        {
            var match = Placeholder().Match(format.StartsWith("{}", StringComparison.Ordinal) ? format[2..] : format);
            if (!match.Success) return null;
            (before, format, after) = (Literal(match.Groups[1].Value), match.Groups[2].Value, Literal(match.Groups[3].Value));
            if (format == "") format = "General";
        }
        var numbers = culture.NumberFormat;
        string? core;
        if (Standard().Match(format) is { Success: true } standard)
        {
            var kind = char.ToUpperInvariant(format[0]);
            var digits = standard.Groups[1].Value is { Length: > 0 } given ? int.Parse(given, CultureInfo.InvariantCulture)
                : kind switch { 'C' => numbers.CurrencyDecimalDigits, 'P' => numbers.PercentDecimalDigits, _ => numbers.NumberDecimalDigits };
            if (digits > 30) return null;
            var places = digits == 0 ? "" : "." + new string('0', digits);
            core = kind switch { 'F' => "0" + places, 'P' => "0" + places + "%", _ => "#,##0" + places };
            if (kind == 'C')
            {
                var sign = Literal(numbers.CurrencySymbol);
                core = numbers.CurrencyPositivePattern switch { 0 => sign + core, 1 => core + sign, 2 => sign + Literal(" ") + core, _ => core + Literal(" ") + sign };
            }
        }
        else core = format == "General" || Custom().IsMatch(format) ? format : null;
        return core is null ? null : before + core + after;

        static string Literal(string text) => text == "" ? "" : $"\"{text.Replace("\"", "\"\\\"\"")}\"";
    }

    private static void WriteStyles(XmlWriter x, List<string> formats)
    {
        x.WriteStartElement("styleSheet", Main);
        var own = formats.Where(f => f is not (ShortDate or DateAndTime)).ToList();
        if (own.Count > 0)
        {
            x.WriteStartElement("numFmts", Main);
            x.WriteAttributeString("count", Number(own.Count));
            for (var i = 0; i < own.Count; i++) Element(x, "numFmt", ("numFmtId", Number(FirstFormat + i)), ("formatCode", Clean(own[i])));
            x.WriteEndElement();
        }
        x.WriteRaw("""<fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>""");
        x.WriteStartElement("cellXfs", Main);
        x.WriteAttributeString("count", Number(FirstStyle + formats.Count));
        Element(x, "xf", ("numFmtId", "0"), ("fontId", "0"), ("fillId", "0"), ("borderId", "0"), ("xfId", "0"));
        Element(x, "xf", ("numFmtId", "0"), ("fontId", "1"), ("fillId", "0"), ("borderId", "0"), ("xfId", "0"), ("applyFont", "1"));
        foreach (var format in formats)
            Element(x, "xf", ("numFmtId", own.IndexOf(format) is >= 0 and var i ? Number(FirstFormat + i) : format), ("fontId", "0"), ("fillId", "0"), ("borderId", "0"), ("xfId", "0"), ("applyNumberFormat", "1"));
        x.WriteEndElement();
    }

    // Excel refuses a file with the same name twice, whatever the case.
    private static List<string> SheetNames(IReadOnlyList<TableData> tables)
    {
        var names = new List<string>();
        foreach (var table in tables)
        {
            var (name, first) = (SheetName(table.Name), SheetName(table.Name));
            for (var n = 2; names.Contains(name, StringComparer.OrdinalIgnoreCase); n++)
            {
                var end = $" ({Number(n)})";
                name = first[..Math.Min(first.Length, 31 - end.Length)] + end;
            }
            names.Add(name);
        }
        return names;
    }

    // Excel's limits for the name of a sheet.
    private static string SheetName(string name)
    {
        var clean = Clean(string.Concat(name.Select(c => @"[]:*?/\".Contains(c) ? ' ' : c))).Trim().Trim('\'');
        return clean == "" || clean.Equals("History", StringComparison.OrdinalIgnoreCase) ? "Table" : clean[..Math.Min(31, clean.Length)];
    }

    // Leaves out what XML cannot hold. Pairs of surrogates, such as emoji, stay.
    internal static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i])) clean.Append(text[i]);
            else if (i + 1 < text.Length && char.IsSurrogatePair(text[i], text[i + 1])) clean.Append(text[i]).Append(text[++i]);
        }
        return clean.ToString();
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Column(int index) => index < 26 ? ((char)('A' + index)).ToString() : Column(index / 26 - 1) + (char)('A' + index % 26);

    private static void Element(XmlWriter x, string name, params (string Name, string Value)[] attributes)
    {
        x.WriteStartElement(name, x.LookupPrefix(Main) is not null ? Main : x.LookupPrefix(Package) is not null ? Package : "http://schemas.openxmlformats.org/package/2006/content-types");
        foreach (var (key, value) in attributes) x.WriteAttributeString(key, value);
        x.WriteEndElement();
    }

    [GeneratedRegex(@"^([^{}]*)\{0(?:,-?\d+)?(?::([^{}]*))?\}([^{}]*)$")]
    private static partial Regex Placeholder();
    [GeneratedRegex(@"^[NnFfCcPp](\d{0,2})$")]
    private static partial Regex Standard();
    [GeneratedRegex(@"^[0#,]*\.?[0#]*%?$")]
    private static partial Regex Custom();
}
