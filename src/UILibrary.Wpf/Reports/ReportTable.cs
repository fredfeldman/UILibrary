namespace UILibrary.Wpf.Reports;

/// <summary>A table without a control, for lists that are not on screen. <see cref="UiExport.WriteExcel(IReadOnlyList{ReportTable}, System.IO.Stream)"/> and <see cref="ReportPages"/> take it.</summary>
/// <param name="Rows">Cells are text, numbers, dates or null, as many as there are headers.</param>
public sealed record ReportTable(string Name, IReadOnlyList<string> Headers, IReadOnlyList<object?[]> Rows);
