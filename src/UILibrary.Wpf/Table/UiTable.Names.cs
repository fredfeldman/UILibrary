using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Table;

// What screen readers call a row, and a cell that shows no text. WPF would take the ToString of the object.
public partial class UiTable
{
    // Off until a program asks for the table through UI Automation, so that it costs nothing without one.
    private bool _namesRows;
    // Their cells are made or filled by the next layout.
    private readonly HashSet<DataGridRow> _rowsToName = [];
    private int _nameStamp;
    private List<(DataGridColumn Column, Func<object, object?> Read)>? _nameColumns;

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        if (!_namesRows)
        {
            _namesRows = true;
            LayoutUpdated += OnLayoutUpdatedForNames;
            RefreshNames();
        }
        return base.OnCreateAutomationPeer();
    }

    private void RefreshNames()
    {
        _nameColumns = null;
        foreach (var row in _liveRows) ShowName(row);
    }

    // Only for rows in view. They have no shared event for it, so columns are compared after each layout, as in UiTableStrip.
    private void OnLayoutUpdatedForNames(object? sender, EventArgs e)
    {
        var hash = new HashCode();
        foreach (var column in Columns)
        {
            hash.Add(column.DisplayIndex);
            hash.Add(column.Visibility);
        }
        // Scrolling sideways then makes other cells.
        if (EnableColumnVirtualization) hash.Add(HorizontalOffset);
        var stamp = hash.ToHashCode();
        if (stamp != _nameStamp)
        {
            _nameStamp = stamp;
            RefreshNames();
        }
        foreach (var row in _rowsToName) NameCells(row);
        _rowsToName.Clear();
    }

    private void ShowName(DataGridRow row)
    {
        if (!_namesRows || row.Item is null) return;
        SetName(row, NameOf(row.Item));
        NameCells(row);
    }

    // A name from the app, such as by RowStyle or CellStyle, stays. SetCurrentValue keeps the two apart, and lets the app set one later.
    private static void SetName(DependencyObject container, string name)
    {
        if (DependencyPropertyHelper.GetValueSource(container, AutomationProperties.NameProperty).BaseValueSource == BaseValueSource.Default)
            container.SetCurrentValue(AutomationProperties.NameProperty, name);
    }

    private void NameCells(DataGridRow row)
    {
        if (row.Item is null) return;
        foreach (var column in Columns)
            if (column.GetCellContent(row) is { Parent: DataGridCell cell } content)
                // WPF takes the text of a plain text cell, which is always up to date.
                SetName(cell, !cell.IsEditing && content is TextBlock { Text.Length: > 0 } ? "" : NameOfCell(row.Item, column, content));
    }

    private string NameOfCell(object item, DataGridColumn column, FrameworkElement content)
    {
        var header = TableData.TitleOf(column) is { Length: > 0 } title ? title : UiTexts.Fill($"Column {column.DisplayIndex + 1}");
        if (item == CollectionView.NewItemPlaceholder) return header;
        // What the cell shows goes before what a copy of it would hold.
        if (content is UiInstrument instrument) return instrument.Description is { Length: > 0 } words ? words : header;
        if (content is ContentPresenter && string.Join(" ", TextsIn(content)) is { Length: > 0 } shown) return shown;
        var culture = Culture;
        if ((_nameColumns ??= TableData.ColumnsOf(this, culture)).Find(c => c.Column == column).Read is { } read)
            return read(item) switch
            {
                bool flag when column is not DataGridTextColumn => $"{header}: {(flag ? UiTexts.Get("Yes") : UiTexts.Get("No"))}",
                var value => TableData.TextOf(value, TableData.FormatOf(column), culture) is { } text && !string.IsNullOrWhiteSpace(text) ? text : $"{header}: {UiTexts.Get("blank")}",
            };
        return AutomationProperties.GetName(content) is { Length: > 0 } name ? name : header;
    }

    // Without icons, which are letters of a font for private use.
    private static IEnumerable<string> TextsIn(DependencyObject element)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is TextBlock text)
            {
                if (!string.IsNullOrWhiteSpace(text.Text) && !text.Text.All(c => char.GetUnicodeCategory(c) == UnicodeCategory.PrivateUse)) yield return text.Text;
            }
            else foreach (var inner in TextsIn(child)) yield return inner;
        }
    }

    protected override void OnPreparingCellForEdit(DataGridPreparingCellForEditEventArgs e)
    {
        base.OnPreparingCellForEdit(e);
        // The text is gone from the cell while it has an editor.
        if (_namesRows) NameCells(e.Row);
    }

    protected override void OnCellEditEnding(DataGridCellEditEndingEventArgs e)
    {
        base.OnCellEditEnding(e);
        if (_namesRows) Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ShowName(e.Row));
    }

    private string NameOf(object item)
    {
        if (item == CollectionView.NewItemPlaceholder) return UiTexts.Get("New row");
        var culture = Culture;
        _nameColumns ??= TableData.ColumnsOf(this, culture);
        return string.Join(", ", _nameColumns.Select(c => TextIn(c.Column, c.Read(item), culture)).Where(t => !string.IsNullOrWhiteSpace(t)));
    }

    // A check mark or a switch has no text: its header says what is on.
    private static string TextIn(DataGridColumn column, object? value, CultureInfo culture) => value is bool flag && column is not DataGridTextColumn
        ? flag ? TableData.TitleOf(column) : "" : TableData.TextOf(value, TableData.FormatOf(column), culture);
}
