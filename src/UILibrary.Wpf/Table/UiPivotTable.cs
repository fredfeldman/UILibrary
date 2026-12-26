using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Threading;

namespace UILibrary.Wpf.Table;

/// <summary>
/// Sums up a list by some of its properties, such as the cost of parts by panel and kind, with a column for each month. The rows open and close, and search, sorting, printing and
/// export work as in a <see cref="UiTreeList"/>.
/// </summary>
/// <remarks>
/// Set <see cref="Source"/> and <see cref="Fields"/>. The table makes its rows and columns itself. A source with INotifyCollectionChanged is followed; after a change
/// inside an object, call <see cref="Reload"/>.
/// </remarks>
public class UiPivotTable : UiTreeList
{
    /// <summary>A column of values: which column key, and which value field.</summary>
    private sealed record Cell(string Column, int Index, PivotField Field);

    private sealed class KeyNode(string id, string text, object? key)
    {
        public string Id { get; } = id;
        public string Text { get; } = text;
        public object? Key { get; set; } = key;
        public Dictionary<string, KeyNode> Below { get; } = [];
    }

    private const double NarrowestColumn = 72;
    private const char Separator = '\u001F';
    private static readonly PivotField CountOnly = new() { Area = PivotArea.Value, Summary = SummaryKind.Count };

    private readonly TreeRows _top = [];
    private readonly HashSet<PivotField> _watched = [];
    private readonly DataGridTextColumn _names = new() { Binding = new Binding(nameof(PivotRow.Name)) { Mode = BindingMode.OneWay }, MinWidth = 160 };
    private readonly Dictionary<string, DataGridColumn> _columns = [];
    private readonly Dictionary<DataGridColumn, Cell> _cells = [];
    private PivotRow _root;
    private string _levels = "";
    private int _reading, _keysFound, _keysShown;
    private bool _queued;

