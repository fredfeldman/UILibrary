using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Tests;

public class ImportTests
{
    public enum Use { Power, Control }
    public class Wire : IDataErrorInfo
    {
        public string Number { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public double Length { get; set; } = 1;
        public int Cores { get; set; } = 1;
        public DateTime? Tested { get; set; }
        public DateOnly Due { get; set; }
        public Use Use { get; set; }
        public bool Shielded { get; set; }
        public decimal Loss { get; set; }
        public string Error => "";
        public string this[string column] => column == nameof(Cores) && Cores > 100 ? "Too many cores" : "";
    }

    private sealed class Table : UiTable
    {
        public string? File;
        public List<string> Messages = [];
        protected override string? AskForImportFile() => File;
        protected override void ShowImportMessage(string message) => Messages.Add(message);
    }

    private static Table Make(IEnumerable<Wire>? rows = null)
    {
        var table = new Table { AutoGenerateColumns = false, CanUserAddRows = false, AllowBlockEdit = true, Title = "Wires" };
        DataGridTextColumn Text(string header, string path, string? band = null, string? format = null)
        {
            var column = new DataGridTextColumn { Header = header, Binding = new Binding(path) { StringFormat = format, ValidatesOnDataErrors = true } };
            UiColumn.SetBand(column, band);
            return column;
        }
        table.Columns.Add(Text("Wire", "Number"));
        table.Columns.Add(Text("Device", "From", "From"));
        table.Columns.Add(Text("Device", "To", "To"));
        table.Columns.Add(new UiNumberColumn { Header = "Length", Binding = new Binding("Length") { StringFormat = "{0:N1} m" } });
        table.Columns.Add(Text("Cores", "Cores"));
        table.Columns.Add(new UiDateColumn { Header = "Tested", Binding = new Binding("Tested") });
        table.Columns.Add(new UiDateColumn { Header = "Due", Binding = new Binding("Due") });
        table.Columns.Add(new UiComboColumn { Header = "Use", Binding = new Binding("Use") });
        table.Columns.Add(new UiToggleColumn { Header = "Shielded", Binding = new Binding("Shielded") });
        table.Columns.Add(Text("Loss", "Loss", format: "P1"));
        table.ItemsSource = new ObservableCollection<Wire>(rows ?? []);
        return table;
    }

    private static Wire[] Samples() =>
    [
        new() { Number = "W1", From = "-K1", To = "=1+2", Length = 2.5, Cores = 3, Tested = new DateTime(2026, 3, 4), Due = new DateOnly(2026, 5, 6), Use = Use.Control, Shielded = true, Loss = 0.031m },
        new() { Number = "007", From = "a \"b\", c;d", To = "two\nlines", Length = 1000.25, Due = new DateOnly(2027, 1, 2) },
    ];

    private static List<Wire> Wires(UiTable table) => [.. table.Items.Cast<Wire>()];
    private static string Line(Wire w) => string.Join("|", w.Number, w.From, w.To, w.Length, w.Cores, w.Tested, w.Due, w.Use, w.Shielded, w.Loss);

