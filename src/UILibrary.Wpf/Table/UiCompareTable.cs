using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

public enum RowChangeKind { Unchanged, Added, Removed, Changed }

/// <summary>A cell that is not the same in both revisions, with the texts that the table shows.</summary>
public sealed record CellDifference(DataGridColumn Column, string Before, string After);

/// <summary>One row of a <see cref="UiCompareTable"/>.</summary>
/// <param name="Before">Null for an added row.</param>
/// <param name="After">Null for a removed row.</param>
/// <param name="Cells">The cells that differ. Empty unless the row is changed.</param>
public sealed record RowChange(RowChangeKind Kind, object? Before, object? After, IReadOnlyList<CellDifference> Cells);

/// <summary>
/// Shows what is different between two revisions of a list, such as the wires of a panel: added rows, removed rows, and the cells that changed. Read-only. A removed row stands
/// where it was. Columns, search, filters, printing and export work as in the table.
/// </summary>
/// <remarks>Set <see cref="Before"/> and <see cref="After"/> instead of ItemsSource. A row that is in both shows its later values.</remarks>
public class UiCompareTable : UiTable
{
    private readonly TreeRows _rows = [];
    private readonly Dictionary<object, RowChange> _changes = new(ReferenceEqualityComparer.Instance);
    private bool _compareQueued;

