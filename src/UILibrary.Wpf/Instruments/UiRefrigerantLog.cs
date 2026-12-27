using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>The leak rates of a <see cref="RefrigerantLog"/> against their limit, the work that was done, and what is due.</summary>
public class UiRefrigerantLog : UiChart
{
    public static readonly DependencyProperty LogProperty = DependencyProperty.Register(nameof(Log), typeof(RefrigerantLog), typeof(UiRefrigerantLog),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiRefrigerantLog)d).Listen((RefrigerantLog?)e.OldValue, (RefrigerantLog?)e.NewValue)));
    public static readonly DependencyProperty TodayProperty = DependencyProperty.Register(nameof(Today), typeof(DateOnly?), typeof(UiRefrigerantLog),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiRefrigerantLog)d).Refresh()));
    public static readonly DependencyProperty UnitsProperty = DependencyProperty.Register(nameof(Units), typeof(ChartUnits), typeof(UiRefrigerantLog),
        new FrameworkPropertyMetadata(ChartUnits.Metric, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiRefrigerantLog)d).Refresh()));

    private IReadOnlyList<LeakRate> _rates = [];
    private (DateOnly From, DateOnly To) _time;
    private DateOnly? _pointer;
    private string _description;

    public UiRefrigerantLog() => _description = Description;

    public RefrigerantLog? Log { get => (RefrigerantLog?)GetValue(LogProperty); set => SetValue(LogProperty, value); }
    /// <summary>The day to compare with what is due. Null, the default, is today. A page that stays open over midnight has to set it.</summary>
    public DateOnly? Today { get => (DateOnly?)GetValue(TodayProperty); set => SetValue(TodayProperty, value); }
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }

    /// <summary>What is due, and what has to be reported.</summary>
    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    protected override Size NaturalSize => new(560, 320);
    private protected override bool IsPointing => _pointer is not null;
    internal DateOnly? Pointed => _pointer;
    private protected override string? ShownUnit => UiTexts.Get("% a year");
    private DateOnly Now => Today ?? DateOnly.FromDateTime(DateTime.Today);

    // Weak, because a log lives longer than the page that shows it.
    private void Listen(RefrigerantLog? before, RefrigerantLog? now)
    {
        if (before is not null) WeakEventManager<RefrigerantLog, EventArgs>.RemoveHandler(before, nameof(RefrigerantLog.Changed), OnChanged);
        if (now is not null) WeakEventManager<RefrigerantLog, EventArgs>.AddHandler(now, nameof(RefrigerantLog.Changed), OnChanged);
        _pointer = null;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        _rates = Log?.Rates() ?? [];
        Findings = Log?.Check(Now) ?? [];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    private string Mass(double kilograms)
    {
        var (factor, unit) = RefrigerantLog.MassOf(Units);
        return $"{(kilograms * factor).ToString("#,0.##", CultureInfo.CurrentCulture)} {unit}";
    }

    private static string Percent(double value) => UiTexts.Format("{0} %", value.ToString("0.#", CultureInfo.CurrentCulture));
    private static string Day(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);

    private (Tone Tone, string Text) Status => Log is not { } log ? (Tone.Neutral, UiTexts.Get("No data"))
        : _rates.Count == 0 ? (Tone.Success, UiTexts.Get("Nothing had to be added"))
        : _rates[^1].IsTooHigh ? (Tone.Danger, UiTexts.Fill($"Leak rate {Percent(_rates[^1].Percent)} a year, and {Percent(log.Rules.Limit)} is allowed"))
        : (log.IsCovered ? Tone.Success : Tone.Neutral, UiTexts.Fill($"Leak rate {Percent(_rates[^1].Percent)} a year"));

    public override string Description => Log is null ? Status.Text : Status.Text + string.Concat(Figures().Select(f => $", {f.Name} {f.Value}")) + string.Concat(Findings.Select(f => ". " + f.Text));

    private IEnumerable<(string Name, string Value)> Figures()
    {
        yield return (UiTexts.Get("Full charge"), Mass(Log!.FullCharge));
        yield return (UiTexts.Get("Added within a year"), Mass(Log.LostBetween(Now.AddDays(-364), Now)));
        if (_rates.Count > 0) yield return (UiTexts.Get("Last added"), Day(_rates[^1].Date));
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var line = Text("0", SmallSize, Foreground).Height;
        double top = 0;
        if (Log is { } titled)
        {
            var name = Text(string.IsNullOrEmpty(Label) ? $"{titled.Name}, {titled.Refrigerant}, {ShownUnit}" : $"{Label}, {titled.Refrigerant}, {ShownUnit}", FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(name, default);
            top = name.Height + 6;
        }
        else top = DrawTitle(context, size);
        if (Log is not { } log)
        {
            DrawNothing(context, size, top);
            return;
        }
        var (tone, words) = Status;
        DrawState(context, tone, words, new Point(0, top), size.Width);
        top += line + 6;
        var figures = Figures().ToArray();
        var cell = size.Width / figures.Length;
        if (cell >= 90)
        {
            for (var i = 0; i < figures.Length; i++)
            {
                context.DrawText(Text(figures[i].Name, SmallSize, SecondaryBrush, maxWidth: cell - 8), new Point(i * cell, top));
                context.DrawText(Text(figures[i].Value, FontSize, Foreground, bold: true, maxWidth: cell - 8), new Point(i * cell, top + line));
            }
            top += line * 2 + 12;
        }
        var bottom = size.Height;
        foreach (var finding in Findings.Take(Math.Max((int)((size.Height - top - 120) / (line + 4)), 1)).Reverse())
        {
            bottom -= line + 4;
            DrawState(context, finding.Tone, finding.Text, new Point(0, bottom + 2), size.Width);
        }
        var work = log.Entries.Where(e => e.Date <= Now && !e.HasAmount || e.Work is RefrigerantWork.Installation or RefrigerantWork.Retrofit).ToArray();
        // The marks of the work have a strip of their own, below the plot.
        var strip = work.Length > 0 ? line + 6 : 0;
        if (bottom - top - strip < 70 || !DrawAxes(context, new Size(size.Width, bottom - strip - 2), top, 0, _rates.Select(r => r.Percent).Append(log.Rules.Limit).Max())) { Plot = Rect.Empty; return; }

        var first = log.Entries.Count > 0 ? log.Entries[0].Date : Now;
        _time = (first < Now.AddYears(-1) ? first : Now.AddYears(-1), Now);
        DrawTimeAxis(context, _time.From.ToDateTime(default), _time.To.ToDateTime(default));
        var boxes = new List<Rect>();
        foreach (var rate in _rates)
        {
            if (rate.Date > Now) continue;
            var x = X(rate.Date);
            var box = new Rect(new Point(x - 4, Math.Max(Y(rate.Percent), Plot.Top)), new Point(x + 4, Plot.Bottom));
            context.DrawRectangle(rate.IsTooHigh ? DangerBrush : AccentBrush, null, box);
            boxes.Add(box);
        }
        var limit = Math.Round(Y(log.Rules.Limit)) + 0.5;
        if (log.IsCovered && limit >= Plot.Top && limit <= Plot.Bottom)
        {
            context.DrawLine(new Pen(SecondaryBrush, 1.5) { DashStyle = new DashStyle([4, 2.7], 0), DashCap = PenLineCap.Flat }, new Point(Plot.Left, limit), new Point(Plot.Right, limit));
            var text = Text(UiTexts.Fill($"Limit {Percent(log.Rules.Limit)}"), SmallSize, Foreground, maxWidth: Plot.Width);
            var y = limit - text.Height - 2 >= Plot.Top ? limit - text.Height - 2 : limit + 2;
            var spots = Enumerable.Range(0, 11).Select(i => new Rect(Plot.Left + 4 + Math.Max(Plot.Width - text.Width - 8, 0) * i / 10, y, text.Width, text.Height)).ToArray();
            context.DrawText(text, spots.Where(s => !boxes.Any(Rect.Inflate(s, 3, 0).IntersectsWith)).DefaultIfEmpty(spots[0]).First().TopLeft);
        }
        var right = double.NegativeInfinity;
        foreach (var entry in work)
        {
            var x = X(entry.Date);
            var y = Plot.Bottom + line + 12;
            context.DrawGeometry(entry.Work is RefrigerantWork.FirstTest or RefrigerantWork.FollowUpTest ? SuccessBrush : SecondaryBrush, null, Polygon(new(x, y), new(x + 4, y + 7), new(x - 4, y + 7)));
            var text = Text(RefrigerantLog.WorkText(entry.Work), SmallSize, SecondaryBrush);
            var left = x + 7;
            // A mark without a name has it in its tooltip.
            if (left < right + 6 || left + text.Width > size.Width || work.Any(o => o != entry && X(o.Date) > x + 1 && X(o.Date) - 6 < left + text.Width)) continue;
            context.DrawText(text, new Point(left, y - text.Height / 2 + 3));
            right = left + text.Width;
        }

        if (_pointer is not { } pointer) return;
        var at = X(pointer);
        context.DrawLine(new Pen(LineBrush, 1), new Point(at, Plot.Top), new Point(at, Plot.Bottom));
        var rows = log.Entries.Where(e => e.Date == pointer).Select(e => ((Brush?)null, RefrigerantLog.WorkText(e.Work), e.HasAmount ? Mass(e.Amount) : e.Person ?? "")).ToList();
        if (_rates.FirstOrDefault(r => r.Date == pointer) is { } found)
        {
            rows.Add((null, UiTexts.Get("Leak rate"), UiTexts.Fill($"{Percent(found.Percent)} a year")));
            rows.Add((null, UiTexts.Get("Worked out from"), UiTexts.Fill($"{Mass(found.Amount)} in {found.Days} days")));
        }
        DrawTip(context, new Point(at, Plot.Top), pointer.ToString("D", CultureInfo.CurrentCulture), rows);
    }

    private double X(DateOnly day) => Plot.Left + (double)(day.DayNumber - _time.From.DayNumber) / Math.Max(_time.To.DayNumber - _time.From.DayNumber, 1) * Plot.Width;

    private DateOnly[] PointedDays => [.. (Log?.Entries ?? []).Select(e => e.Date).Where(d => d <= Now).Distinct()];

    private protected override void PointAt(Point at)
    {
        if (Plot.IsEmpty) return;
        SetPointer(PointedDays.Where(d => Math.Abs(X(d) - at.X) < 24).OrderBy(d => Math.Abs(X(d) - at.X)).Select(d => (DateOnly?)d).FirstOrDefault());
    }

    private protected override void MovePointer(int steps)
    {
        var days = PointedDays;
        if (days.Length == 0) return;
        SetPointer(days[_pointer is { } p ? Math.Clamp(Array.IndexOf(days, p) + steps, 0, days.Length - 1) : days.Length - 1]);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(DateOnly? day)
    {
        if (_pointer == day) return;
        _pointer = day;
        InvalidateVisual();
    }
}