    private static MemoryStream Bytes(string text, Encoding? encoding = null) => new([.. (encoding ?? new UTF8Encoding(false)).GetPreamble(), .. (encoding ?? new UTF8Encoding(false)).GetBytes(text)]);
    private static string Shown(ReportTable table) => string.Join("/", table.Rows.Prepend([.. table.Headers]).Select(r => string.Join("|", r.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture)))));

    [Theory, InlineData(".xlsx"), InlineData(".csv")]
    public void What_a_table_exports_it_reads_back(string kind) => Wpf.Run(_ =>
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + kind);
        try
        {
            UiExport.Save(Make(Samples()), path);
            var table = Make();
            var result = table.ImportFile(path);
            Assert.Equal((TableEditKind.Import, 2), (result.Kind, result.AddedRows.Count));
            Assert.Empty(result.UnknownHeaders);
            Assert.Empty(result.Rejected);
            Assert.Equal(Samples().Select(Line), Wires(table).Select(Line));
            table.Undo();
            Assert.Empty(Wires(table));
            table.Redo();
            Assert.Equal(2, Wires(table).Count);
        }
        finally { File.Delete(path); }
    });

    [Theory]
    [InlineData("a,b\n1,\"x,\"\"y\"\"\"\n", "a|b/1|x,\"y\"")]
    [InlineData("a;b\r\n1,5;2,5\r\n3,5;4,5", "a|b/1,5|2,5/3,5|4,5")]
    [InlineData("a\tb\n1\t2", "a|b/1|2")]
    [InlineData("a|b\n1|2", "a|b/1|2")]
    [InlineData("sep=;\na;b,c\n1;2", "a|b,c/1|2")]
    [InlineData("\n\na,b,,\n\n1,,,\n", "a|b/1|")]
    [InlineData("only\none", "only/one")]
    [InlineData("a,b\n1", "a|b/1|")]
    [InlineData("", "")]
    public void Csv_of_many_kinds(string text, string expected) => Assert.Equal(expected, Shown(UiImport.ReadCsv(Bytes(text))));

    [Fact]
    public void Csv_in_the_encodings_of_excel()
    {
        foreach (var encoding in new Encoding[] { new UTF8Encoding(true), new UTF8Encoding(false), Encoding.Unicode, Encoding.BigEndianUnicode })
            Assert.Equal("Größe|mm²/å|µ", Shown(UiImport.ReadCsv(Bytes("Größe,mm²\nå,µ", encoding))));
        // As Windows saved texts before UTF-8.
        Assert.Equal("Größe|mm²/å|µ", Shown(UiImport.ReadCsv(new MemoryStream(Encoding.Latin1.GetBytes("Größe,mm²\nå,µ")))));
    }

    private static MemoryStream Workbook(string sheet, string styles = "", string strings = "", string book = "", string extraSheets = "")
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Part(string name, string text)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(text);
            }
            const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
            Part("xl/workbook.xml", $"<workbook {ns}>{book}<sheets>{extraSheets}<sheet name=\"Main\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Part("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"/xl/worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Target=\"worksheets/sheet2.xml\"/></Relationships>");
            Part("xl/worksheets/sheet1.xml", $"<worksheet {ns}><sheetData>{sheet}</sheetData></worksheet>");
            Part("xl/worksheets/sheet2.xml", $"<worksheet {ns}><sheetData><row><c t=\"str\"><v>Hidden</v></c></row></sheetData></worksheet>");
            if (styles != "") Part("xl/styles.xml", $"<styleSheet {ns}>{styles}</styleSheet>");
            if (strings != "") Part("xl/sharedStrings.xml", $"<sst {ns}>{strings}</sst>");
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Excel_cells_of_every_kind()
    {
        const string styles = "<numFmts><numFmt numFmtId=\"164\" formatCode=\"yyyy\\-mm\\-dd hh:mm\"/><numFmt numFmtId=\"165\" formatCode=\"0.0 &quot;mm&quot;\"/><numFmt numFmtId=\"166\" formatCode=\"[h]:mm\"/></numFmts>"
            + "<cellStyleXfs><xf numFmtId=\"14\"/></cellStyleXfs><cellXfs><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/><xf numFmtId=\"164\"/><xf numFmtId=\"165\"/><xf numFmtId=\"166\"/><xf numFmtId=\"20\"/></cellXfs>";
        const string strings = "<si><t>Wire</t></si><si><r><t xml:space=\"preserve\">Two </t></r><r><rPr><b/></rPr><t>parts</t></r><rPh sb=\"0\" eb=\"1\"><t>no</t></rPh></si>";
        var table = Assert.Single(UiImport.ReadExcel(Workbook(
            "<row r=\"2\"><c r=\"B2\" t=\"s\"><v>0</v></c><c r=\"C2\" t=\"inlineStr\"><is><t>In_x000A_line</t></is></c><c r=\"E2\"><v>2026</v></c></row>"
            + "<row r=\"4\"><c r=\"B4\" t=\"s\"><v>1</v></c><c r=\"C4\"><f>1+1</f><v>2</v></c><c r=\"D4\" s=\"1\"><v>46085</v></c><c r=\"E4\" s=\"2\"><v>46085.5</v></c></row>"
            + "<row r=\"5\"><c r=\"B5\" s=\"3\"><v>1.5</v></c><c r=\"C5\" s=\"4\"><v>1.25</v></c><c r=\"D5\" t=\"b\"><v>1</v></c><c r=\"E5\" t=\"e\"><v>#N/A</v></c><c r=\"F5\" s=\"5\"><v>0.75</v></c></row>",
            styles, strings, extraSheets: "<sheet name=\"Old\" sheetId=\"2\" state=\"hidden\" r:id=\"rId2\"/>")));
        Assert.Equal("Main", table.Name);
        Assert.Equal(["", "Wire", "In\nline", "", "2026", ""], table.Headers);
        Assert.Equal([null, "Two parts", 2.0, new DateTime(2026, 3, 4), new DateTime(2026, 3, 4, 12, 0, 0), null], table.Rows[0]);
        Assert.Equal([null, 1.5, 1.25, true, "#N/A", new TimeOnly(18, 0)], table.Rows[1]);

        // The years of old Macs.
        var mac = UiImport.ReadExcel(Workbook("<row><c t=\"str\"><v>Day</v></c></row><row><c s=\"1\"><v>44623</v></c></row>", styles, book: "<workbookPr date1904=\"1\"/>"))[0];
        Assert.Equal(new DateTime(2026, 3, 4), mac.Rows[0][0]);
        Assert.True(ExcelReader.IsDate("[$-409]d/m/yy;@"));
        Assert.False(ExcelReader.IsDate("[Red]0.00\" days\""));
    }

    [Fact]
    public void Broken_files_say_what_is_wrong()
    {
        Assert.Throws<InvalidDataException>(() => UiImport.ReadExcel(new MemoryStream([0xD0, 0xCF, 0x11, 0xE0, 1, 2, 3, 4])));
        Assert.Throws<InvalidDataException>(() => UiImport.ReadExcel(new MemoryStream()));
        Assert.Throws<InvalidDataException>(() => UiImport.ReadExcel(Workbook("<row><c t=\"s\"><v>99</v></c></row>")));
        Assert.Throws<InvalidDataException>(() => UiImport.ReadExcel(Workbook("<row><c><v>abc</v></c></row>")));
        Assert.Throws<InvalidDataException>(() => UiImport.ReadExcel(Workbook("<row><c></row>")));
        Assert.Throws<InvalidDataException>(() => UiImport.ReadExcel(Workbook("<row><c r=\"ZZZZZZZZZ1\"><v>1</v></c></row>")));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xls");
        File.WriteAllText(path, "x");
        try { Assert.Contains(".xlsx", Assert.Throws<InvalidDataException>(() => UiImport.Read(path)).Message); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Values_that_do_not_fit_leave_the_start_and_unknown_headings_are_named() => Wpf.Run(window =>
    {
        var table = Make(Samples());
        window.Content = table;
        Wpf.Settle();
        var result = table.ImportRows(new ReportTable("x", ["wire", "Cores", "Length", "Remark", "Use", "To: device"], [["W9", 2.5, "3.5 m", "?", "control", "-X1"], ["W10", 200.0, null, "", "Nothing", null]]));
        Assert.Equal(["Remark"], result.UnknownHeaders);
        Assert.Equal(["2.5", "200", "Nothing"], result.Rejected.Select(r => r.Text).Order(StringComparer.Ordinal).Order(Comparer<string>.Create((a, b) => a.Length - b.Length)));
        var (first, second) = (Wires(table)[2], Wires(table)[3]);
        Assert.Equal(("W9", 1, 3.5, Use.Control, "-X1"), (first.Number, first.Cores, first.Length, first.Use, first.To));
        Assert.Equal(("W10", 1, 1.0), (second.Number, second.Cores, second.Length));

        Assert.False(table.ImportRows(new ReportTable("x", ["Nothing"], [["1"]])).HasChanges);
        var given = table.ImportRows(new ReportTable("x", ["Draht"], [["W11"]]), new Dictionary<string, DataGridColumn> { ["Draht"] = table.Columns[0] });
        Assert.Equal("W11", ((Wire)given.AddedRows[0]).Number);
        table.IsReadOnly = true;
        Assert.False(table.CanImportRows);
        Assert.False(table.ImportRows(new ReportTable("x", ["Wire"], [["1"]])).HasChanges);
    });

    [Fact]
    public void The_button_asks_for_a_file_and_says_what_went_wrong() => Wpf.Run(window =>
    {
        var table = Make();
        table.ShowImportButton = true;
        window.Content = table;
        Wpf.Settle();
        Assert.True(((FrameworkElement)table.Template.FindName("Import", table)).IsVisible);
        UiTable.ImportCommand.Execute(null, table); // canceled
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        try
        {
            void Import(string text)
            {
                File.WriteAllText(path, text);
                table.File = path;
                UiTable.ImportCommand.Execute(null, table);
            }
            Import("Wire,Cores\nW1,2");
            Assert.Empty(table.Messages);
            Assert.Single(Wires(table));
            Import("Wire,Cores,Note\nW2,x,y");
            Assert.Contains("Cores: “x”", table.Messages[^1]);
            Assert.Contains("Note", table.Messages[^1]);
            Import("Other,Thing\n1,2");
            Assert.Contains("Other, Thing", table.Messages[^1]);
            table.File = path + ".gone";
            UiTable.ImportCommand.Execute(null, table);
            Assert.Equal(3, table.Messages.Count);
        }
        finally { File.Delete(path); }
    });

    [Fact]
    public void Many_rows_take_little_time() => Wpf.Run(window =>
    {
        var table = Make();
        window.Content = table;
        Wpf.Settle();
        var data = new ReportTable("x", ["Wire", "Length", "Cores"], [.. Enumerable.Range(0, 20_000).Select(i => new object?[] { "W" + i, i / 10.0, 3.0 })]);
        var watch = Stopwatch.StartNew();
        table.ImportRows(data);
        table.SortBy(table.Columns[0], ListSortDirection.Ascending);
        Assert.Equal("W10", Wires(table)[10].Number);
        table.Undo();
        Assert.Empty(Wires(table));
        table.Redo();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), watch.Elapsed.ToString());
    });
}
