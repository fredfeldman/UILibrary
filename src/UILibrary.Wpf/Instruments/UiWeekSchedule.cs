using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// A week with a row for each day and the times at which something is on, or has a value of its own. The user drags the times or changes them with the keyboard.
/// Rows below the week are for exceptions.
/// </summary>
public class UiWeekSchedule : UiInstrument
{
    internal enum Grip { None, Move, From, To, New }

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private static DependencyProperty Add<T>(string name, T value, PropertyChangedCallback? changed = null, ValidateValueCallback? isValid = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(UiWeekSchedule), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, changed), isValid);

    public static readonly DependencyProperty ScheduleProperty = Add<WeekSchedule?>(nameof(Schedule), null, (d, e) => ((UiWeekSchedule)d).OnScheduleChanged((WeekSchedule?)e.OldValue, (WeekSchedule?)e.NewValue));
    public static readonly DependencyProperty HasValuesProperty = Add(nameof(HasValues), false);
    public static readonly DependencyProperty UnitProperty = Add<string?>(nameof(Unit), null);
    public static readonly DependencyProperty FormatProperty = Add(nameof(Format), "0.#");
    public static readonly DependencyProperty OnTextProperty = Add(nameof(OnText), UiTexts.Get("On"));
    public static readonly DependencyProperty OffTextProperty = Add(nameof(OffText), UiTexts.Get("Off"));
    public static readonly DependencyProperty NewValueProperty = Add(nameof(NewValue), 1.0, isValid: v => double.IsFinite((double)v));
    public static readonly DependencyProperty ValueStepProperty = Add(nameof(ValueStep), 0.5, isValid: v => (double)v is > 0 and < double.PositiveInfinity);
    public static readonly DependencyProperty TimeStepProperty = Add(nameof(TimeStep), TimeSpan.FromMinutes(15), isValid: v => (TimeSpan)v >= TimeSpan.FromMinutes(1) && (TimeSpan)v <= TimeSpan.FromHours(6));
    public static readonly DependencyProperty NowProperty = Add<DateTime?>(nameof(Now), null);
    public static readonly DependencyProperty IsReadOnlyProperty = Add(nameof(IsReadOnly), false, (d, _) => ((UiWeekSchedule)d).EndDrag(false));
    public static readonly DependencyProperty SelectedValueProperty = DependencyProperty.Register(nameof(SelectedValue), typeof(double), typeof(UiWeekSchedule),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((UiWeekSchedule)d).OnValueSet((double)e.NewValue)));

    private readonly Stack<(ScheduleDay Day, IReadOnlyList<SchedulePeriod> Before, IReadOnlyList<SchedulePeriod> After)> _undo = [], _redo = [];
    private int _row, _period = -1;
    private (Grip Grip, TimeSpan Start, SchedulePeriod? Old, SchedulePeriod? New) _drag;
    private bool _isSaying;
    private double _rowHeight;
    private ScheduleDay? _copied;

    static UiWeekSchedule()
    {
        FocusableProperty.OverrideMetadata(typeof(UiWeekSchedule), new FrameworkPropertyMetadata(true));
        foreach (var (command, run, can) in new (RoutedUICommand, Action<UiWeekSchedule>, Func<UiWeekSchedule, bool>)[]
        {
            (ApplicationCommands.Undo, s => s.Undo(), s => s.CanUndo), (ApplicationCommands.Redo, s => s.Redo(), s => s.CanRedo),
            (ApplicationCommands.Copy, s => s.CopyDay(), s => s.SelectedDay is not null), (ApplicationCommands.Paste, s => s.PasteDay(), s => s._copied is not null && s.CanEdit),
            (ApplicationCommands.Delete, s => s.Delete(), s => s.SelectedPeriod is not null && s.CanEdit), (InsertCommand, s => s.Insert(), s => s.CanEdit),
            (CopyToWeekCommand, s => s.CopyToWeek(), s => s.SelectedDay is not null && s.CanEdit),
        })
            CommandManager.RegisterClassCommandBinding(typeof(UiWeekSchedule), new CommandBinding(command, (d, _) => run((UiWeekSchedule)d), (d, e) => e.CanExecute = can((UiWeekSchedule)d)));
    }

    public UiWeekSchedule()
    {
        ContextMenu = new ContextMenu();
        foreach (var (words, command) in new (string, RoutedUICommand)[]
            { (UiTexts.Get("New period"), InsertCommand), (UiTexts.Get("Delete period"), ApplicationCommands.Delete), (UiTexts.Get("Copy day"), ApplicationCommands.Copy), (UiTexts.Get("Paste day"), ApplicationCommands.Paste), (UiTexts.Get("Copy day to the whole week"), CopyToWeekCommand) })
            ContextMenu.Items.Add(new MenuItem { Header = words, Command = command, CommandTarget = this });
    }

    /// <summary>Adds a period to the selected day.</summary>
    public static RoutedUICommand InsertCommand { get; } = new(UiTexts.Get("New period"), nameof(InsertCommand), typeof(UiWeekSchedule));
    /// <summary>Gives every day of the week the periods of the selected day.</summary>
    public static RoutedUICommand CopyToWeekCommand { get; } = new(UiTexts.Get("Copy day to the whole week"), nameof(CopyToWeekCommand), typeof(UiWeekSchedule));

    public WeekSchedule? Schedule { get => (WeekSchedule?)GetValue(ScheduleProperty); set => SetValue(ScheduleProperty, value); }
    /// <summary>True for periods with a number, such as a setpoint. False for on and off.</summary>
    public bool HasValues { get => (bool)GetValue(HasValuesProperty); set => SetValue(HasValuesProperty, value); }
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }
    /// <summary>What a period means without values, such as "Defrost".</summary>
    public string OnText { get => (string)GetValue(OnTextProperty); set => SetValue(OnTextProperty, value); }
    /// <summary>What the time between the periods means, such as "Normal, 5 °C".</summary>
    public string OffText { get => (string)GetValue(OffTextProperty); set => SetValue(OffTextProperty, value); }
    /// <summary>The value of a period that the user adds.</summary>
    public double NewValue { get => (double)GetValue(NewValueProperty); set => SetValue(NewValueProperty, value); }
    /// <summary>What + and - add to a value.</summary>
    public double ValueStep { get => (double)GetValue(ValueStepProperty); set => SetValue(ValueStepProperty, value); }
    /// <summary>What a drag rounds to and an arrow key adds.</summary>
    public TimeSpan TimeStep { get => (TimeSpan)GetValue(TimeStepProperty); set => SetValue(TimeStepProperty, value); }
    /// <summary>A mark at this moment, which the app moves on. Null for none.</summary>
    public DateTime? Now { get => (DateTime?)GetValue(NowProperty); set => SetValue(NowProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    /// <summary>The value of the selected period, for a field beside the schedule. NaN when none is selected.</summary>
    public double SelectedValue { get => (double)GetValue(SelectedValueProperty); set => SetValue(SelectedValueProperty, value); }

    /// <summary>The days of the week from the first one of the current culture, then the exceptions.</summary>
    internal IReadOnlyList<ScheduleDay> Rows => Schedule is not { } schedule ? []
        : [.. Enumerable.Range((int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek, 7).Select(d => schedule[(DayOfWeek)(d % 7)]), .. schedule.Exceptions];

    /// <summary>The day or exception in which the user works.</summary>
    public ScheduleDay? SelectedDay => _row < Rows.Count ? Rows[_row] : null;
    public SchedulePeriod? SelectedPeriod => SelectedDay is { } day && _period >= 0 && _period < day.Periods.Count ? day.Periods[_period] : null;
    /// <summary>After the user or <see cref="Select"/> chose another day or period.</summary>
    public event EventHandler? SelectionChanged;
    /// <summary>After the user changed the schedule. <see cref="WeekSchedule.Changed"/> comes after changes in code too.</summary>
    public event EventHandler? Edited;

    public bool CanUndo => _undo.Count > 0 && CanEdit;
    public bool CanRedo => _redo.Count > 0 && CanEdit;
    private bool CanEdit => !IsReadOnly && Schedule is not null;

    /// <summary>The hours, as last drawn.</summary>
    internal Rect Plot { get; private set; }
    internal double X(TimeSpan time) => Plot.Left + time / Day * Plot.Width;
    internal double RowTop(int row) => Plot.Top + row * _rowHeight + (row >= 7 ? Gap : 0);
    internal double RowHeight => _rowHeight;
    private double Gap => Rows.Count > 7 ? 8 : 0;

    protected override Size NaturalSize => new(640, 40 + Math.Max(Rows.Count, 7) * 34);

    public override string Description
    {
        get
        {
            if (Schedule is null) return UiTexts.Get("No schedule");
            if (SelectedPeriod is { } period) return $"{RowName(SelectedDay!)}, {Words(period)}";
            return SelectedDay is { } day ? $"{RowName(day)}, " + (day.Periods.Count == 0 ? UiTexts.Fill($"all day {OffText}") : string.Join(", ", day.Periods.Select(Words))) : "";
        }
    }

    private string Words(SchedulePeriod period) => UiTexts.Fill($"{Clock(period.From)} to {Clock(period.To)} {ValueOf(period)}");
    private string ValueOf(SchedulePeriod period) => HasValues ? $"{period.Value.ToString(Format, CultureInfo.CurrentCulture)} {Unit}".Trim() : OnText;
    internal static string Clock(TimeSpan time) => time == Day && CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H') ? "24:00" : (DateTime.MinValue + (time == Day ? TimeSpan.Zero : time)).ToString("t", CultureInfo.CurrentCulture);
    private static string RowName(ScheduleDay day) => day is not ScheduleException e ? day.Name : $"{day.Name}, {e.From.ToString("d", CultureInfo.CurrentCulture)}" + (e.To > e.From ? UiTexts.Fill($" to {e.To.ToString("d", CultureInfo.CurrentCulture)}") : "");

    private void OnScheduleChanged(WeekSchedule? old, WeekSchedule? now)
    {
        // Weak, because the schedule can outlive this.
        if (old is not null) WeakEventManager<WeekSchedule, EventArgs>.RemoveHandler(old, nameof(WeekSchedule.Changed), OnEdited);
        if (now is not null) WeakEventManager<WeekSchedule, EventArgs>.AddHandler(now, nameof(WeekSchedule.Changed), OnEdited);
        EndDrag(false);
        _undo.Clear();
        _redo.Clear();
        (_row, _period) = (0, -1);
        InvalidateMeasure();
        Say("");
    }

    private void OnEdited(object? sender, EventArgs e)
    {
        InvalidateMeasure();
        InvalidateVisual();
        if (_row >= Rows.Count) (_row, _period) = (0, -1);
        if (_period >= SelectedDay?.Periods.Count) _period = -1;
        if (!_isSaying) Say("");
    }

    // ---- Drawing ----

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var rows = Rows;
        double top = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 6;
        }
        if (rows.Count == 0)
        {
            context.DrawText(Text(UiTexts.Get("No schedule"), FontSize, SecondaryBrush), new Point(0, top));
            return;
        }
        var today = Now is { } moment ? Schedule!.DayFor(moment) : null;
        var names = rows.Select(r => Text(r is ScheduleException e ? $"{e.Name}, {e.From.ToString("M", CultureInfo.CurrentCulture)}" + (e.To > e.From ? $" – {e.To.ToString("M", CultureInfo.CurrentCulture)}" : "") : r.Name, FontSize, r == today ? Foreground : SecondaryBrush, bold: r == today, maxWidth: size.Width * 0.3)).ToArray();
        var left = Math.Ceiling(names.Max(n => n.Width)) + 12;
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        top += line + 6;
        _rowHeight = Math.Clamp((size.Height - top - Gap - 2) / rows.Count, 10, 44);
        if (size.Width - left - 2 < 40) return;
        Plot = new Rect(left, top, size.Width - left - 2, _rowHeight * rows.Count + Gap);

        // The hours
        var hours = new[] { 1, 2, 3, 4, 6, 12 }.First(h => h == 12 || Plot.Width / 24 * h >= Text(Clock(TimeSpan.FromHours(22)), SmallSize, SecondaryBrush).Width + 14);
        for (var hour = 0; hour <= 24; hour += hours)
        {
            var text = Text(Clock(TimeSpan.FromHours(hour)), SmallSize, SecondaryBrush);
            var at = Math.Clamp(X(TimeSpan.FromHours(hour)) - text.Width / 2, 0, Math.Max(size.Width - text.Width, 0));
            // The last one is moved in from the edge, and may need the room of the one before.
            if (hour < 24 && at + text.Width + 6 > size.Width - Text(Clock(Day), SmallSize, SecondaryBrush).Width) continue;
            context.DrawText(text, new Point(at, Plot.Top - line - 4));
        }
        for (var i = 0; i < rows.Count; i++)
        {
            var row = new Rect(Plot.Left, RowTop(i) + 1.5, Plot.Width, Math.Max(_rowHeight - 3, 4));
            context.DrawText(names[i], new Point(0, row.Top + (row.Height - names[i].Height) / 2));
            context.DrawRectangle(TrackBrush, null, row);
            for (var hour = hours; hour < 24; hour += hours)
                context.DrawLine(new Pen(Background ?? LineBrush, 1), new Point(Math.Round(X(TimeSpan.FromHours(hour))) + 0.5, row.Top), new Point(Math.Round(X(TimeSpan.FromHours(hour))) + 0.5, row.Bottom));
            if (i == _row && IsKeyboardFocused) context.DrawRectangle(null, new Pen(LineBrush, 1), Rect.Inflate(row, 1, 1));
            var periods = rows[i].Periods.AsEnumerable();
            if (i == _row && _drag.New is not null) periods = periods.Where(p => p != _drag.Old).Append(_drag.New);
            foreach (var period in periods) DrawPeriod(context, row, period, i == _row && period == (_drag.New ?? SelectedPeriod));
        }
        if (Now is { } now && rows.ToList().IndexOf(today!) is >= 0 and var nowRow)
        {
            var x = X(now.TimeOfDay);
            context.DrawLine(new Pen(DangerBrush, 2), new Point(x, RowTop(nowRow) - 2), new Point(x, RowTop(nowRow) + _rowHeight + 2));
            context.DrawGeometry(DangerBrush, null, Polygon(new(x - 4, RowTop(nowRow) - 4), new(x + 4, RowTop(nowRow) - 4), new(x, RowTop(nowRow) + 2)));
        }
        if (_drag.New is { } moved)
        {
            // The new times beside the period, until the mouse is let go.
            var text = Text($"{Clock(moved.From)} – {Clock(moved.To)}", SmallSize, Foreground, bold: true);
            var box = new Rect(0, 0, text.Width + 12, text.Height + 4);
            box.Location = new Point(Math.Clamp((X(moved.From) + X(moved.To) - box.Width) / 2, 0, Math.Max(size.Width - box.Width, 0)), RowTop(_row) - box.Height - 2 < 0 ? RowTop(_row) + _rowHeight + 2 : RowTop(_row) - box.Height - 2);
            context.DrawRoundedRectangle(TrackBrush, new Pen(LineBrush, 1), box, 3, 3);
            context.DrawText(text, new Point(box.X + 6, box.Y + 2));
        }
    }

    private void DrawPeriod(DrawingContext context, Rect row, SchedulePeriod period, bool isSelected)
    {
        var box = new Rect(new Point(X(period.From), row.Top), new Point(X(period.To), row.Bottom));
        context.PushOpacity(0.3);
        context.DrawRectangle(AccentBrush, null, box);
        context.Pop();
        context.DrawRectangle(AccentBrush, null, new Rect(box.X, box.Y, Math.Min(3, box.Width), box.Height));
        if (box.Width > 12)
        {
            var text = Text(ValueOf(period), SmallSize, Foreground, maxWidth: box.Width - 9);
            if (box.Width >= Math.Min(Text(ValueOf(period), SmallSize, Foreground).Width + 9, 50) && text.Height <= box.Height + 3) context.DrawText(text, new Point(box.X + 7, box.Y + (box.Height - text.Height) / 2));
        }
        if (isSelected) context.DrawRectangle(null, new Pen(Foreground, 2), Rect.Inflate(box, box.Width > 2 ? -1 : 0, -1));
    }

    // ---- Selecting ----

    /// <summary>Selects a period of a day, or with null the day alone.</summary>
    public void Select(ScheduleDay day, SchedulePeriod? period = null)
    {
        var row = Rows.ToList().IndexOf(day);
        if (row < 0) throw new ArgumentException("This day is not in the schedule.", nameof(day));
        Choose(row, period is null ? -1 : day.Periods.ToList().IndexOf(period));
    }

    private void Choose(int row, int period)
    {
        if ((row, period) == (_row, _period)) return;
        var old = Description;
        (_row, _period) = (row, period);
        InvalidateVisual();
        Say(old);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Say(string old)
    {
        _isSaying = true;
        SetCurrentValue(SelectedValueProperty, SelectedPeriod?.Value ?? double.NaN);
        _isSaying = false;
        RaiseDescriptionChanged(old);
        CommandManager.InvalidateRequerySuggested();
    }

    // ---- Changing ----

    private void OnValueSet(double value)
    {
        if (_isSaying) return;
        if (!CanEdit || !double.IsFinite(value) || SelectedPeriod is not { } period) { Say(""); return; }
        Replace(period, new SchedulePeriod(period.From, period.To, value));
    }

    /// <summary>One step for undo.</summary>
    private void Set(ScheduleDay day, IReadOnlyList<SchedulePeriod> periods, SchedulePeriod? selected)
    {
        var before = day.Periods;
        var old = Description;
        _isSaying = true;
        try { day.Periods = periods; }
        finally { _isSaying = false; }
        if (day.Periods == before) return;
        _undo.Push((day, before, day.Periods));
        _redo.Clear();
        Finish(day, selected, old);
    }

    private void Finish(ScheduleDay day, SchedulePeriod? selected, string old)
    {
        _row = Math.Max(Rows.ToList().IndexOf(day), 0);
        _period = selected is null ? -1 : day.Periods.ToList().IndexOf(selected);
        InvalidateVisual();
        Say(old);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        Edited?.Invoke(this, EventArgs.Empty);
    }

    private void Replace(SchedulePeriod? old, SchedulePeriod? now) => Set(SelectedDay!, [.. SelectedDay!.Periods.Where(p => p != old), .. now is null ? Array.Empty<SchedulePeriod>() : [now]], now);

    public void Undo() => Step(_undo, _redo, s => (s.After, s.Before));
    public void Redo() => Step(_redo, _undo, s => (s.Before, s.After));

    private void Step(Stack<(ScheduleDay Day, IReadOnlyList<SchedulePeriod> Before, IReadOnlyList<SchedulePeriod> After)> from, Stack<(ScheduleDay, IReadOnlyList<SchedulePeriod>, IReadOnlyList<SchedulePeriod>)> to,
        Func<(ScheduleDay Day, IReadOnlyList<SchedulePeriod> Before, IReadOnlyList<SchedulePeriod> After), (IReadOnlyList<SchedulePeriod> Is, IReadOnlyList<SchedulePeriod> Wanted)> way)
    {
        if (from.Count == 0 || !CanEdit) return;
        EndDrag(false);
        var step = from.Pop();
        var (shown, wanted) = way(step);
        // The app changed the day after that, or took it away. An old state would undo its work too.
        if (!Rows.Contains(step.Day) || !step.Day.Periods.SequenceEqual(shown)) { _undo.Clear(); _redo.Clear(); CommandManager.InvalidateRequerySuggested(); return; }
        var old = Description;
        _isSaying = true;
        try { step.Day.Periods = wanted; }
        finally { _isSaying = false; }
        to.Push(step);
        Finish(step.Day, wanted.Except(shown).FirstOrDefault(), old);
    }

    /// <summary>Deletes the selected period.</summary>
    public void Delete()
    {
        if (CanEdit && SelectedPeriod is { } period) Replace(period, null);
    }

    /// <summary>Adds a period of an hour, or less where there is less room: after the selected one, or else from 8:00.</summary>
    public void Insert()
    {
        if (!CanEdit || SelectedDay is not { } day) return;
        var from = SelectedPeriod?.To ?? TimeSpan.FromHours(8);
        foreach (var start in day.Periods.Select(p => p.To).Append(TimeSpan.Zero).Append(from).Where(t => t < Day && day.PeriodAt(t) is null).OrderBy(t => t < from).ThenBy(t => t))
        {
            var room = RoomAround(day, start, null).To - start;
            if (room >= TimeSpan.FromMinutes(1)) { Replace(null, new SchedulePeriod(start, start + (room < TimeSpan.FromHours(1) ? room : TimeSpan.FromHours(1)), ValueForNew)); return; }
        }
    }

    private double ValueForNew => HasValues ? NewValue : 1;

    /// <summary>Keeps the periods of the selected day for <see cref="PasteDay"/>.</summary>
    public void CopyDay()
    {
        if (SelectedDay is not { } day) return;
        _copied = new ScheduleDay(day.Name) { Periods = day.Periods };
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Gives the selected day the periods of the copied one.</summary>
    public void PasteDay()
    {
        if (CanEdit && _copied is not null && SelectedDay is { } day) Set(day, _copied.Periods, null);
    }

    /// <summary>Gives every day of the week the periods of the selected day. Exceptions stay. Each day is a step of its own for undo.</summary>
    public void CopyToWeek()
    {
        if (!CanEdit || SelectedDay is not { } source) return;
        var (row, period) = (_row, _period);
        foreach (var day in Rows.Take(7).ToArray()) if (day != source) Set(day, source.Periods, null);
        Choose(row, period);
    }

    /// <summary>The free time around a time, without counting one period.</summary>
    private static (TimeSpan From, TimeSpan To) RoomAround(ScheduleDay day, TimeSpan at, SchedulePeriod? without)
    {
        var others = day.Periods.Where(p => p != without).ToArray();
        return (others.Where(p => p.To <= at).Select(p => p.To).DefaultIfEmpty(TimeSpan.Zero).Max(), others.Where(p => p.From >= at).Select(p => p.From).DefaultIfEmpty(Day).Min());
    }

    private TimeSpan Snap(TimeSpan time) => Limit(TimeStep * Math.Round(time / TimeStep), TimeSpan.Zero, Day);
    private static TimeSpan Limit(TimeSpan time, TimeSpan low, TimeSpan high) => time < low ? low : time > high ? high : time;

    /// <summary>A period with other times, which stays at least a step long and off the others.</summary>
    private SchedulePeriod Changed(SchedulePeriod old, Grip grip, TimeSpan by)
    {
        var (low, high) = RoomAround(SelectedDay!, old.From, old);
        var shortest = old.To - old.From < TimeStep ? old.To - old.From : TimeStep;
        switch (grip)
        {
            case Grip.From: return new SchedulePeriod(Limit(Snap(old.From + by), low, old.To - shortest), old.To, old.Value);
            case Grip.To: return new SchedulePeriod(old.From, Limit(Snap(old.To + by), old.From + shortest, high), old.Value);
            default:
                var from = Limit(Snap(old.From + by), low, high - (old.To - old.From));
                return new SchedulePeriod(from, from + (old.To - old.From), old.Value);
        }
    }

    // ---- The mouse ----

    internal (int Row, int Period, Grip Grip)? HitAt(Point at)
    {
        if (Plot.IsEmpty || at.X < Plot.Left - 6 || at.X > Plot.Right + 6) return null;
        var rows = Rows;
        var row = Enumerable.Range(0, rows.Count).FirstOrDefault(r => at.Y >= RowTop(r) && at.Y < RowTop(r) + _rowHeight, -1);
        if (row < 0) return null;
        var periods = rows[row].Periods;
        // Inside a period its own edges come first, so that two that touch can both be taken.
        for (var i = 0; i < periods.Count; i++)
        {
            double left = X(periods[i].From), right = X(periods[i].To), edge = Math.Min(6, (right - left) / 3);
            if (at.X >= left && at.X <= right) return (row, i, at.X < left + edge ? Grip.From : at.X > right - edge ? Grip.To : Grip.Move);
        }
        for (var i = 0; i < periods.Count; i++)
            if (Math.Abs(at.X - X(periods[i].From)) <= 4) return (row, i, Grip.From);
            else if (Math.Abs(at.X - X(periods[i].To)) <= 4) return (row, i, Grip.To);
        return (row, -1, Grip.New);
    }

    private TimeSpan TimeOf(double x) => Limit(Day * ((x - Plot.Left) / Plot.Width), TimeSpan.Zero, Day);

    internal bool StartDrag(Point at)
    {
        if (HitAt(at) is not { } hit) return false;
        Choose(hit.Row, hit.Period);
        if (!CanEdit) return false;
        _drag = (hit.Grip, TimeOf(at.X), SelectedPeriod, null);
        return true;
    }

    internal void DragTo(Point at)
    {
        if (_drag.Grip == Grip.None || SelectedDay is not { } day) return;
        var now = TimeOf(at.X);
        if (_drag.Grip != Grip.New)
        {
            // A click is no drag, also when it is not quite still.
            if (_drag.New is null && Math.Abs(X(now) - X(_drag.Start)) < 3) return;
            _drag.New = Changed(_drag.Old!, _drag.Grip, now - _drag.Start);
        }
        else
        {
            var (low, high) = RoomAround(day, _drag.Start, null);
            var (from, to) = now < _drag.Start ? (now, _drag.Start) : (_drag.Start, now);
            (from, to) = (Limit(Snap(from), low, high), Limit(Snap(to), low, high));
            _drag.New = to > from ? new SchedulePeriod(from, to, ValueForNew) : null;
        }
        InvalidateVisual();
    }

    internal void EndDrag(bool takes)
    {
        var drag = _drag;
        _drag = default;
        if (drag.New is null) return;
        InvalidateVisual();
        if (takes && drag.New != drag.Old) Replace(drag.Old, drag.New);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (StartDrag(e.GetPosition(this)) && !CaptureMouse()) EndDrag(false);
        e.Handled = true;
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        Focus();
        if (HitAt(e.GetPosition(this)) is { } hit) Choose(hit.Row, hit.Period);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) DragTo(e.GetPosition(this));
        else Cursor = !CanEdit ? null : HitAt(e.GetPosition(this))?.Grip switch { Grip.From or Grip.To => Cursors.SizeWE, Grip.Move => Cursors.SizeAll, Grip.New => Cursors.Cross, _ => null };
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        EndDrag(true);
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag(false); // taken away, not let go
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }

    // ---- The keyboard ----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && SelectedDay is not null) e.Handled = Press(e.Key, Keyboard.Modifiers);
    }

    internal bool Press(Key key, ModifierKeys modifiers)
    {
        if (key == Key.Escape && _drag.Grip != Grip.None) { EndDrag(false); ReleaseMouseCapture(); return true; }
        if (_drag.Grip != Grip.None || SelectedDay is not { } day) return false;
        var sign = key is Key.Left or Key.Subtract or Key.OemMinus ? -1 : 1;
        switch (key)
        {
            case Key.Up when modifiers == ModifierKeys.None && _row > 0: Choose(_row - 1, -1); return true;
            case Key.Down when modifiers == ModifierKeys.None && _row < Rows.Count - 1: Choose(_row + 1, -1); return true;
            case Key.Left or Key.Right when modifiers == ModifierKeys.None:
                // From the day alone, right goes to its first period and left to its last.
                if (day.Periods.Count > 0) Choose(_row, _period < 0 ? sign > 0 ? 0 : day.Periods.Count - 1 : Math.Clamp(_period + sign, 0, day.Periods.Count - 1));
                return true;
            case Key.Escape when _period >= 0: Choose(_row, -1); return true;
            case Key.Insert when modifiers == ModifierKeys.None && CanEdit: Insert(); return true;
        }
        if (!CanEdit || SelectedPeriod is not { } period) return false;
        switch (key)
        {
            case Key.Left or Key.Right when modifiers is ModifierKeys.Control or ModifierKeys.Shift or (ModifierKeys.Control | ModifierKeys.Shift):
                Replace(period, Changed(period, modifiers == ModifierKeys.Control ? Grip.Move : modifiers == ModifierKeys.Shift ? Grip.To : Grip.From, TimeStep * sign));
                return true;
            case Key.Add or Key.OemPlus or Key.Subtract or Key.OemMinus when HasValues && modifiers is ModifierKeys.None or ModifierKeys.Shift:
                Replace(period, new SchedulePeriod(period.From, period.To, (double)Math.Round((decimal)Math.Clamp(period.Value + sign * ValueStep, -1e15, 1e15), 9))); // 0.1 × 3 is not quite 0.3
                return true;
        }
        return false;
    }
}