    static UiCompareTable()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiCompareTable), new FrameworkPropertyMetadata(typeof(UiCompareTable)));
        AutoGenerateColumnsProperty.OverrideMetadata(typeof(UiCompareTable), new FrameworkPropertyMetadata(false));
        IsReadOnlyProperty.OverrideMetadata(typeof(UiCompareTable), new FrameworkPropertyMetadata(true, null, (_, _) => true));
        // Refused before it is set, so that the table goes on working.
        ItemsSourceProperty.OverrideMetadata(typeof(UiCompareTable), new FrameworkPropertyMetadata(null, null, (d, value) => value == ((UiCompareTable)d)._rows ? value
            : throw new InvalidOperationException("Set Before and After of a UiCompareTable, not ItemsSource.")));
    }

    public UiCompareTable()
    {
        ItemsSource = _rows;
        Columns.CollectionChanged += (_, _) =>
        {
            foreach (var column in Columns.OfType<UiChangeColumn>()) column.Table = this;
            QueueCompare();
        };
    }

    private static DependencyProperty Register(string name, Type type, object? value = null) =>
        DependencyProperty.Register(name, type, typeof(UiCompareTable), new PropertyMetadata(value, (d, _) => ((UiCompareTable)d).Compare()));

    public static readonly DependencyProperty BeforeProperty = DependencyProperty.Register(
        nameof(Before), typeof(IEnumerable), typeof(UiCompareTable), new PropertyMetadata(null, (d, e) => ((UiCompareTable)d).OnListChanged(e)));
    public static readonly DependencyProperty AfterProperty = DependencyProperty.Register(
        nameof(After), typeof(IEnumerable), typeof(UiCompareTable), new PropertyMetadata(null, (d, e) => ((UiCompareTable)d).OnListChanged(e)));
    public static readonly DependencyProperty KeyPathProperty = Register(nameof(KeyPath), typeof(string));
    public static readonly DependencyProperty KeySelectorProperty = Register(nameof(KeySelector), typeof(Func<object, object?>));
    public static readonly DependencyProperty ShowUnchangedProperty = Register(nameof(ShowUnchanged), typeof(bool), true);
    /// <summary>On a column: shows it, but takes no notice of its differences, such as the date of the last edit.</summary>
    public static readonly DependencyProperty IgnoreChangesProperty = DependencyProperty.RegisterAttached("IgnoreChanges", typeof(bool), typeof(UiCompareTable), new PropertyMetadata(false));

    public static void SetIgnoreChanges(DependencyObject d, bool value) => d.SetValue(IgnoreChangesProperty, value);
    public static bool GetIgnoreChanges(DependencyObject d) => (bool)d.GetValue(IgnoreChangesProperty);

    /// <summary>The rows of the earlier revision.</summary>
    public IEnumerable? Before { get => (IEnumerable?)GetValue(BeforeProperty); set => SetValue(BeforeProperty, value); }
    /// <summary>The rows of the later revision. They need their own objects, not those of <see cref="Before"/> with other values.</summary>
    public IEnumerable? After { get => (IEnumerable?)GetValue(AfterProperty); set => SetValue(AfterProperty, value); }
    /// <summary>
    /// The property that tells which rows belong together, such as a wire number, or several with commas between them. Rows with an empty key, and all rows when this is not set,
    /// belong together only when every column is the same.
    /// </summary>
    public string? KeyPath { get => (string?)GetValue(KeyPathProperty); set => SetValue(KeyPathProperty, value); }
    /// <summary>Finds the key in another way than by a property. Goes before <see cref="KeyPath"/>.</summary>
    public Func<object, object?>? KeySelector { get => (Func<object, object?>?)GetValue(KeySelectorProperty); set => SetValue(KeySelectorProperty, value); }
    /// <summary>False leaves only the rows that differ.</summary>
    public bool ShowUnchanged { get => (bool)GetValue(ShowUnchangedProperty); set => SetValue(ShowUnchangedProperty, value); }

    /// <summary>Every row with what happened to it, also the unchanged ones, in the order of the table without sorting.</summary>
    public IReadOnlyList<RowChange> Changes { get; private set; } = [];

    /// <summary>After each comparison.</summary>
    public event EventHandler? Compared;

    /// <summary>What happened to a row of the table, or null for an object that is not in it.</summary>
    public RowChange? ChangeOf(object row) => _changes.GetValueOrDefault(row);

    private void OnListChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, OnListChanged);
        // Weak, so that lists that outlive the window do not keep the table.
        if (e.NewValue is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, OnListChanged);
        Compare();
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueCompare();

    // Many changes in a row, such as adding the columns, make one comparison.
    private void QueueCompare()
    {
        if (_compareQueued) return;
        _compareQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () => { if (_compareQueued) Compare(); });
    }

    /// <summary>Compares again, for lists or rows that do not tell of changes.</summary>
    public void Compare()
    {
        _compareQueued = false;
        List<(DataGridColumn Column, CellReader Reader)> readers =
            [.. Columns.Where(c => c is not UiChangeColumn && !GetIgnoreChanges(c)).Select(c => (c, CellReader.For(c, Culture))).Where(c => c.Item2 is not null).Select(c => (c.c, c.Item2!))];
        List<object> before = [.. (Before ?? Array.Empty<object>()).Cast<object?>().OfType<object>()], after = [.. (After ?? Array.Empty<object>()).Cast<object?>().OfType<object>()];
        var partners = Match(before, after, [.. readers.Select(r => r.Reader)]);

        var changes = new List<RowChange>();
        var taken = new HashSet<int>(partners.Where(p => p >= 0));
        // A removed row goes after the row that it followed.
        var removedAfter = new Dictionary<int, List<object>>();
        var last = -1;
        for (var i = 0; i < before.Count; i++)
        {
            if (partners[i] >= 0) last = partners[i];
            else if (removedAfter.TryGetValue(last, out var list)) list.Add(before[i]);
            else removedAfter[last] = [before[i]];
        }
        void AddRemoved(int place)
        {
            if (removedAfter.TryGetValue(place, out var rows)) changes.AddRange(rows.Select(r => new RowChange(RowChangeKind.Removed, r, null, [])));
        }
        var back = new Dictionary<int, int>();
        for (var i = 0; i < before.Count; i++)
            if (partners[i] >= 0) back[partners[i]] = i;
        AddRemoved(-1);
        for (var j = 0; j < after.Count; j++)
        {
            if (!back.TryGetValue(j, out var i)) changes.Add(new RowChange(RowChangeKind.Added, null, after[j], []));
            else
            {
                CellDifference[] cells = [.. readers.Where(r => !Same(r.Reader.Value(before[i]), r.Reader.Value(after[j]))).Select(r => Describe(r.Column, r.Reader, before[i], after[j]))];
                changes.Add(new RowChange(cells.Length > 0 ? RowChangeKind.Changed : RowChangeKind.Unchanged, before[i], after[j], cells));
            }
            AddRemoved(j);
        }

        _changes.Clear();
        foreach (var change in changes) _changes[(change.After ?? change.Before)!] = change;
        Changes = changes;
        _rows.Set([.. changes.Where(c => ShowUnchanged || c.Kind != RowChangeKind.Unchanged).Select(c => (c.After ?? c.Before)!)], force: true);
        RefreshFormats();
        QueueRefresh();
        Compared?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>For each earlier row the place of its later one, or -1.</summary>
    private int[] Match(List<object> before, List<object> after, CellReader[] readers)
    {
        // The length in front keeps "a", "bc" apart from "ab", "c".
        static string Join(IEnumerable<object?> values) => string.Concat(values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Select(t => $"{t.Length}:{t}"));
        CellReader[] keys = KeySelector is not null ? [] : [.. (KeyPath ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => CellReader.At(p, Culture))];
        string? KeyOf(object row)
        {
            object?[] values = KeySelector is { } select ? [select(row)] : [.. keys.Select(k => k.Value(row))];
            return Array.TrueForAll(values, v => string.IsNullOrWhiteSpace(Convert.ToString(v, CultureInfo.InvariantCulture))) ? null : "K" + Join(values);
        }
        string FindBy(object row) => KeyOf(row) ?? "C" + Join(readers.Select(r => r.Value(row)));

        var waiting = new Dictionary<string, Queue<int>>();
        for (var j = 0; j < after.Count; j++)
        {
            var key = FindBy(after[j]);
            if (!waiting.TryGetValue(key, out var places)) waiting[key] = places = [];
            places.Enqueue(j);
        }
        // Where a key is there more than once, the first belongs to the first.
        return [.. before.Select(row => waiting.TryGetValue(FindBy(row), out var places) && places.TryDequeue(out var j) ? j : -1)];
    }

    private static bool Same(object? a, object? b) => Equals(a, b) || a is null or "" && b is null or "";

    private static CellDifference Describe(DataGridColumn column, CellReader reader, object before, object after)
    {
        var (old, now) = (reader.Text(before), reader.Text(after));
        // The format hides the difference, such as in 1.21 and 1.22 with one decimal.
        if (old == now) (old, now) = (Convert.ToString(reader.Value(before), CultureInfo.CurrentCulture) ?? "", Convert.ToString(reader.Value(after), CultureInfo.CurrentCulture) ?? "");
        return new CellDifference(column, old, now);
    }

    // ---- What the table does differently here ----

    private protected override bool HasMovableRows => false;
    private protected override bool HasFormats => true;

    private protected override string? StatusNote
    {
        get
        {
            int Count(RowChangeKind kind) => Changes.Count(c => c.Kind == kind);
            return UiTexts.Fill($"{Count(RowChangeKind.Added):N0} added  ·  {Count(RowChangeKind.Removed):N0} removed  ·  {Count(RowChangeKind.Changed):N0} changed");
        }
    }

    private static readonly TableFormat AddedFormat = new() { Tone = Tone.Success, ToolTip = UiTexts.Get("Added") }, RemovedFormat = new() { Tone = Tone.Danger, ToolTip = UiTexts.Get("Removed") };

    internal override RowFormat? FormatOf(object item)
    {
        var own = base.FormatOf(item);
        if (ChangeOf(item) is not { } change) return own;
        var whole = change.Kind switch { RowChangeKind.Added => AddedFormat, RowChangeKind.Removed => RemovedFormat, _ => own?.Row };
        if (change.Cells.Count == 0) return whole is null && own is null ? null : new RowFormat(whole, own?.Cells ?? new Dictionary<DataGridColumn, TableFormat>());
        var cells = own?.Cells.ToDictionary() ?? [];
        foreach (var cell in change.Cells) cells[cell.Column] = new TableFormat { Tone = Tone.Warning, ToolTip = cell.Before == "" ? UiTexts.Get("Was empty") : UiTexts.Fill($"Was {cell.Before}") };
        return new RowFormat(whole, cells);
    }
}

