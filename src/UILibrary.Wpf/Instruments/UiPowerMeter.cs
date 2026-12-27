using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>The face of a power meter: the power of all phases, a table of the phases, and what is not as it should be.</summary>
public class UiPowerMeter : UiInstrument
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiPowerMeter),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiPowerMeter)d).OnSource(e)));
    public static readonly DependencyProperty ReadingsProperty = Add<PowerReadings?>(nameof(Readings), null);
    public static readonly DependencyProperty DemandProperty = Add<PowerDemand?>(nameof(Demand), null);
    public static readonly DependencyProperty LimitsProperty = Add<PowerLimits?>(nameof(Limits), null);

    private string _description;

    public UiPowerMeter() => _description = Description;

    public PowerReadings? Readings { get => (PowerReadings?)GetValue(ReadingsProperty); set => SetValue(ReadingsProperty, value); }
    /// <summary>The mean of each quarter of an hour. Null leaves it out.</summary>
    public PowerDemand? Demand { get => (PowerDemand?)GetValue(DemandProperty); set => SetValue(DemandProperty, value); }
    /// <summary>What the readings are compared with. Null judges nothing.</summary>
    public PowerLimits? Limits { get => (PowerLimits?)GetValue(LimitsProperty); set => SetValue(LimitsProperty, value); }

    /// <summary>What is not as it should be, the worst first.</summary>
    public IReadOnlyList<InstrumentFinding> Findings
    {
        get
        {
            if (Limits is not { } limits) return [];
            var found = Readings?.Check(limits) ?? [];
            return Demand?.Expected > limits.MaximumDemand
                ? [.. found.Append(new(Tone.Warning, UiTexts.Fill($"The mean of this period will be too high: {Power(Demand.Expected, "kW")}"))).OrderByDescending(f => f.Tone)] : found;
        }
    }

    protected override Size NaturalSize => new(460, 300);

    private void OnSource(DependencyPropertyChangedEventArgs e)
    {
        // Weak, because the readings can outlive this.
        if (e.OldValue is PowerReadings old) PropertyChangedEventManager.RemoveHandler(old, OnReading, "");
        if (e.NewValue is PowerReadings now) PropertyChangedEventManager.AddHandler(now, OnReading, "");
        if (e.OldValue is PowerDemand before) WeakEventManager<PowerDemand, EventArgs>.RemoveHandler(before, nameof(PowerDemand.Changed), OnDemand);
        if (e.NewValue is PowerDemand demand) WeakEventManager<PowerDemand, EventArgs>.AddHandler(demand, nameof(PowerDemand.Changed), OnDemand);
        Refresh();
    }

    private void OnReading(object? sender, PropertyChangedEventArgs e) => Refresh();
    private void OnDemand(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
        InvalidateVisual();
    }

    private static string Number(double value, string format) => double.IsFinite(value) ? value.ToString(format, CultureInfo.CurrentCulture) : "–";
    // Three digits or more, whatever the size.
    private static string Power(double value) => Number(value, Math.Abs(value) < 10 ? "0.00" : Math.Abs(value) < 100 ? "0.0" : "#,0");
    private static string Power(double value, string unit) => double.IsFinite(value) ? $"{Power(value)} {unit}" : "–";

    public override string Description
    {
        get
        {
            if (Readings is not { } r) return UiTexts.Get("No data");
            if (!double.IsFinite(r.ActivePower)) return UiTexts.Get("No signal") + string.Concat(Findings.Select(f => ". " + f.Text));
            var words = Power(Math.Abs(r.ActivePower), "kW") + (r.ActivePower < 0 ? " " + UiTexts.Get("back to the supply") : "");
            if (double.IsFinite(r.PowerFactor)) words += $", {UiTexts.Get("Power factor")} {Number(Math.Abs(r.PowerFactor), "0.00")}";
            return words + string.Concat(Findings.Select(f => ". " + f.Text));
        }
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        double top = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 6;
        }
        if (Readings is not { } r)
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;

        // The power, with the smaller numbers beside it.
        var isBack = r.ActivePower < 0;
        var power = Text(Power(isBack ? -r.ActivePower : r.ActivePower, "kW"), FontSize * 2.2, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(power, new Point(0, top));
        var small = new List<(string Name, string Value)> { (UiTexts.Get("Power factor"), Number(Math.Abs(r.PowerFactor), "0.00")), (UiTexts.Get("Frequency"), double.IsFinite(r.Frequency) ? Number(r.Frequency, "0.00") + " Hz" : "–") };
        if (double.IsFinite(r.Energy)) small.Add((UiTexts.Get("Energy"), Number(r.Energy, "#,0") + " kWh"));
        if (Demand is { } demand)
        {
            small.Insert(1, (UiTexts.Fill($"Mean of {demand.Period.TotalMinutes:0} min"), Power(demand.Last, "kW")));
            small.Insert(2, (UiTexts.Get("Highest mean"), Power(demand.Peak, "kW")));
        }
        var left = Math.Max(power.Width + 24, size.Width * 0.36);
        var cell = (size.Width - left) / 2;
        if (cell >= 60)
        {
            for (var i = 0; i < Math.Min(small.Count, 6); i++)
            {
                var at = new Point(left + i % 2 * cell, top + i / 2 * (line * 2 + 6));
                context.DrawText(Text(small[i].Name, SmallSize, SecondaryBrush, maxWidth: cell - 8), at);
                context.DrawText(Text(small[i].Value, SmallSize, Foreground, bold: true, maxWidth: cell - 8), new Point(at.X, at.Y + line));
            }
            if (isBack) context.DrawText(Text(UiTexts.Get("back to the supply"), SmallSize, SecondaryBrush, maxWidth: left - 8), new Point(0, top + power.Height));
            top += Math.Max((Math.Min(small.Count, 6) + 1) / 2 * (line * 2 + 6), power.Height + (isBack ? line : 0)) + 8;
        }
        else top += power.Height + 6;

        // The findings keep their place at the lower edge.
        var findings = Findings;
        var row = line + 8;
        var tableHeight = (r.Phases.Count + 2) * row;
        var count = Math.Min(findings.Count, Math.Max((int)((size.Height - top - tableHeight) / (line + 4)), findings.Count > 0 ? 1 : 0));
        for (var i = 0; i < count; i++)
        {
            var words = i == count - 1 && count < findings.Count ? findings[i].Text + UiTexts.Fill($", and {findings.Count - i - 1} more") : findings[i].Text;
            DrawState(context, findings[i].Tone, words, new Point(0, size.Height - (count - i) * (line + 4) + 2), size.Width);
        }
        DrawTable(context, r, new Rect(0, top, size.Width, Math.Max(size.Height - top - count * (line + 4), 0)), row, line);
    }

    private void DrawTable(DrawingContext context, PowerReadings r, Rect room, double row, double line)
    {
        (string Head, Func<PowerPhase, string> Of, Func<string> All, Func<PowerPhase, bool>? IsWrong)[] columns =
        [
            ("V", p => Number(p.Voltage, "0.0"), () => "", p => Limits is { } l && Math.Abs(p.Voltage - l.NominalVoltage) > l.NominalVoltage * l.VoltageTolerance / 100),
            ("A", p => Number(p.Current, Math.Abs(p.Current) < 100 ? "0.0" : "#,0"), () => "", p => p.Current > Limits?.MaximumCurrent),
            ("kW", p => Power(p.ActivePower), () => Power(r.ActivePower), null),
            (UiTexts.Get("PF"), p => Number(Math.Abs(p.PowerFactor), "0.00"), () => Number(Math.Abs(r.PowerFactor), "0.00"), null),
            ("kvar", p => Power(p.ReactivePower), () => Power(r.ReactivePower), null),
            ("kVA", p => Power(p.ApparentPower), () => Power(r.ApparentPower), null),
        ];
        var names = r.Phases.Select(p => p.Name).Append(UiTexts.Get("All")).Select(n => Text(n, SmallSize, Foreground, bold: true, maxWidth: Math.Max(room.Width * 0.3, 1))).ToArray();
        var first = Math.Max(names.Max(n => n.Width) + 12, 40);
        // The last columns go first where there is no room.
        var shown = columns.Take(Math.Clamp((int)((room.Width - first) / 52), 1, columns.Length)).ToArray();
        var width = (room.Width - first) / shown.Length;
        var y = room.Y;
        if (y + row > room.Bottom) return;
        for (var c = 0; c < shown.Length; c++) Cell(c, shown[c].Head, false, SecondaryBrush);
        y += row;
        for (var i = 0; i <= r.Phases.Count; i++)
        {
            if (y + row > room.Bottom + 1) return;
            context.DrawLine(new Pen(i == r.Phases.Count ? LineBrush : TrackBrush, 1), new Point(room.X, Math.Round(y) + 0.5), new Point(room.Right, Math.Round(y) + 0.5));
            if (i < r.Phases.Count) context.DrawRectangle(SeriesBrush(i), null, new Rect(room.X, y + 5, 3, row - 9));
            context.DrawText(names[i], new Point(room.X + 9, y + 4));
            for (var c = 0; c < shown.Length; c++)
            {
                if (i == r.Phases.Count) { Cell(c, shown[c].All(), true, Foreground); continue; }
                var isWrong = shown[c].IsWrong?.Invoke(r.Phases[i]) == true;
                var text = Cell(c, shown[c].Of(r.Phases[i]), isWrong, Foreground);
                // Not by color alone: the number is bold and has a mark.
                if (isWrong) DrawState(context, Tone.Warning, "", new Point(text - 15, y + 4), 20);
            }
            y += row;
        }

        double Cell(int column, string words, bool bold, Brush? brush)
        {
            var text = Text(words, SmallSize, brush, bold, Math.Max(width - 6, 1));
            var x = room.X + first + (column + 1) * width - text.Width;
            context.DrawText(text, new Point(x, y + 4));
            return x;
        }
    }

    private Brush SeriesBrush(int slot) => TryFindResource("Ui.Brush.Series." + (slot % 8 + 1)) as Brush ?? AccentBrush ?? Brushes.SteelBlue;
}
