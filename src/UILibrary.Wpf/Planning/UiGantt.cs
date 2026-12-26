using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Planning;

/// <summary>
/// The tasks of a job in a table, with a bar for each on a scale of days next to it. The user can drag a bar, or type the dates in the table.
/// </summary>
[TemplatePart(Name = "PART_Table", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_Chart", Type = typeof(Decorator))]
[TemplatePart(Name = "PART_Scroll", Type = typeof(ScrollBar))]
public class UiGantt : Control
{
    private const double Smallest = 0.5, Largest = 80;

    /// <summary>Shows the whole plan.</summary>
    public static readonly RoutedCommand FitCommand = new(nameof(FitCommand), typeof(UiGantt));
    /// <summary>Scrolls to today.</summary>
    public static readonly RoutedCommand TodayCommand = new(nameof(TodayCommand), typeof(UiGantt));

    static UiGantt()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiGantt), new FrameworkPropertyMetadata(typeof(UiGantt)));
        FocusableProperty.OverrideMetadata(typeof(UiGantt), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty TasksProperty = DependencyProperty.Register(nameof(Tasks), typeof(IEnumerable<GanttTask>), typeof(UiGantt),
        new PropertyMetadata(null, (d, e) => ((UiGantt)d).OnTasksChanged((IEnumerable<GanttTask>?)e.OldValue)));
    public static readonly DependencyProperty SelectedTaskProperty = DependencyProperty.Register(nameof(SelectedTask), typeof(GanttTask), typeof(UiGantt),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiGantt)d).OnSelectedChanged()));
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(UiGantt),
        new PropertyMetadata(null, (d, e) => ((UiGantt)d).Table.Title = (string?)e.NewValue));
    public static readonly DependencyProperty DayWidthProperty = DependencyProperty.Register(nameof(DayWidth), typeof(double), typeof(UiGantt),
        new PropertyMetadata(24.0, (d, _) => ((UiGantt)d).UpdateRange(), (_, v) => Math.Clamp((double)v, Smallest, Largest)), v => (double)v > 0 && double.IsFinite((double)v));
    public static readonly DependencyProperty TodayProperty = DependencyProperty.Register(nameof(Today), typeof(DateTime?), typeof(UiGantt), new PropertyMetadata(null, (d, _) => ((UiGantt)d).Chart.InvalidateVisual()));
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(UiGantt),
        new PropertyMetadata(false, (d, e) => ((UiGantt)d).Table.IsReadOnly = (bool)e.NewValue));
    public static readonly DependencyProperty ShowToolbarProperty = DependencyProperty.Register(nameof(ShowToolbar), typeof(bool), typeof(UiGantt), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowPrintButtonProperty = DependencyProperty.Register(nameof(ShowPrintButton), typeof(bool), typeof(UiGantt), new PropertyMetadata(false));
    public static readonly DependencyProperty TableWidthProperty = DependencyProperty.Register(nameof(TableWidth), typeof(GridLength), typeof(UiGantt),
        new FrameworkPropertyMetadata(new GridLength(470), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private readonly DataGridColumn _start, _end;
    private readonly HashSet<GanttTask> _watched = [];
    private ScrollBar? _scroll;
    private double _left = GanttPainter.Day(DateTime.Today) - 7;
    private (double From, double To) _range;
    private bool _isPlaced, _isScrolling;
    private Func<DateTime, bool>? _isDayOff = day => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public UiGantt()
    {
        Table = new UiTreeList { ChildrenPath = nameof(GanttTask.Items), AutoExpandLevels = 100, ShowToolbar = false, ShowFooter = false, EmptyText = UiTexts.Get("No tasks"), SelectionMode = DataGridSelectionMode.Single, BorderThickness = new Thickness(0) };
        _start = new UiDateColumn { Header = UiTexts.Get("Start"), Binding = new Binding(nameof(GanttTask.Start)), Width = 92 };
        _end = new UiDateColumn { Header = UiTexts.Get("End"), Binding = new Binding(nameof(GanttTask.End)), Width = 92 };
        Table.Columns.Add(new DataGridTextColumn { Header = UiTexts.Get("Task"), Binding = new Binding(nameof(GanttTask.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 120 });
        Table.Columns.Add(_start);
        Table.Columns.Add(_end);
        Table.Columns.Add(new UiNumberColumn { Header = UiTexts.Get("Done"), Binding = new Binding(nameof(GanttTask.Progress)) { StringFormat = "P0" }, Width = 84 });
        Table.CanEditCell = (row, column) => row is not GanttTask task || PathOf(column) switch
        {
            nameof(GanttTask.End) or nameof(GanttTask.Days) => !task.IsGroup && !task.IsMilestone,
            nameof(GanttTask.Progress) => !task.IsGroup,
            _ => true,
        };
        Table.SelectionChanged += (_, _) => { if (Table.SelectedItem is GanttTask task) SetCurrentValue(SelectedTaskProperty, task); };
        Chart = new GanttChart(this);
        CommandBindings.Add(new CommandBinding(NavigationCommands.IncreaseZoom, (_, _) => ZoomBy(1.25), (_, e) => e.CanExecute = DayWidth < Largest));
        CommandBindings.Add(new CommandBinding(NavigationCommands.DecreaseZoom, (_, _) => ZoomBy(0.8), (_, e) => e.CanExecute = DayWidth > Smallest));
        CommandBindings.Add(new CommandBinding(FitCommand, (_, _) => Fit(), (_, e) => e.CanExecute = Span is not null));
        CommandBindings.Add(new CommandBinding(TodayCommand, (_, _) => ScrollTo(Today ?? DateTime.Today)));
    }

    /// <summary>The tasks and groups of the first level. An ObservableCollection is followed, and every task tells of its own changes.</summary>
    public IEnumerable<GanttTask>? Tasks { get => (IEnumerable<GanttTask>?)GetValue(TasksProperty); set => SetValue(TasksProperty, value); }
    public GanttTask? SelectedTask { get => (GanttTask?)GetValue(SelectedTaskProperty); set => SetValue(SelectedTaskProperty, value); }
    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    /// <summary>Pixels for a day, from 0.5 to 80. The scale goes from days to weeks and months by itself.</summary>
    public double DayWidth { get => (double)GetValue(DayWidthProperty); set => SetValue(DayWidthProperty, value); }
    /// <summary>The day with the dashed line. Null, the default, takes it from the clock of the computer.</summary>
    public DateTime? Today { get => (DateTime?)GetValue(TodayProperty); set => SetValue(TodayProperty, value); }
    /// <summary>The user cannot move, edit or resize tasks.</summary>
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    public bool ShowToolbar { get => (bool)GetValue(ShowToolbarProperty); set => SetValue(ShowToolbarProperty, value); }
    public bool ShowPrintButton { get => (bool)GetValue(ShowPrintButtonProperty); set => SetValue(ShowPrintButtonProperty, value); }
    /// <summary>The user changes it with the line between the table and the chart.</summary>
    public GridLength TableWidth { get => (GridLength)GetValue(TableWidthProperty); set => SetValue(TableWidthProperty, value); }

    /// <summary>Days with a gray background: Saturday and Sunday at first. They still count in the length of a task.</summary>
    public Func<DateTime, bool>? IsDayOff
    {
        get => _isDayOff;
        set
        {
            _isDayOff = value;
            Chart.InvalidateVisual();
        }
    }

    /// <summary>The table on the left, for other columns, filters, export and its events. Its rows are the <see cref="GanttTask"/> objects.</summary>
    public UiTreeList Table { get; }

    internal GanttChart Chart { get; }
    internal bool CanMove => !IsReadOnly && !Table.IsReadOnly;

    // ---- For the app ----

    /// <summary>Opens the groups around a task, selects it, and scrolls to it and its dates. False when it is not in the plan or filtered out.</summary>
    public bool Reveal(GanttTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (!Table.Reveal(task)) return false;
        double from = GanttPainter.Day(task.Start), to = GanttPainter.Day(task.End) + 1, room = Chart.Room / DayWidth;
        if (from < LeftDay || to > LeftDay + room) LeftDay = to - from > room * 0.8 ? from - room * 0.05 : (from + to - room) / 2;
        return true;
    }

    /// <summary>Puts a day at a quarter of the width.</summary>
    public void ScrollTo(DateTime day) => LeftDay = GanttPainter.Day(day.Date) - Chart.Room / DayWidth / 4;

    /// <summary>Makes the scale just small enough for the whole plan.</summary>
    public void Fit()
    {
        if (Span is not var (from, to) || Chart.Room < 40) return;
        // A milestone is wider than its day when the days are narrow.
        DayWidth = Math.Min((Chart.Room - 36) / (to - from), 48);
        LeftDay = from - (Chart.Room / DayWidth - (to - from)) / 2;
    }

    public void ZoomBy(double factor) => ZoomAt(Chart.Room / 2, factor);

    // ---- Dates ----

    /// <summary>The first and the last day of the plan, the last one with its end.</summary>
    private (double From, double To)? Span
    {
        get
        {
            var tasks = (Tasks ?? []).ToList();
            return tasks.Count == 0 ? null : (GanttPainter.Day(tasks.Min(t => t.Start)), GanttPainter.Day(tasks.Max(t => t.End)) + 1);
        }
    }

    /// <summary>The day at the left edge of the chart.</summary>
    internal double LeftDay
    {
        get => _left;
        set
        {
            _left = value;
            UpdateRange();
        }
    }

    internal double TopOffset
    {
        get => Viewer?.VerticalOffset ?? 0;
        set => Viewer?.ScrollToVerticalOffset(value);
    }

    private ScrollViewer? Viewer => Table.Template?.FindName("DG_ScrollViewer", Table) as ScrollViewer;

    /// <summary>Changes the scale and keeps the day at <paramref name="x"/> where it is.</summary>
    internal void ZoomAt(double x, double factor)
    {
        var day = _left + x / DayWidth;
        SetCurrentValue(DayWidthProperty, DayWidth * factor);
        LeftDay = day - x / DayWidth;
    }

    /// <summary>Keeps the chart within some weeks around the plan, and the scroll bar with it.</summary>
    internal void UpdateRange()
    {
        var room = Chart.Room / DayWidth;
        if (room > 0)
        {
            var today = GanttPainter.Day(Today ?? DateTime.Today);
            var (from, to) = Span ?? (today - 7, today + 7);
            if (!_isPlaced && Span is not null)
            {
                // The first plan starts at its first day.
                _isPlaced = true;
                _left = from - Math.Min(3, room / 20);
            }
            (from, to) = (from - Math.Max(14, room / 2), to + Math.Max(14, room / 2));
            // The end moves with a task that is made longer, but what is in view never jumps.
            _range = (from, Math.Max(to, from + room));
            _left = Math.Clamp(_left, _range.From, Math.Max(_range.To - room, _range.From));
            if (_scroll is not null)
            {
                _isScrolling = true;
                (_scroll.Minimum, _scroll.Maximum) = (0, _range.To - _range.From - room);
                (_scroll.ViewportSize, _scroll.LargeChange, _scroll.SmallChange) = (room, room * 0.9, Math.Max(1, Math.Round(40 / DayWidth)));
                _scroll.Value = _left - _range.From;
                _isScrolling = false;
            }
        }
        Chart.InvalidateVisual();
    }

    // Through the table, so that its undo, its checks and its events know of it.
    internal void MoveTask(GanttTask task, DateTime start)
    {
        if (start != task.Start && !Write(task, nameof(GanttTask.Start), start)) task.Start = start;
    }

    internal void ResizeTask(GanttTask task, DateTime end)
    {
        if (end != task.End && !Write(task, nameof(GanttTask.End), end)) task.End = end;
    }

    /// <summary>False when the app took that column out of the table.</summary>
    private bool Write(GanttTask task, string property, DateTime value)
    {
        if (Table.Columns.FirstOrDefault(c => PathOf(c) == property) is not { } column) return false;
        Table.SetCell(task, column, value);
        return true;
    }

    private static string? PathOf(DataGridColumn column) => ((column as DataGridBoundColumn)?.Binding as Binding)?.Path?.Path;

    // ---- Words ----

    internal string Describe(GanttTask task, string between)
    {
        var words = new List<string> { task.Name };
        var culture = CultureInfo.CurrentCulture;
        words.Add(task.IsMilestone && !task.IsGroup ? task.Start.ToString("d", culture)
            : $"{task.Start.ToString("d", culture)} – {task.End.ToString("d", culture)}, {task.Days} {(task.Days == 1 ? UiTexts.Get("day") : UiTexts.Get("days"))}");
        if (!task.IsMilestone || task.IsGroup) words.Add(UiTexts.Fill($"{task.Progress.ToString("P0", culture)} done"));
        if (!string.IsNullOrEmpty(task.Note)) words.Add(task.Note);
        if (task.After.Count > 0) words.Add(UiTexts.Get("After ") + string.Join(", ", task.After.Select(t => t.Name)));
        words.AddRange(task.After.Where(task.StartsBeforeEndOf).Select(t => UiTexts.Fill($"Starts before the end of {t.Name}")));
        return string.Join(between, words);
    }

    /// <summary>What a screen reader reads for the chart.</summary>
    internal string Description
    {
        get
        {
            if (SelectedTask is { } task) return Describe(task, ". ");
            if (Span is not var (from, to)) return UiTexts.Get("No tasks");
            var all = (Tasks ?? []).SelectMany(t => t.Leaves()).Count();
            return $"{all} {(all == 1 ? UiTexts.Get("task") : UiTexts.Get("tasks"))}, {DateTime.MinValue.AddDays(from):d} – {DateTime.MinValue.AddDays(to - 1):d}";
        }
    }

    // ---- Following ----

    private void OnTasksChanged(IEnumerable<GanttTask>? old)
    {
        if (old is INotifyCollectionChanged before) CollectionChangedEventManager.RemoveHandler(before, OnListChanged);
        if (Tasks is INotifyCollectionChanged now) CollectionChangedEventManager.AddHandler(now, OnListChanged);
        Table.Roots = Tasks;
        _isPlaced = false;
        OnListChanged(null, null);
    }

    // Weak, because a plan can outlive this.
    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs? e)
    {
        var tasks = (Tasks ?? []).ToHashSet();
        foreach (var gone in _watched.Except(tasks).ToArray())
        {
            _watched.Remove(gone);
            WeakEventManager<GanttTask, EventArgs>.RemoveHandler(gone, nameof(GanttTask.Changed), OnTaskChanged);
        }
        foreach (var task in tasks)
            if (_watched.Add(task)) WeakEventManager<GanttTask, EventArgs>.AddHandler(task, nameof(GanttTask.Changed), OnTaskChanged);
        OnTaskChanged(null, EventArgs.Empty);
    }

    private void OnTaskChanged(object? sender, EventArgs e)
    {
        static bool Has(IEnumerable<GanttTask> tasks, GanttTask task) => tasks.Any(t => t == task || Has(t.Items, task));
        if (SelectedTask is { } selected && !Has(Tasks ?? [], selected)) SetCurrentValue(SelectedTaskProperty, null);
        UpdateRange();
        Chart.Tell();
    }

    private void OnSelectedChanged()
    {
        if (!ReferenceEquals(Table.SelectedItem, SelectedTask)) Table.SelectedItem = SelectedTask is { } task && Table.Items.Contains(task) ? task : null;
        Chart.Tell();
    }

    public override void OnApplyTemplate()
    {
        if (_scroll is not null) _scroll.ValueChanged -= OnScroll;
        base.OnApplyTemplate();
        foreach (var (part, name) in new (FrameworkElement, string)[] { (Table, "PART_Table"), (Chart, "PART_Chart") })
        {
            if (VisualTreeHelper.GetParent(part) is Decorator before) before.Child = null;
            if (GetTemplateChild(name) is Decorator place) place.Child = part;
        }
        _scroll = GetTemplateChild("PART_Scroll") as ScrollBar;
        if (_scroll is not null) _scroll.ValueChanged += OnScroll;
        UpdateRange();
    }

    private void OnScroll(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isScrolling) LeftDay = _range.From + e.NewValue;
    }
}
