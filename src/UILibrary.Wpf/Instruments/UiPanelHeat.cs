using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>How warm it gets in a panel: the estimate of a <see cref="PanelHeat"/>, what gives off the heat, and what helps.</summary>
public class UiPanelHeat : UiInstrument
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiPanelHeat),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiPanelHeat)d).Work()));
    public static readonly DependencyProperty HeatProperty = Add<PanelHeat?>(nameof(Heat), null);
    public static readonly DependencyProperty MeasuredProperty = Add(nameof(Measured), double.NaN);
    public static readonly DependencyProperty UnitsProperty = Add(nameof(Units), ChartUnits.Metric);

    private string _description;

    public UiPanelHeat() => _description = Description;

    /// <summary>Set a new one after a change.</summary>
    public PanelHeat? Heat { get => (PanelHeat?)GetValue(HeatProperty); set => SetValue(HeatProperty, value); }
    /// <summary>What a sensor in the panel shows, in °C, to compare with the estimate. NaN, the default, for none.</summary>
    public double Measured { get => (double)GetValue(MeasuredProperty); set => SetValue(MeasuredProperty, value); }
    public ChartUnits Units { get => (ChartUnits)GetValue(UnitsProperty); set => SetValue(UnitsProperty, value); }

    /// <summary>What is not as it should be, and what helps.</summary>
    public IReadOnlyList<InstrumentFinding> Findings { get; private set; } = [];

    protected override Size NaturalSize => new(420, 340);

    private UnitTexts Texts => UnitTexts.Of(Units);

    private void Work()
    {
        var found = new List<InstrumentFinding>();
        if (Heat is { } heat)
        {
            if (Measured > heat.MaximumInside) found.Add(new(Tone.Danger, UiTexts.Fill($"The sensor shows {Texts.DegreeText(Measured)}, and {Texts.DegreeText(heat.MaximumInside)} is allowed")));
            found.AddRange(heat.Check(Units));
        }
        Findings = found;
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private static string Watt(double watts) => watts.ToString(Math.Abs(watts) < 10 ? "0.#" : "#,0", CultureInfo.CurrentCulture) + " W";

    public override string Description => Heat is not { } heat ? UiTexts.Get("No data")
        : UiTexts.Fill($"{Texts.DegreeText(heat.Inside)} inside, with {Watt(heat.Watts)} of heat and {Texts.DegreeText(heat.Outside)} outside") + string.Concat(Findings.Select(f => ". " + f.Text));

    protected override void Draw(DrawingContext context, Size size)
    {
        double top = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 6;
        }
        if (Heat is not { } heat)
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;

        // The temperature, with the smaller numbers beside it.
        var inside = Text(Texts.DegreeText(heat.Inside), FontSize * 2.2, Foreground, bold: true, maxWidth: size.Width);
        context.DrawText(inside, new Point(0, top));
        context.DrawText(Text(UiTexts.Get("Estimate inside"), SmallSize, SecondaryBrush, maxWidth: size.Width), new Point(0, top + inside.Height));
        var small = new List<(string Name, string Value)>
        {
            (UiTexts.Get("Allowed inside"), Texts.DegreeText(heat.MaximumInside)), (UiTexts.Get("Outside"), Texts.DegreeText(heat.Outside)),
            (UiTexts.Get("Heat"), Watt(heat.Watts + heat.Sun)), (UiTexts.Get("Through the walls"), Watt(heat.WattsThroughWalls)),
        };
        if (double.IsFinite(Measured)) small.Insert(0, (UiTexts.Get("Sensor"), Texts.DegreeText(Measured)));
        if (double.IsFinite(heat.DewPoint)) small.Add((UiTexts.Get("Dew point outside"), Texts.DegreeText(heat.DewPoint)));
        var left = Math.Max(inside.Width + 24, size.Width * 0.4);
        var cell = (size.Width - left) / 2;
        var height = inside.Height + line;
        if (cell >= 60)
        {
            for (var i = 0; i < small.Count; i++)
            {
                var at = new Point(left + i % 2 * cell, top + i / 2 * (line * 2 + 6));
                context.DrawText(Text(small[i].Name, SmallSize, SecondaryBrush, maxWidth: cell - 8), at);
                context.DrawText(Text(small[i].Value, SmallSize, Foreground, bold: true, maxWidth: cell - 8), new Point(at.X, at.Y + line));
            }
            height = Math.Max(height, (small.Count + 1) / 2 * (line * 2 + 6));
        }
        top += height + 10;

        // The findings keep their place at the lower edge.
        var count = Math.Min(Findings.Count, Math.Max((int)((size.Height - top) / (line + 4)), Findings.Count > 0 ? 1 : 0));
        for (var i = 0; i < count; i++)
        {
            var words = i == count - 1 && count < Findings.Count ? Findings[i].Text + UiTexts.Fill($", and {Findings.Count - i - 1} more") : Findings[i].Text;
            DrawState(context, Findings[i].Tone, words, new Point(0, size.Height - (count - i) * (line + 4) + 2), size.Width);
        }
        DrawSources(context, heat, new Rect(0, top, size.Width, Math.Max(size.Height - top - count * (line + 4) - 4, 0)), line);
    }

    /// <summary>A bar for each source, the warmest first. Those without room are one bar.</summary>
    private void DrawSources(DrawingContext context, PanelHeat heat, Rect room, double line)
    {
        var bars = heat.Sources.Where(s => s.Total > 0).OrderByDescending(s => s.Total).Select(s => (Name: s.Count > 1 ? $"{s.Count} × {s.Name}" : s.Name, Watts: s.Total)).ToList();
        if (heat.Sun > 0) bars.Add((UiTexts.Get("Sun"), heat.Sun));
        var row = line + 7;
        var fit = (int)(room.Height / row);
        if (bars.Count == 0 || fit < 1) return;
        if (bars.Count > fit)
        {
            var rest = bars.Skip(fit - 1).ToList();
            bars = [.. bars.Take(fit - 1), (UiTexts.Fill($"{rest.Count} others"), rest.Sum(b => b.Watts))];
        }
        var most = bars.Max(b => b.Watts);
        var values = bars.Select(b => Text(Watt(b.Watts), SmallSize, Foreground, bold: true)).ToArray();
        var names = bars.Select(b => Text(b.Name, SmallSize, Foreground, maxWidth: room.Width * 0.4)).ToArray();
        var first = names.Max(n => n.Width) + 10;
        var width = Math.Max(room.Width - first - values.Max(v => v.Width) - 8, 0);
        for (var i = 0; i < bars.Count; i++)
        {
            var y = room.Y + i * row;
            context.DrawText(names[i], new Point(room.X, y));
            var length = Math.Max(width * bars[i].Watts / most, 1);
            context.DrawRectangle(AccentBrush, null, new Rect(room.X + first, y + 2, length, Math.Max(line - 4, 2)));
            context.DrawText(values[i], new Point(room.X + first + length + 6, y));
        }
    }
}