public enum ChangeColumnContent
{
    /// <summary>"Added", "Removed" or "Changed" as a badge.</summary>
    Kind,
    /// <summary>The changed cells with their values, such as "Size: 1.5 → 2.5".</summary>
    Details,
}

/// <summary>Column of a <see cref="UiCompareTable"/> that says in words what happened to the row. It can be searched, filtered, printed and exported.</summary>
public class UiChangeColumn : DataGridColumn, IRowTextColumn
{
    public UiChangeColumn() => (CanUserSort, IsReadOnly) = (false, true);

    public ChangeColumnContent Content { get; set; }

    internal UiCompareTable? Table { get; set; }

    string IRowTextColumn.TextOf(object row) => TextOf(row);

    private string TextOf(object row) => Table?.ChangeOf(row) is not { } change || change.Kind == RowChangeKind.Unchanged ? ""
        : Content == ChangeColumnContent.Kind ? change.Kind.ToString()
        : string.Join("; ", change.Cells.Select(c => $"{Table.HeaderOf(c.Column)}: {Shown(c.Before)} → {Shown(c.After)}"));

    private static string Shown(string text) => text == "" ? "(empty)" : text;

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        FrameworkElement element;
        if (Content == ChangeColumnContent.Kind)
        {
            element = new UiBadge { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            element.SetBinding(ContentControl.ContentProperty, new Binding { Converter = new RowConverter(TextOf) });
            element.SetBinding(UiBadge.ToneProperty, new Binding
            {
                Converter = new RowConverter(row => Table?.ChangeOf(row)?.Kind switch { RowChangeKind.Added => Tone.Success, RowChangeKind.Removed => Tone.Danger, RowChangeKind.Changed => Tone.Warning, _ => Tone.Neutral }),
            });
            element.SetBinding(UIElement.VisibilityProperty, new Binding { Converter = new RowConverter(row => TextOf(row) == "" ? Visibility.Hidden : Visibility.Visible) });
            return element;
        }
        element = new TextBlock();
        element.SetResourceReference(FrameworkElement.StyleProperty, "Ui.Table.Text");
        element.SetBinding(TextBlock.TextProperty, new Binding { Converter = new RowConverter(TextOf) });
        element.SetBinding(FrameworkElement.ToolTipProperty, new Binding { Converter = new RowConverter(row => TextOf(row) is { Length: > 0 } text ? text : null) });
        return element;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => GenerateElement(cell, dataItem);

    private sealed class RowConverter(Func<object, object?> read) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is null ? null : read(value);
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
