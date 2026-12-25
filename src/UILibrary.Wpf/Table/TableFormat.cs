using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>
/// Colors cells or rows of a <see cref="UiTable"/> that meet a condition, such as a wire without a number. All conditions that are set have to be true. Where two formats fit
/// one cell or one row, the first in <see cref="UiTable.Formats"/> counts.
/// </summary>
public class TableFormat
{
    /// <summary>The <c>UiColumn.Id</c> of the column to compare, which is the property it shows unless the app sets another.</summary>
    public string? Column { get; set; }
    /// <summary>How the cells of <see cref="Column"/> are compared.</summary>
    public FilterOperator Operator { get; set; } = FilterOperator.Equals;
    /// <summary>See <see cref="FilterCondition"/>.</summary>
    public object? Value { get; set; }
    /// <summary>The end of <see cref="FilterOperator.Between"/>.</summary>
    public object? Second { get; set; }
    /// <summary>Rules over several columns.</summary>
    public FilterRule? Rule { get; set; }
    /// <summary>A condition in code. It gets the row.</summary>
    public Predicate<object>? Test { get; set; }

    /// <summary>Colors the row instead of cells. Without a <see cref="Column"/> or <see cref="Cells"/>, that is so anyway.</summary>
    public bool IsWholeRow { get; set; }
    /// <summary>Colors the cells of these columns, by their ids with commas between them, instead of those of <see cref="Column"/>.</summary>
    public string? Cells { get; set; }

    /// <summary>The color behind the cell or the row. Neutral has none.</summary>
    public Tone Tone { get; set; } = Tone.Warning;
    public bool IsBold { get; set; }
    /// <summary>Says why, while the mouse rests on it. Not everyone can tell the colors apart.</summary>
    public string? ToolTip { get; set; }

    /// <summary>Set by the table on cells and rows, for the style.</summary>
    public static readonly DependencyProperty AppliedToneProperty = DependencyProperty.RegisterAttached(
        "AppliedTone", typeof(Tone), typeof(TableFormat), new PropertyMetadata(Tone.Neutral));
    public static Tone GetAppliedTone(DependencyObject d) => (Tone)d.GetValue(AppliedToneProperty);
    internal static void SetAppliedTone(DependencyObject d, Tone value) => d.SetValue(AppliedToneProperty, value);

    /// <summary>Set by the style of the rows for the cells in them. Unlike a binding to the row, it also holds for a cell whose column is just being removed.</summary>
    public static readonly DependencyProperty IsRowSelectedProperty = DependencyProperty.RegisterAttached(
        "IsRowSelected", typeof(bool), typeof(TableFormat), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetIsRowSelected(DependencyObject d) => (bool)d.GetValue(IsRowSelectedProperty);
    public static void SetIsRowSelected(DependencyObject d, bool value) => d.SetValue(IsRowSelectedProperty, value);
}

/// <summary>The formats that fit one row.</summary>
internal sealed record RowFormat(TableFormat? Row, IReadOnlyDictionary<DataGridColumn, TableFormat> Cells)
{
    // On a row: what its cells read when they are made or used for another column.
    public static readonly DependencyProperty AppliedProperty = DependencyProperty.RegisterAttached("Applied", typeof(RowFormat), typeof(RowFormat), new PropertyMetadata(null, (d, e) =>
    {
        TableFormat.SetAppliedTone(d, ((RowFormat?)e.NewValue)?.Row?.Tone ?? Tone.Neutral);
        (d.GetValue(PresenterProperty) as TableCellsPresenter)?.Refresh();
    }));
    public static readonly DependencyProperty PresenterProperty = DependencyProperty.RegisterAttached("Presenter", typeof(TableCellsPresenter), typeof(RowFormat), new PropertyMetadata(null));

    // On a column of a printed copy: the column it is a copy of.
    public static readonly DependencyProperty OriginalProperty = DependencyProperty.RegisterAttached("Original", typeof(DataGridColumn), typeof(RowFormat), new PropertyMetadata(null));
}

/// <summary>The cells of a row, which it gives the formats of the table.</summary>
internal sealed class TableCellsPresenter : DataGridCellsPresenter
{
    // On a cell: that the tooltip or the weight comes from here, and may be taken away again.
    private static readonly DependencyProperty HasOwnProperty = DependencyProperty.RegisterAttached("HasOwn", typeof(bool), typeof(TableCellsPresenter), new PropertyMetadata(false));

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        (TemplatedParent as DataGridRow)?.SetValue(RowFormat.PresenterProperty, this);
    }

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        Apply((DataGridCell)element);
    }

    public void Refresh()
    {
        for (var i = 0; i < Items.Count; i++)
            if (ItemContainerGenerator.ContainerFromIndex(i) is DataGridCell cell) Apply(cell);
    }

    private void Apply(DataGridCell cell)
    {
        var applied = TemplatedParent?.GetValue(RowFormat.AppliedProperty) as RowFormat;
        TableFormat? own = null;
        if (applied is not null && cell.Column is { } column) applied.Cells.TryGetValue(column.GetValue(RowFormat.OriginalProperty) as DataGridColumn ?? column, out own);
        TableFormat.SetAppliedTone(cell, own?.Tone ?? Tone.Neutral);
        var tip = own?.ToolTip ?? applied?.Row?.ToolTip;
        var isBold = own?.IsBold == true || applied?.Row?.IsBold == true;
        if (cell.GetValue(HasOwnProperty) is true)
        {
            cell.ClearValue(ToolTipProperty);
            cell.ClearValue(FontWeightProperty);
            cell.ClearValue(HasOwnProperty);
        }
        if (tip is null && !isBold) return;
        cell.SetValue(HasOwnProperty, true);
        if (tip is not null) cell.ToolTip = tip;
        if (isBold) cell.FontWeight = FontWeights.Bold;
    }
}
