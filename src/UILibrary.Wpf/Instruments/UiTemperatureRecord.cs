using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// A month of a <see cref="TemperatureRecord"/>: a row for each day with its line over 24 hours, the lowest and highest temperature, the time outside the limits, and who signed it.
/// Up and Down choose a day, Page Up and Page Down another month.
/// </summary>
public class UiTemperatureRecord : UiInstrument
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiTemperatureRecord),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, (d, _) => ((UiTemperatureRecord)d).Work()));
    public static readonly DependencyProperty RecordProperty = DependencyProperty.Register(nameof(Record), typeof(TemperatureRecord), typeof(UiTemperatureRecord),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, (d, e) => ((UiTemperatureRecord)d).Listen((TemperatureRecord?)e.OldValue, (TemperatureRecord?)e.NewValue)));
    public static readonly DependencyProperty MonthProperty = DependencyProperty.Register(nameof(Month), typeof(DateOnly?), typeof(UiTemperatureRecord),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiTemperatureRecord)d).Work()));
    public static readonly DependencyProperty SelectedDayProperty = DependencyProperty.Register(nameof(SelectedDay), typeof(DateOnly?), typeof(UiTemperatureRecord),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiTemperatureRecord)d).Work()));
    public static readonly DependencyProperty UnitsProperty = Add(nameof(Units), ChartUnits.Metric);

    static UiTemperatureRecord() => FocusableProperty.OverrideMetadata(typeof(UiTemperatureRecord), new FrameworkPropertyMetadata(true));

    private IReadOnlyList<RecordDay> _days = [];
    private string _description;
    private double _first; // the top of the first day

    public UiTemperatureRecord() => _description = Description;

    public TemperatureRecord? Record { get => (TemperatureRecord?)GetValue(RecordProperty); set => SetValue(RecordProperty, value); }
    /// <summary>Any day of the month to show. Null, the default, is the month of the newest reading.</summary>
    public DateOnly? Month { get => (DateOnly?)GetValue(MonthProperty); set => SetValue(MonthProperty, value); }
    /// <summary>The day that was clicked. Null for none. It may be in another month than the one on show.</summary>
    public DateOnly? SelectedDay { get => (DateOnly?)GetValue(SelectedDayProperty); set => SetValue(SelectedDayProperty, value); }
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }

    /// <summary>The first day of the month on show.</summary>
    public DateOnly ShownMonth
    {
        get
        {
            var day = Month ?? Record?.LastDay ?? DateOnly.FromDateTime(DateTime.Today);
            return new(day.Year, day.Month, 1);
        }
    }

    /// <summary>The days on show, up to the newest reading.</summary>
    public IReadOnlyList<RecordDay> Days => _days;

    private double LineHeight => Text("0", SmallSize, SecondaryBrush).Height;
    private double RowHeight => LineHeight + 8;
    private double HeadHeight => Text("0", FontSize, Foreground, bold: true).Height + 4 + 2 * RowHeight;

    protected override Size NaturalSize => new(760, HeadHeight + Math.Max(_days.Count, 1) * RowHeight + 2);

    // Weak, because a record lives longer than the page that shows it.
    private void Listen(TemperatureRecord? before, TemperatureRecord? now)
    {
        if (before is not null) WeakEventManager<TemperatureRecord, EventArgs>.RemoveHandler(before, nameof(TemperatureRecord.Changed), OnChanged);
        if (now is not null) WeakEventManager<TemperatureRecord, EventArgs>.AddHandler(now, nameof(TemperatureRecord.Changed), OnChanged);
        Work();
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        var count = _days.Count;
        Work();
        if (_days.Count != count) InvalidateMeasure();
        InvalidateVisual();
    }

    private void Work()
    {
        _days = [];
        if (Record is { FirstDay: { } first, LastDay: { } last } record)
        {
            DateOnly from = ShownMonth, to = from.AddMonths(1).AddDays(-1);
            _days = record.DaysBetween(from < first ? first : from, to > last ? last : to);
        }
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private UnitTexts Texts => UnitTexts.Of(Units);
    private string Degrees(double celsius) => double.IsFinite(celsius) ? Texts.DegreeText(celsius) : "–";
    private static string DayText(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);

    internal static Tone ToneOf(RecordState state) => state switch
    {
        RecordState.Good => Tone.Success, RecordState.Running => Tone.Accent, RecordState.Incomplete => Tone.Warning, RecordState.Deviation => Tone.Danger, _ => Tone.Neutral,
    };

    /// <summary>One line, such as "2 days outside the limits, 3 not signed".</summary>
    public string Summary
    {
        get
        {
            if (_days.Count == 0) return UiTexts.Get("No readings");
            int bad = _days.Count(d => d.State == RecordState.Deviation), missing = _days.Count(d => d.State is RecordState.Incomplete or RecordState.NoData), open = _days.Count(d => d.Signature is null && d.State != RecordState.Running);
            return string.Join(", ", new[]
            {
                bad == 1 ? UiTexts.Get("1 day outside the limits") : bad > 1 ? UiTexts.Fill($"{bad} days outside the limits") : missing == 0 ? UiTexts.Get("All days are good") : null,
                missing == 1 ? UiTexts.Get("1 day with missing readings") : missing > 1 ? UiTexts.Fill($"{missing} days with missing readings") : null,
                open == 1 ? UiTexts.Get("1 day not signed") : open > 1 ? UiTexts.Fill($"{open} days not signed") : null,
            }.Where(t => t is not null));
        }
    }

    public override string Description
    {
        get
        {
            if (_days.Count == 0) return Summary;
            if (_days.FirstOrDefault(d => d.Date == SelectedDay) is not { } day) return $"{ShownMonth.ToString("Y", CultureInfo.CurrentCulture)}: {Summary}";
            var words = $"{DayText(day.Date)}: {TemperatureRecord.StateText(day.State)}";
            if (double.IsFinite(day.Lowest)) words += ", " + UiTexts.Fill($"{Degrees(day.Lowest)} to {Degrees(day.Highest)}");
            if (day.Outside > TimeSpan.Zero) words += ", " + UiTexts.Fill($"{TemperatureRecord.TimeText(day.Outside)} outside");
            return words + (day.Signature is { } s ? ", " + UiTexts.Fill($"signed by {s.Person}") : "");
        }
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        double line = LineHeight, row = RowHeight;
        var month = ShownMonth.ToString("Y", CultureInfo.CurrentCulture);
        var title = Text(string.IsNullOrEmpty(Label) ? month : $"{Label}, {month}", FontSize, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(title, default);
        var top = title.Height + 4;
        var worst = _days.Any(d => d.State == RecordState.Deviation) ? Tone.Danger : _days.Any(d => d.State is RecordState.Incomplete or RecordState.NoData) ? Tone.Warning : _days.Count == 0 ? Tone.Neutral : Tone.Success;
        DrawState(context, worst, Record is null ? Summary : $"{Summary}. {Record.LimitText(Units)}", new Point(0, top), size.Width);
        top += row;
        _first = top + row;
        if (Record is not { } record || _days.Count == 0) return;

        (string Head, double Width, Func<RecordDay, string> Of)[] numbers =
        [
            (UiTexts.Get("Lowest"), 66, d => Degrees(d.Lowest)), (UiTexts.Get("Highest"), 66, d => Degrees(d.Highest)),
            (UiTexts.Get("Time outside"), 80, d => TemperatureRecord.TimeText(d.Outside)), (UiTexts.Get("Mean"), 66, d => Degrees(d.Mean)),
        ];
        double date = _days.Max(d => Text(DayText(d.Date), SmallSize, Foreground).Width) + 12, state = Math.Min(150, size.Width * 0.3), signed = 110;
        // The last columns go first where there is no room, and the line of the day before them.
        var shown = numbers.Length;
        double Rest() => size.Width - date - state - signed - numbers.Take(shown).Sum(n => n.Width) - 16;
        while (Rest() < 120 && shown > 3) shown--;
        if (Rest() < 120) signed = 0;
        while (Rest() < 0 && shown > 0) shown--;
        var plot = Rest() >= 80 ? Rest() : 0;

        var x = date;
        Head(UiTexts.Get("Date"), 0, date - 8);
        if (plot > 0)
        {
            // The hours above the lines.
            for (var hour = 0; hour <= 24; hour += plot >= 220 ? 6 : 12)
            {
                var text = Text(hour.ToString(CultureInfo.CurrentCulture), SmallSize, SecondaryBrush);
                context.DrawText(text, new Point(Math.Clamp(date + plot * hour / 24 - text.Width / 2, date, date + plot - text.Width), top + 4));
            }
            x += plot + 16;
        }
        var first = x;
        for (var n = 0; n < shown; n++)
        {
            x += numbers[n].Width;
            var head = Text(numbers[n].Head, SmallSize, SecondaryBrush, maxWidth: numbers[n].Width - 6);
            context.DrawText(head, new Point(x - head.Width, top + 4));
        }
        x += 16;
        if (shown == 0) x = first;
        Head(UiTexts.Get("State"), x, state - 16);
        if (signed > 0) Head(UiTexts.Get("Signed by"), x + state, size.Width - x - state);

        var ends = Ends(record);
        for (var i = 0; i < _days.Count; i++)
        {
            var day = _days[i];
            var y = _first + i * row;
            if (y > size.Height) break;
            if (day.Date == SelectedDay)
            {
                context.PushOpacity(0.25);
                context.DrawRectangle(AccentBrush, null, new Rect(0, y, size.Width, row));
                context.Pop();
                context.DrawRectangle(null, new Pen(AccentBrush, 1), new Rect(0.5, Math.Round(y) + 0.5, Math.Max(size.Width - 1, 0), Math.Round(row)));
            }
            context.DrawLine(new Pen(TrackBrush, 1), new Point(0, Math.Round(y) + 0.5), new Point(size.Width, Math.Round(y) + 0.5));
            context.DrawText(Text(DayText(day.Date), SmallSize, Foreground, maxWidth: date - 8), new Point(0, y + 4));
            if (plot > 0) DrawDay(context, record, record.ReadingsOf(day.Date), new Rect(date, y + 2, plot, row - 4), ends);
            var right = first;
            for (var n = 0; n < shown; n++)
            {
                right += numbers[n].Width;
                var text = Text(numbers[n].Of(day), SmallSize, Foreground, maxWidth: numbers[n].Width - 4);
                context.DrawText(text, new Point(right - text.Width, y + 4));
            }
            DrawState(context, ToneOf(day.State), TemperatureRecord.StateText(day.State), new Point(x, y + 4), state - 8);
            if (signed > 0 && size.Width - x - state > 8)
                context.DrawText(Text(day.Signature?.Person ?? "–", SmallSize, day.Signature is null ? SecondaryBrush : Foreground, maxWidth: size.Width - x - state), new Point(x + state, y + 4));
        }

        void Head(string words, double left, double width) => context.DrawText(Text(words, SmallSize, SecondaryBrush, maxWidth: width), new Point(left, top + 4));
    }

    /// <summary>One scale for all days, so that they can be compared. The limits are always on it.</summary>
    private (double Min, double Max) Ends(TemperatureRecord record)
    {
        var values = _days.SelectMany(d => new[] { d.Lowest, d.Highest }).Append(record.Minimum).Append(record.Maximum).Where(double.IsFinite).DefaultIfEmpty(0).ToArray();
        double min = values.Min(), max = values.Max();
        return max - min < 1 ? (min - 0.5, max + 0.5) : (min, max);
    }

    private void DrawDay(DrawingContext context, TemperatureRecord record, IReadOnlyList<TrendPoint> readings, Rect room, (double Min, double Max) ends)
    {
        double Y(double value) => room.Bottom - 1 - (value - ends.Min) / (ends.Max - ends.Min) * (room.Height - 2);
        double low = double.IsNaN(record.Minimum) ? room.Bottom : Y(record.Minimum), high = double.IsNaN(record.Maximum) ? room.Top : Y(record.Maximum);
        context.PushOpacity(0.5);
        context.DrawRectangle(TrackBrush, null, new Rect(room.X, high, room.Width, Math.Max(low - high, 0)));
        context.Pop();
        if (readings.Count == 0) return;

        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            TrendPoint? last = null;
            var column = -1;
            double lowest = 0, highest = 0;
            foreach (var reading in readings)
            {
                if (!double.IsFinite(reading.Value)) { last = null; continue; }
                var at = room.X + reading.Time.TimeOfDay / TimeSpan.FromDays(1) * room.Width;
                var isJoined = last is { } before && reading.Time > before.Time && reading.Time - before.Time <= record.LongestGap;
                last = reading;
                // Only what makes the line of a pixel longer.
                if (isJoined && (int)at == column && reading.Value >= lowest && reading.Value <= highest) continue;
                if (!isJoined) g.BeginFigure(new Point(at, Y(reading.Value)), false, false);
                g.LineTo(new Point(at, Y(reading.Value)), true, true);
                (lowest, highest) = (int)at == column && isJoined ? (Math.Min(lowest, reading.Value), Math.Max(highest, reading.Value)) : (reading.Value, reading.Value);
                column = (int)at;
            }
        }
        geometry.Freeze();
        Pen Line(Brush? brush, double width) => new(brush, width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        context.DrawGeometry(null, Line(AccentBrush, 1.2), geometry);
        // The parts outside are thicker, and not only red.
        Part(new Rect(room.X - 2, room.Top - 2, room.Width + 4, Math.Max(high - room.Top + 1.5, 0)), !double.IsNaN(record.Maximum));
        Part(new Rect(room.X - 2, low + 0.5, room.Width + 4, Math.Max(room.Bottom - low + 2, 0)), !double.IsNaN(record.Minimum));

        void Part(Rect outside, bool hasLimit)
        {
            if (!hasLimit) return;
            context.PushClip(new RectangleGeometry(outside));
            context.DrawGeometry(null, Line(DangerBrush, 2.5), geometry);
            context.Pop();
        }
    }

    // ---- Choose a day ----

    internal void Choose(Point at)
    {
        var index = (int)Math.Floor((at.Y - _first) / RowHeight);
        if (at.Y >= _first && index < _days.Count) SetCurrentValue(SelectedDayProperty, (DateOnly?)_days[index].Date);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        Choose(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _days.Count == 0 && e.Key is not (Key.PageUp or Key.PageDown)) return;
        var index = _days.Select((d, i) => (d, i)).Where(p => p.d.Date == SelectedDay).Select(p => (int?)p.i).FirstOrDefault();
        switch (e.Key)
        {
            case Key.Up: Go(index is { } up ? up - 1 : _days.Count - 1); break;
            case Key.Down: Go(index is { } down ? down + 1 : 0); break;
            case Key.Home: Go(0); break;
            case Key.End: Go(_days.Count - 1); break;
            case Key.PageUp: Turn(-1); break;
            case Key.PageDown: Turn(1); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Go(int index)
    {
        index = Math.Clamp(index, 0, _days.Count - 1);
        SetCurrentValue(SelectedDayProperty, (DateOnly?)_days[index].Date);
        BringIntoView(new Rect(0, _first + index * RowHeight, Math.Max(ActualWidth, 1), RowHeight));
    }

    /// <summary>Shows the month before or after, as far as there are readings.</summary>
    public void Turn(int months)
    {
        if (Record is not { FirstDay: { } first, LastDay: { } last }) return;
        var month = ShownMonth.AddMonths(months);
        if (month.AddMonths(1) <= first || month > last) return;
        SetCurrentValue(MonthProperty, (DateOnly?)month);
    }
}
