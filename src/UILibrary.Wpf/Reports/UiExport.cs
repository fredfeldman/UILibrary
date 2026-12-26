using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Reports;

/// <summary>Writes tables to Excel, Word and CSV files, and diagrams, plans, charts, gauges and barcodes to pictures.</summary>
public static class UiExport
{
    /// <summary>Writes a file of the kind its extension names: .xlsx, .docx or .csv for a table, .png, .svg or .dxf for a wiring or piping diagram, and .png for anything else.</summary>
    public static void Save(FrameworkElement source, string path)
    {
        ArgumentNullException.ThrowIfNull(source);
        // In memory first, so that a problem does not damage a file that is already there.
        using var content = new MemoryStream();
        switch (Path.GetExtension(path).ToLowerInvariant(), source)
        {
            case (".xlsx", UiTable table): WriteExcel(table, content); break;
            case (".docx", UiTable table): WriteWord(table, content); break;
            case (".csv", UiTable table): WriteCsv(table, content); break;
            case (".svg", UiWiringDiagram diagram): DiagramPrinter.WriteSvg(diagram.Document, content, diagram.Zones, diagram.DeviceNote); break;
            case (".dxf", UiWiringDiagram diagram): DiagramPrinter.WriteDxf(diagram.Document, content, diagram.Zones, diagram.DeviceNote); break;
            case (".png", not UiTable): WritePng(source, content); break;
            default: throw new ArgumentException($"A {source.GetType().Name} cannot be saved as \"{Path.GetFileName(path)}\". Use .xlsx, .docx or .csv for a table, .png, .svg or .dxf for a wiring diagram, and .png for a chart or other drawing.", nameof(path));
        }
        File.WriteAllBytes(path, content.ToArray());
    }

    /// <summary>The rows and columns shown, as numbers, dates and text with the formats of the columns. Totals are left out.</summary>
    public static void WriteExcel(UiTable table, Stream target) => ExcelWriter.Write(TableData.Read(table, indent: true), target);

    /// <summary>One workbook with a sheet for each table.</summary>
    public static void WriteExcel(IReadOnlyList<ReportTable> tables, Stream target)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ExcelWriter.Write([.. tables.Select(t => new TableData(t.Name, t.Headers, new string?[t.Headers.Count], CultureInfo.CurrentCulture, t.Rows))], target);
    }

    /// <summary>Writes a workbook with a sheet for each table to an .xlsx file. A problem leaves a file that is already there as it is.</summary>
    public static void SaveExcel(IReadOnlyList<ReportTable> tables, string path)
    {
        using var content = new MemoryStream();
        WriteExcel(tables, content);
        File.WriteAllBytes(path, content.ToArray());
    }

    /// <summary>
    /// A Word document with the rows, groups, columns and totals shown, on the usual paper of the region. It lies on its side when the
    /// table is wide. For more than one table, use <see cref="UiReport.WriteWord"/>.
    /// </summary>
    public static void WriteWord(UiTable table, Stream target)
    {
        ArgumentNullException.ThrowIfNull(table);
        WriteWord([WordTable.Read(table)], table.Title, target);
    }

    /// <summary>One Word document with all tables, each below its name.</summary>
    public static void WriteWord(IReadOnlyList<ReportTable> tables, Stream target, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(tables);
        WriteWord([.. tables.Select(WordTable.Of)], title, target);
    }

    /// <summary>Writes all tables to a .docx file. A problem leaves a file that is already there as it is.</summary>
    public static void SaveWord(IReadOnlyList<ReportTable> tables, string path, string? title = null)
    {
        using var content = new MemoryStream();
        WriteWord(tables, content, title);
        File.WriteAllBytes(path, content.ToArray());
    }

    private static void WriteWord(WordTable[] tables, string? title, Stream target)
    {
        var (paper, margins) = (Printer.UsualPaper, new SheetMargins(15));
        var isWide = tables.Any(t => t.NaturalWidth > WordWriter.Room(paper, SheetOrientation.Portrait, margins).Width);
        var word = new WordWriter(title, paper, isWide ? SheetOrientation.Landscape : SheetOrientation.Portrait, margins);
        foreach (var table in tables) word.Table(table);
        word.Save(target);
    }

    /// <summary>
    /// The rows and columns shown, in UTF-8 with the separators of the user's region, as Excel expects them. Numbers have no
    /// currency or thousands signs. A program that opens the file decides what text means: Excel reads "-K1" as a formula.
    /// </summary>
    public static void WriteCsv(UiTable table, Stream target)
    {
        var data = TableData.Read(table);
        var culture = CultureInfo.CurrentCulture;
        var separator = culture.TextInfo.ListSeparator is { Length: 1 } own && own != culture.NumberFormat.NumberDecimalSeparator ? own : ";";
        using var writer = new StreamWriter(target, new UTF8Encoding(true), leaveOpen: true) { NewLine = "\r\n" };
        writer.WriteLine(string.Join(separator, data.Headers.Select(Quote)));
        foreach (var row in data.Rows) writer.WriteLine(string.Join(separator, row.Select(v => Quote(v is DateTime { TimeOfDay.Ticks: 0 } day ? day.ToString("d", culture) : Convert.ToString(v, culture) ?? ""))));

        string Quote(string text) => text.Contains(separator) || text.AsSpan().IndexOfAny("\"\r\n") >= 0 || text != text.Trim() ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }

    /// <summary>The whole diagram, plan, flow chart or organization chart, a program, a chart or gauge as large as on screen, or a barcode at its exact size, in the colors for paper.</summary>
    public static void WritePng(FrameworkElement source, Stream target) =>
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(Printer.Picture(source)) } }.Save(target);
}
