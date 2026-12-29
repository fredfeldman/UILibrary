using System.Globalization;
using System.Windows;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Columns and rows along the edge of a sheet, for cross-references. Zero leaves one of them out.</summary>
/// <param name="FirstRow">Number of the first row, for line numbers. Null uses letters: A to Z, then AA.</param>
public sealed record SheetZones(int Columns, int Rows = 0, int? FirstRow = null)
{
    /// <summary>The column of a point, from 1. A point outside the frame counts to the nearest one.</summary>
    public int ColumnAt(DiagramSheet sheet, Point point) => Index(point.X - sheet.Frame.X, sheet.Frame.Width, Columns) + 1;

    /// <summary>The label of the row of a point: a letter, or a line number.</summary>
    public string RowAt(DiagramSheet sheet, Point point) => RowLabel(Index(point.Y - sheet.Frame.Y, sheet.Frame.Height, Rows));

    internal string RowLabel(int row) => FirstRow is { } first ? (first + row).ToString(CultureInfo.InvariantCulture)
        : Letters(row);

    // After Z comes AA, as in a spreadsheet.
    private static string Letters(int row) => (row < 26 ? "" : Letters(row / 26 - 1)) + (char)('A' + row % 26);

    private static int Index(double distance, double length, int count) => Math.Clamp((int)(distance / length * count), 0, Math.Max(0, count - 1));
}