    static UiPivotTable()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPivotTable), new FrameworkPropertyMetadata(typeof(UiPivotTable)));
        IsReadOnlyProperty.OverrideMetadata(typeof(UiPivotTable), new FrameworkPropertyMetadata(true, null, (_, _) => true));
        RootsProperty.OverrideMetadata(typeof(UiPivotTable), new PropertyMetadata(null, null, (d, value) => value == ((UiPivotTable)d)._top ? value
            : throw new InvalidOperationException("Set Source of a UiPivotTable, not Roots.")));
    }

    public UiPivotTable()
    {
        _root = new PivotRow(this, null, null, "", null, false);
        ChildrenSelector = row => ((PivotRow)row).Below;
        Roots = _top;
        UiColumn.SetId(_names, "Rows");
        Columns.Add(_names);
        Fields.CollectionChanged += OnFieldsChanged;
    }

    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(nameof(Source), typeof(IEnumerable), typeof(UiPivotTable),
        new PropertyMetadata(null, (d, e) => ((UiPivotTable)d).OnSourceChanged(e)));
    private static DependencyProperty Register(string name, Type type, object value, ValidateValueCallback? validate = null) =>
        DependencyProperty.Register(name, type, typeof(UiPivotTable), new PropertyMetadata(value, (d, _) => ((UiPivotTable)d).Queue()), validate);
    public static readonly DependencyProperty ShowTotalColumnProperty = Register(nameof(ShowTotalColumn), typeof(bool), true);
    public static readonly DependencyProperty ShowTotalRowProperty = Register(nameof(ShowTotalRow), typeof(bool), true);
    public static readonly DependencyProperty MaximumColumnsProperty = Register(nameof(MaximumColumns), typeof(int), 100, v => (int)v > 0);

    /// <summary>The list to sum up.</summary>
    public IEnumerable? Source { get => (IEnumerable?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    /// <summary>What is in the rows, the columns and the cells. The order counts: the first row field is the outermost. Without a value field, the cells count the source rows.</summary>
    public ObservableCollection<PivotField> Fields { get; } = [];
    /// <summary>Has a column at the end with the total of each row. Only when there are column fields.</summary>
    public bool ShowTotalColumn { get => (bool)GetValue(ShowTotalColumnProperty); set => SetValue(ShowTotalColumnProperty, value); }
    /// <summary>Has the total of each column below the rows. With a search or a filter, that of the rows it finds.</summary>
    public bool ShowTotalRow { get => (bool)GetValue(ShowTotalRowProperty); set => SetValue(ShowTotalRowProperty, value); }
    /// <summary>
    /// The most values of the column fields that get a column. A field such as a serial number would make so many that nobody could read them. The footer tells when some are left out, and totals include them.
    /// </summary>
    public int MaximumColumns { get => (int)GetValue(MaximumColumnsProperty); set => SetValue(MaximumColumnsProperty, value); }

    /// <summary>After the source was read, also when it came by a change in the list.</summary>
    public event EventHandler? Summarized;

    internal PropertyDescriptorCollection RowProperties { get; private set; } = new([RowName()]);
    private static PivotProperty RowName() => new(nameof(PivotRow.Name), row => row.Name);
    internal static int Compare(object? a, object? b) => CompareValues(a, b);

    // ---- For the app ----

    /// <summary>Reads the source again, at once. Open rows stay open.</summary>
    public override void Reload()
    {
        // While the table is made, only its empty list of rows is to be followed.
        if (Columns.Contains(_names)) Read();
        else base.Reload();
    }

    /// <summary>The source rows behind a row, or behind one of its cells, for example to list them after a double-click.</summary>
    public IReadOnlyList<object> ItemsOf(PivotRow row, DataGridColumn? column = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        var key = column is not null && _cells.TryGetValue(column, out var cell) ? cell.Column : "";
        return [.. row.AllItems.Where(i => key.Length == 0 || i.Column == key).Select(i => i.Item)];
    }

    // ---- When to read ----

    private void OnSourceChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, OnListChanged);
        // Weak, so that a list that outlives the window does not keep the table.
        if (e.NewValue is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, OnListChanged);
        Queue();
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e) => Queue();

    private void OnFieldsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Fields).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnFieldChanged, "");
        }
        foreach (var field in Fields)
            if (_watched.Add(field)) PropertyChangedEventManager.AddHandler(field, OnFieldChanged, "");
        Queue();
    }

    private void OnFieldChanged(object? sender, PropertyChangedEventArgs e) => Queue();

    // Many changes in a row, such as filling the list, make one reading.
    private void Queue()
    {
        if (_queued) return;
        _queued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () => { if (_queued) Read(); });
    }

    // ---- Reading ----

    private void Read()
    {
        _queued = false;
        var culture = Culture;
        PivotField[] rows = [.. Fields.Where(f => f.Area == PivotArea.Row)], columns = [.. Fields.Where(f => f.Area == PivotArea.Column)];
        PivotField[] values = [.. Fields.Where(f => f.Area == PivotArea.Value)];
        if (values.Length == 0) values = [CountOnly];

        // Rows by other fields are other rows, also where they have the same name.
        var levels = string.Join(Separator, rows.Select(r => $"{r.Path}|{r.Format}"));
        if (levels != _levels) _root = new PivotRow(this, null, null, "", null, false);
        _levels = levels;

        CellReader[] ReadersOf(PivotField[] fields) => [.. fields.Select(f => CellReader.At(f.Path ?? "", culture))];
        CellReader[] rowReaders = ReadersOf(rows), columnReaders = ReadersOf(columns), valueReaders = ReadersOf(values);
        var keys = new KeyNode("", "", null);
        var given = new object?[values.Length];
        _reading++;
        _root.Meet(_reading, null);
        foreach (var item in (Source ?? Array.Empty<object>()).Cast<object?>().OfType<object>().Where(i => i != CollectionView.NewItemPlaceholder).ToArray())
        {
            for (var i = 0; i < values.Length; i++) given[i] = string.IsNullOrEmpty(values[i].Path) ? item : valueReaders[i].Value(item);
            var key = keys;
            for (var i = 0; i < columns.Length; i++)
            {
                var (text, value) = TextOf(columns[i], columnReaders[i], item);
                if (!key.Below.TryGetValue(text, out var next)) key.Below[text] = next = new KeyNode(key.Id + Separator + text, text, value);
                else if (CompareValues(value, next.Key) < 0) next.Key = value;
                key = next;
            }
            var row = _root;
            AddTo(row);
            for (var i = 0; i < Math.Max(rows.Length, 1); i++)
            {
                var (text, value) = rows.Length == 0 ? (UiTexts.Get("All"), null) : TextOf(rows[i], rowReaders[i], item);
                if (!row.ByName.TryGetValue(text, out var next))
                    row.ByName[text] = next = new PivotRow(this, i == 0 ? null : row, rows.ElementAtOrDefault(i), text, value, i >= rows.Length - 1);
                next.Meet(_reading, value);
                row = next;
                AddTo(row);
            }
            row.Items.Add((key.Id, item));

            void AddTo(PivotRow to)
            {
                Add(to.CellAt("", values.Length));
                if (key != keys) Add(to.CellAt(key.Id, values.Length));
            }
            void Add(PivotSum[] sums)
            {
                for (var i = 0; i < sums.Length; i++) sums[i].Add(given[i]);
            }
        }

        MakeColumns(rows, columns, values, keys);
        Order(_root, _top);
        RefreshRows();
        Summarized?.Invoke(this, EventArgs.Empty);
    }

    private static (string Text, object? Value) TextOf(PivotField field, CellReader reader, object item)
    {
        var value = reader.Value(item);
        return (reader.Format(value, field.Format) is { Length: > 0 } text ? text : "(empty)", value);
    }

    // Rows that were there before stay the same objects, so that they stay open, selected and in view.
    private void Order(PivotRow row, TreeRows into)
    {
        foreach (var gone in row.ByName.Values.Where(r => !r.WasMet(_reading)).ToArray()) row.ByName.Remove(gone.Name);
        List<object> now = [.. row.ByName.Values.OrderBy(r => r.Key, Comparer<object?>.Create(CompareValues)).ThenBy(r => r.Name, StringComparer.CurrentCulture)];
        foreach (PivotRow below in now)
        {
            if (below.Below is { } rows) Order(below, rows);
            below.Notify();
        }
        if (!into.SequenceEqual(now)) into.Set(now, force: true);
    }

    // ---- Columns ----

    private void MakeColumns(PivotField[] rows, PivotField[] columns, PivotField[] values, KeyNode keys)
    {
        _names.Header = rows.Length == 0 ? "" : string.Join(", ", rows.Select(r => r.Title));
        var leaves = new List<(string Id, string[] Texts)>();
        void Walk(KeyNode node, string[] above)
        {
            if (node.Below.Count == 0) leaves.Add((node.Id, above));
            foreach (var below in node.Below.Values.OrderBy(n => n.Key, Comparer<object?>.Create(CompareValues)).ThenBy(n => n.Text, StringComparer.CurrentCulture)) Walk(below, [.. above, below.Text]);
        }
        if (columns.Length > 0 && keys.Below.Count > 0) Walk(keys, []);
        (_keysFound, _keysShown) = (leaves.Count, Math.Min(leaves.Count, MaximumColumns));

        var wanted = new List<DataGridColumn> { _names };
        var names = new HashSet<string>();
        _cells.Clear();
        foreach (var (id, texts) in leaves.Take(MaximumColumns))
            for (var i = 0; i < values.Length; i++)
            {
                // One value: its name is above, and the columns have the name of the key. Several: the other way round.
                if (values.Length == 1) Add(id, i, texts[^1], string.Join(", ", texts[..^1].Prepend(values[0].ValueTitle)));
                else Add(id, i, values[i].ValueTitle, string.Join(", ", texts));
            }
        if (columns.Length == 0) for (var i = 0; i < values.Length; i++) Add("", i, values[i].ValueTitle, null);
        else if (ShowTotalColumn) for (var i = 0; i < values.Length; i++) Add("", i, values.Length == 1 ? UiTexts.Get("Total") : values[i].ValueTitle, values.Length == 1 ? values[0].ValueTitle : UiTexts.Get("Total"));

        RowProperties = new PropertyDescriptorCollection([RowName(), .. _cells.Select(c => new PivotProperty(PathOf(c.Key), row => ValueOf(row, c.Value)))]);
        // A column that stays keeps its width, sorting and filter.
        foreach (var gone in Columns.Except(wanted).ToArray()) Columns.Remove(gone);
        foreach (var gone in _columns.Where(c => !names.Contains(c.Key)).ToArray()) _columns.Remove(gone.Key);
        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Columns.Count && Columns[i] == wanted[i]) continue;
            Columns.Remove(wanted[i]);
            Columns.Insert(i, wanted[i]);
        }

        void Add(string key, int index, string header, string? band)
        {
            var field = values[index];
            var name = NameOf(key, $"{field.Path}.{field.Summary}");
            while (!names.Add(name)) name += "_";
            if (!_columns.TryGetValue(name, out var column)) _columns[name] = column = new UiNumberColumn { MinWidth = NarrowestColumn };
            if (column is UiNumberColumn number && (number.Binding as Binding) is var binding && (binding is null || binding.StringFormat != field.ValueFormat))
                number.Binding = new Binding(name) { Mode = BindingMode.OneWay, StringFormat = field.ValueFormat };
            column.Header = header;
            UiColumn.SetBand(column, band);
            _cells[column] = new Cell(key, index, field);
            wanted.Add(column);
        }
    }

    private static string PathOf(DataGridColumn column) => ((Binding)((DataGridBoundColumn)column).Binding).Path.Path;

    // The name is the same each time the app runs, so that a saved layout finds the column. A binding path takes only some characters.
    private static string NameOf(string key, string value)
    {
        var name = new StringBuilder("C");
        foreach (var c in key + Separator + value)
            if (char.IsAsciiLetterOrDigit(c)) name.Append(c);
            else name.Append('_').Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
        return name.ToString();
    }

    private static object? ValueOf(PivotRow row, Cell cell) =>
        row.Cells.TryGetValue(cell.Column, out var sums) && cell.Index < sums.Length ? sums[cell.Index].Result(cell.Field.Summary) : null;

    // As the row of totals shows it, whose digits are all of the same width.
    private double WidthOf(string text)
    {
        var block = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, FontFamily = FontFamily, FontSize = FontSize };
        Typography.SetNumeralAlignment(block, FontNumeralAlignment.Tabular);
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return block.DesiredSize.Width;
    }

    // ---- What the table does differently here ----

    private protected override string? StatusNote => _keysFound > _keysShown ? UiTexts.Fill($"The first {_keysShown:N0} of {_keysFound:N0} columns") : null;

    /// <summary>The totals come from the source, since an average of averages would be wrong.</summary>
    private protected override List<SummaryCell> MakeSummaries()
    {
        if (!ShowTotalRow || _top.Count == 0) return [];
        // A row that passes the filter counts whole. Of others, only what is below them and passes.
        var counted = new List<PivotRow>();
        void Collect(IEnumerable<PivotRow> rows)
        {
            foreach (var row in rows)
                if (Matches(row)) counted.Add(row);
                else if (row.Below is { } below) Collect(below.Cast<PivotRow>());
        }
        if (HasFilter) Collect(_top.Cast<PivotRow>());
        else counted.Add(_root);

        var cells = new List<SummaryCell> { new(_names, UiTexts.Get("Total"), "") };
        foreach (var column in Columns)
        {
            if (!_cells.TryGetValue(column, out var cell)) continue;
            var sum = new PivotSum();
            foreach (var row in counted)
                if (row.Cells.TryGetValue(cell.Column, out var sums) && cell.Index < sums.Length) sum.Add(sums[cell.Index]);
            var result = sum.Result(cell.Field.Summary);
            var text = result is null ? "–" : CellReader.At("", Culture).Format(result, cell.Field.ValueFormat);
            // The rows decide the width of a column, but the total is the longest number.
            var room = Math.Max(NarrowestColumn, Math.Ceiling(WidthOf(text)) + 28);
            if (column.MinWidth != room) column.MinWidth = room;
            cells.Add(new SummaryCell(column, "", text));
        }
        return cells;
    }
}
