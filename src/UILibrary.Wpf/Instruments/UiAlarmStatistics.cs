using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// How well the alarms serve the operator: the numbers of <see cref="AlarmStatistics"/> with their goals, and how many alarms came in each 10 minutes, with the floods marked. Give it a <see cref="Log"/> or stored <see cref="Records"/>.
/// </summary>
public class UiAlarmStatistics : UiChart
{
    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiAlarmStatistics),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiAlarmStatistics)d).OnSource(e)), isValid);
    public static readonly DependencyProperty LogProperty = Add<AlarmLog?>(nameof(Log), null);
    public static readonly DependencyProperty RecordsProperty = Add<IEnumerable<AlarmRecord>?>(nameof(Records), null);
    public static readonly DependencyProperty PeriodProperty = Add(nameof(Period), TimeSpan.FromDays(1), v => (TimeSpan)v >= AlarmStatistics.Step && (TimeSpan)v <= TimeSpan.FromDays(3660));
    public static readonly DependencyProperty EndProperty = Add<DateTime?>(nameof(End), null);
    public static readonly DependencyProperty GoalsProperty = Add<AlarmGoals?>(nameof(Goals), null);

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) };
    private int? _pointer;
    private bool _isQueued;
    private string _description;

    public UiAlarmStatistics()
    {
        _description = Description;
        // Time goes on, also when no alarm comes.
        _timer.Tick += (_, _) => { if (End is null) Refresh(); };
        Loaded += (_, _) => { Refresh(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Follows a log. When the log does not reach back over the whole <see cref="Period"/>, the statistics begin with <see cref="AlarmLog.CompleteSince"/>.</summary>
    public AlarmLog? Log { get => (AlarmLog?)GetValue(LogProperty); set => SetValue(LogProperty, value); }
    /// <summary>Stored history, when there is no <see cref="Log"/>. It has to reach back over the whole <see cref="Period"/>, or the mean is too low.</summary>
    public IEnumerable<AlarmRecord>? Records { get => (IEnumerable<AlarmRecord>?)GetValue(RecordsProperty); set => SetValue(RecordsProperty, value); }
    /// <summary>How far back. One day to begin with, and at least 10 minutes.</summary>
    public TimeSpan Period { get => (TimeSpan)GetValue(PeriodProperty); set => SetValue(PeriodProperty, value); }
    /// <summary>The end of the period. Null, the default, for now.</summary>
    public DateTime? End { get => (DateTime?)GetValue(EndProperty); set => SetValue(EndProperty, value); }
    /// <summary>Null for the numbers to begin with.</summary>
    public AlarmGoals? Goals { get => (AlarmGoals?)GetValue(GoalsProperty); set => SetValue(GoalsProperty, value); }

    /// <summary>As last worked out. Null without a log and records.</summary>
    public AlarmStatistics? Statistics { get; private set; }
    /// <summary>After <see cref="Statistics"/> was worked out again, such as to fill a <see cref="UiParetoChart"/>.</summary>
    public event EventHandler? StatisticsChanged;

    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    protected override Size NaturalSize => new(720, 320);
    private protected override bool IsPointing => _pointer is not null;
    internal int? Pointed => _pointer;
    /// <summary>How many times 10 minutes one column is.</summary>
    internal int StepsInColumn { get; private set; } = 1;

    private void OnSource(DependencyPropertyChangedEventArgs e)
    {
        // Weak, because a log lives as long as the app.
        if (e.Property == LogProperty)
        {
            if (e.OldValue is AlarmLog old) WeakEventManager<AlarmLog, AlarmRecordEventArgs>.RemoveHandler(old, nameof(AlarmLog.RecordChanged), OnRecordChanged);
            if (e.NewValue is AlarmLog log) WeakEventManager<AlarmLog, AlarmRecordEventArgs>.AddHandler(log, nameof(AlarmLog.RecordChanged), OnRecordChanged);
        }
        else if (e.Property == RecordsProperty)
        {
            if (e.OldValue is INotifyCollectionChanged old) CollectionChangedEventManager.RemoveHandler(old, OnRecordsChanged);
            if (e.NewValue is INotifyCollectionChanged records) CollectionChangedEventManager.AddHandler(records, OnRecordsChanged);
        }
        Refresh();
    }

    private void OnRecordChanged(object? sender, AlarmRecordEventArgs e) => Queue();
    private void OnRecordsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Queue();

    // Once for all the alarms that come together.
    private void Queue()
    {
        if (_isQueued) return;
        _isQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _isQueued = false; Refresh(); });
    }

    /// <summary>Works it out again at once. It does so by itself every 10 seconds and when alarms come.</summary>
    public void Refresh()
    {
        if ((Log?.Records ?? Records) is not { } records) Statistics = null;
        else
        {
            var end = End ?? Clock.GetLocalNow().DateTime;
            var start = end - Period;
            if (Log is { } log && log.CompleteSince > start) start = log.CompleteSince;
            // An End before the log began, or a log that has just begun.
            Statistics = start < end ? new(records, start, end, Goals) : null;
        }
        if (Statistics is null) _pointer = null;
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
        StatisticsChanged?.Invoke(this, EventArgs.Empty);
    }

    public override string Description => Statistics is not { } s ? UiTexts.Get("No data")
        : s.CountText + ". " + string.Join(", ", s.Figures.Select(f => $"{f.Name} {f.Value} ({f.Goal})"));

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Statistics is not { } s)
        {
            DrawNothing(context, size, top);
            return;
        }
        var period = Text(UiTexts.Fill($"{s.From.ToString("g", CultureInfo.CurrentCulture)} to {s.To.ToString("g", CultureInfo.CurrentCulture)}") + ", " + s.CountText, SmallSize, SecondaryBrush, maxWidth: size.Width);
        context.DrawText(period, new Point(0, top));
        top += period.Height + 10;

        // The numbers, in as many rows as they need.
        var figures = s.Figures;
        var across = Math.Clamp((int)(size.Width / 124), 1, figures.Count);
        if (across is 4 or 5) across = 3; // two even rows
        double cell = size.Width / across, height = 0;
        for (var i = 0; i < figures.Count; i++)
        {
            var figure = figures[i];
            var name = Text(figure.Name, SmallSize, SecondaryBrush, maxWidth: cell - 10);
            var value = Text(figure.Value, FontSize * 1.6, Foreground, bold: true, maxWidth: cell - 10);
            height = name.Height * 2 + value.Height + 14;
            var at = new Point(i % across * cell, top + i / across * height);
            context.DrawText(name, at);
            context.DrawText(value, new Point(at.X, at.Y + name.Height));
            DrawState(context, figure.Tone, figure.Goal, new Point(at.X, at.Y + name.Height + value.Height), cell - 10);
        }
        top += (figures.Count + across - 1) / across * height;

        if (!DrawAxes(context, size, top, 0, Math.Max(s.Busiest, s.Goals.FloodStart * 1.2))) { Plot = Rect.Empty; return; }
        double X(DateTime time) => Plot.Left + Math.Clamp((time - s.From) / (s.To - s.From), 0, 1) * Plot.Width;
        StepsInColumn = Math.Max(1, (int)Math.Ceiling(s.Steps.Count / Math.Max(Plot.Width / 3, 1)));
        foreach (var flood in s.Floods)
        {
            context.PushOpacity(0.18);
            context.DrawRectangle(DangerBrush, null, new Rect(new Point(X(flood.From), Plot.Top), new Point(Math.Max(X(flood.To), X(flood.From) + 1), Plot.Bottom)));
            context.Pop();
        }
        for (var i = 0; i < s.Steps.Count; i += StepsInColumn)
        {
            var (from, to, most) = ColumnAt(s, i);
            double left = X(from), right = X(to);
            if (_pointer == i / StepsInColumn) context.DrawRectangle(TrackBrush, null, new Rect(left, Plot.Top, Math.Max(right - left, 1), Plot.Height));
            if (most == 0) continue;
            var gap = right - left > 5 ? 1 : 0;
            context.DrawRectangle(most > s.Goals.FloodStart ? DangerBrush : SeriesBrush(0), null, new Rect(new Point(left, Math.Max(Y(most), Plot.Top)), new Point(Math.Max(right - gap, left + 1), Plot.Bottom)));
        }
        var line = Math.Round(Y(s.Goals.FloodStart)) + 0.5;
        context.DrawLine(new Pen(SecondaryBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat }, new Point(Plot.Left, line), new Point(Plot.Right, line));
        DrawLimitLines(context);
        DrawTimeAxis(context, s.From, s.To);
        if (_pointer is not { } p || p * StepsInColumn >= s.Steps.Count) return;
        var column = ColumnAt(s, p * StepsInColumn);
        var rows = new List<(Brush?, string, string)> { (SeriesBrush(0), StepsInColumn == 1 ? UiTexts.Get("Alarms") : UiTexts.Get("Most in 10 minutes"), column.Most.ToString("N0", CultureInfo.CurrentCulture)) };
        if (s.Floods.FirstOrDefault(f => f.From < column.To && f.To > column.From) is { } inFlood) rows.Add((DangerBrush, UiTexts.Get("In the flood"), inFlood.Count.ToString("N0", CultureInfo.CurrentCulture)));
        DrawTip(context, new Point((X(column.From) + X(column.To)) / 2, Plot.Top), $"{column.From.ToString("g", CultureInfo.CurrentCulture)} – {column.To.ToString("t", CultureInfo.CurrentCulture)}", rows);
    }

    /// <summary>The largest count of the 10 minutes in a column, so that a short flood is not lost in a long period.</summary>
    private (DateTime From, DateTime To, int Most) ColumnAt(AlarmStatistics s, int first)
    {
        var most = 0;
        for (var i = first; i < Math.Min(first + StepsInColumn, s.Steps.Count); i++) most = Math.Max(most, s.Steps[i]);
        var to = s.From + AlarmStatistics.Step * (first + StepsInColumn);
        return (s.From + AlarmStatistics.Step * first, to > s.To ? s.To : to, most);
    }

    private int ColumnCount => Statistics is { } s ? (s.Steps.Count + StepsInColumn - 1) / StepsInColumn : 0;

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty || Statistics is not { } s) return;
        SetPointer(Math.Clamp((int)((at.X - Plot.Left) / Plot.Width * ((s.To - s.From) / AlarmStatistics.Step) / StepsInColumn), 0, ColumnCount - 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (ColumnCount > 0) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 0, ColumnCount - 1) : 0);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? column)
    {
        if (_pointer == column) return;
        _pointer = column;
        InvalidateVisual();
    }
}
