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
    // Their cells are made or filled by the next layout, or have just changed.
    private readonly HashSet<DataGridRow> _rowsToName = [];
    private int _nameStamp;
    private Dictionary<DataGridColumn, Func<object, object?>?>? _readers;
    private static readonly DependencyProperty IsWatchedProperty = DependencyProperty.RegisterAttached("IsWatched", typeof(bool), typeof(UiTable), new PropertyMetadata(false));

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
        _readers = null;
        foreach (var row in _liveRows) ShowName(row);
    }

    /// <summary>The choices of a column have changed, and so the texts of its cells.</summary>
    internal void OnChoicesChanged()
    {
        foreach (var row in _liveRows) QueueName(row);
    }

    private void QueueName(DataGridRow row)
    {
        if (_namesRows && _liveRows.Contains(row) && _rowsToName.Add(row) && _rowsToName.Count == 1) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, NameWaitingRows);
    }

    private void NameWaitingRows()
    {
        if (_rowsToName.Count == 0) return;
        // A copy, because reading a cell can report another change.
        DataGridRow[] rows = [.. _rowsToName];
        _rowsToName.Clear();
        foreach (var row in rows) ShowName(row);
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
        NameWaitingRows();
    }

    private void ShowName(DataGridRow row)
    {
        if (!_namesRows || row.Item is null) return;
        SetName(row, NameOf(row));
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
            {
                Watch(content);
                // WPF takes the text of a plain text cell, which is always up to date.
                SetName(cell, !cell.IsEditing && content is TextBlock { Text.Length: > 0 } ? "" : NameOfCell(row.Item, column, content));
            }
    }

    // These can change while their row stays the same. Each belongs to one cell, so nothing has to be taken off again.
    private static void Watch(FrameworkElement content)
    {
        if (content is not (UiInstrument or DetailsArrow or ComboBox) || (bool)content.GetValue(IsWatchedProperty)) return;
        content.SetValue(IsWatchedProperty, true);
        void Changed()
        {
            if (content.Parent is DataGridCell { Column: { } column } && DataGridRow.GetRowContainingElement(content) is { } row && ItemsControlFromItemContainer(row) is UiTable table && table.Columns.Contains(column))
                table.QueueName(row);
        }
        switch (content)
        {
            case UiInstrument instrument: instrument.DescriptionChanged += Changed; break;
            case DetailsArrow arrow: arrow.Checked += (_, _) => Changed(); arrow.Unchecked += (_, _) => Changed(); break;
            case ComboBox box: box.SelectionChanged += (_, _) => Changed(); break;
        }
    }

    private string NameOfCell(object item, DataGridColumn column, FrameworkElement content)
    {
        var header = TableData.TitleOf(column) is { Length: > 0 } title ? title : UiTexts.Fill($"Column {column.DisplayIndex + 1}");
        if (item == CollectionView.NewItemPlaceholder) return header;
        // What the cell shows goes before what a copy of it would hold.
        if (content is UiInstrument instrument) return instrument.Description is { Length: > 0 } words ? words : header;
        if (content is ContentPresenter && string.Join(" ", TextsIn(content)) is { Length: > 0 } shown) return shown;
        if (content is ComboBox box) return string.IsNullOrWhiteSpace(box.Text) ? $"{header}: {UiTexts.Get("blank")}" : box.Text;
        if (ReaderOf(column) is { } read)
            return ValueOf(read, item) switch
            {
                bool flag when column is not DataGridTextColumn => $"{header}: {(flag ? UiTexts.Get("Yes") : UiTexts.Get("No"))}",
                var value => TextOf(column, value) is { } text && !string.IsNullOrWhiteSpace(text) ? text : $"{header}: {UiTexts.Get("blank")}",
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

    private string NameOf(DataGridRow row)
    {
        if (row.Item == CollectionView.NewItemPlaceholder) return UiTexts.Get("New row");
        DataGridColumn[] shown = [.. Columns.Where(c => c.Visibility == Visibility.Visible).OrderBy(c => c.DisplayIndex)];
        if (Join(shown.Select(c => TextIn(row, c))) is { Length: > 0 } name) return name;
        // With all blank or off, the cells say so. WPF would take the ToString for an empty name.
        return Join(shown.Where(c => c is not IToolColumn).Select(c => c.GetCellContent(row) is { Parent: DataGridCell } content ? NameOfCell(row.Item, c, content) : ""))
            is { Length: > 0 } cells ? cells : UiTexts.Get("blank");
    }

    private static string Join(IEnumerable<string> texts) => string.Join(", ", texts.Where(t => !string.IsNullOrWhiteSpace(t)));

    // What a cell shows goes before what its row holds, which can be a key.
    private string TextIn(DataGridRow row, DataGridColumn column)
    {
        var content = column.GetCellContent(row);
        if (content is ComboBox box) return box.Text;
        if (content is ContentPresenter && string.Join(" ", TextsIn(content)) is { Length: > 0 } shown) return shown;
        if (column is DataGridTemplateColumn { ClipboardContentBinding: null } or DataGridComboBoxColumn { ItemsSource: null } || ReaderOf(column) is not { } read) return "";
        // A check mark or a switch has no text: its header says what is on.
        return ValueOf(read, row.Item) switch
        {
            bool flag when column is not DataGridTextColumn => flag ? TableData.TitleOf(column) : "",
            var value => TextOf(column, value),
        };
    }

    private Func<object, object?>? ReaderOf(DataGridColumn column)
    {
        _readers ??= [];
        if (!_readers.TryGetValue(column, out var read)) _readers[column] = read = Try(() => TableData.ReaderOf(column, Culture), null);
        return read;
    }

    private static object? ValueOf(Func<object, object?> read, object item) => Try(() => read(item), null);

    private string TextOf(DataGridColumn column, object? value) =>
        Try(() => TableData.TextOf(value, TableData.FormatOf(column), ((column as DataGridBoundColumn)?.Binding as Binding)?.ConverterCulture ?? Culture), "");

    // A property or a format of the app that fails leaves the cell empty, as in a binding. A name must not end the app.
    private static T Try<T>(Func<T> read, T otherwise)
    {
        try { return read(); }
        catch (Exception e) when (e is not OutOfMemoryException) { return otherwise; }
    }
}
