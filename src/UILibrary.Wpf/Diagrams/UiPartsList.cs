using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Table with the parts of a drawing (BOM). It follows the drawing, and has print and export buttons.</summary>
public class UiPartsList : UiTable
{
    public static readonly DependencyProperty DocumentProperty = DependencyProperty.Register(nameof(Document), typeof(WiringDocument), typeof(UiPartsList),
        new PropertyMetadata(null, (d, e) => ((UiPartsList)d).OnDocumentReplaced(e.OldValue as WiringDocument)));

    private IReadOnlyList<PartsListEntry>? _shown;

    public UiPartsList()
    {
        (Title, EmptyText) = (UiTexts.Get("Parts list"), UiTexts.Get("No devices on the drawing"));
        (AutoGenerateColumns, IsReadOnly, CanUserAddRows, CanUserDeleteRows, ShowPrintButton, ShowExportButton) = (false, true, false, false, true, true);
        // Opening the list must not select the first row, and with it devices on the drawing.
        IsSynchronizedWithCurrentItem = false;
        Columns.Add(Number(UiTexts.Get("Item"), nameof(PartsListEntry.Item), 70));
        var quantity = Number(UiTexts.Get("Qty"), nameof(PartsListEntry.Quantity), 95);
        UiColumn.SetSummary(quantity, SummaryKind.Sum);
        Columns.Add(quantity);
        Columns.Add(Text(UiTexts.Get("Description"), nameof(PartsListEntry.Description), new(3, DataGridLengthUnitType.Star), 180));
        Columns.Add(Text(UiTexts.Get("Manufacturer"), nameof(PartsListEntry.Manufacturer), 140, 90));
        Columns.Add(Text(UiTexts.Get("Part number"), nameof(PartsListEntry.PartNumber), 150, 90));
        var tags = Text(UiTexts.Get("Tags"), nameof(PartsListEntry.Tags), new(2, DataGridLengthUnitType.Star), 120);
        // A part used many times has more tags than fit on one line.
        var wrap = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap), new Setter(VerticalAlignmentProperty, VerticalAlignment.Center), new Setter(MarginProperty, new Thickness(0, 4, 0, 4)) } };
        (tags.ElementStyle, ((DataGridTextColumn)Columns[2]).ElementStyle) = (wrap, wrap);
        Columns.Add(tags);

        static Binding Read(string path) => new(path) { Mode = BindingMode.OneWay };
        static UiNumberColumn Number(string header, string path, double width)
        {
            var column = new UiNumberColumn { Header = header, Binding = Read(path), Width = width };
            UiColumn.SetAllowFilter(column, false);
            return column;
        }
        static DataGridTextColumn Text(string header, string path, DataGridLength width, double min) => new() { Header = header, Binding = Read(path), Width = width, MinWidth = min };
    }

    public WiringDocument? Document { get => (WiringDocument?)GetValue(DocumentProperty); set => SetValue(DocumentProperty, value); }

    private void OnDocumentReplaced(WiringDocument? old)
    {
        // Weak, because the document outlives its tables.
        if (old is not null) WeakEventManager<WiringDocument, EventArgs>.RemoveHandler(old, nameof(WiringDocument.Changed), OnEdited);
        if (Document is { } now) WeakEventManager<WiringDocument, EventArgs>.AddHandler(now, nameof(WiringDocument.Changed), OnEdited);
        OnEdited(null, EventArgs.Empty);
    }

    private void OnEdited(object? sender, EventArgs e)
    {
        var parts = Document?.PartsList ?? [];
        // Moving a device changes the document but not its parts, and new rows would lose the selection and scroll position.
        if (_shown is not null && _shown.Count == parts.Count && _shown.Zip(parts).All(p => (p.First.Quantity, p.First.Tags, p.First.Description, p.First.Manufacturer, p.First.PartNumber)
            == (p.Second.Quantity, p.Second.Tags, p.Second.Description, p.Second.Manufacturer, p.Second.PartNumber))) return;
        _shown = parts;
        // A view of its own, because filters and sorting act on the view.
        var view = new ListCollectionView(parts.ToList());
        foreach (var sort in Items.SortDescriptions) view.SortDescriptions.Add(sort);
        var directions = Columns.Select(c => c.SortDirection).ToList();
        ItemsSource = view;
        for (var i = 0; i < directions.Count; i++) Columns[i].SortDirection = directions[i];
    }
}
