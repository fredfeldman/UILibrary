using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// What matters most: columns from the largest to the smallest, and a line that adds them up to 100 %. The columns and the line have the same scale. The few that make most of it have the strong color.
/// </summary>
public class UiParetoChart : UiChart
{
    private static DependencyProperty Add<T>(string name, T value, ValidateValueCallback? isValid = null) => DependencyProperty.Register(name, typeof(T), typeof(UiParetoChart),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiParetoChart)d).Work()), isValid);
    public static readonly DependencyProperty ItemsProperty = Add<IEnumerable<ParetoItem>?>(nameof(Items), null);
    public static readonly DependencyProperty MaximumColumnsProperty = Add(nameof(MaximumColumns), 10, v => (int)v is >= 2 and <= 100);
    public static readonly DependencyProperty MarkedShareProperty = Add(nameof(MarkedShare), 0.8, v => (double)v is >= 0 and <= 1);
    public static readonly DependencyProperty SelectedNameProperty = DependencyProperty.Register(nameof(SelectedName), typeof(string), typeof(UiParetoChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private const int NameLines = 3;
    private int? _pointer;
    private string _description;

    public UiParetoChart() => _description = Description;

    /// <summary>In any order. Set a new list to show new values.</summary>
    public IEnumerable<ParetoItem>? Items { get => (IEnumerable<ParetoItem>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    /// <summary>With more things than this, the last column is the sum of the smallest.</summary>
    public int MaximumColumns { get => (int)GetValue(MaximumColumnsProperty); set => SetValue(MaximumColumnsProperty, value); }
    /// <summary>The columns that make this share together have the strong color. 0.8 to begin with, 0 for none.</summary>
    public double MarkedShare { get => (double)GetValue(MarkedShareProperty); set => SetValue(MarkedShareProperty, value); }
    /// <summary>What the user clicked, such as to filter a table by it. A click on the same column takes it back. The sum of the smallest cannot be selected.</summary>
    public string? SelectedName { get => (string?)GetValue(SelectedNameProperty); set => SetValue(SelectedNameProperty, value); }

    public ParetoAnalysis Analysis { get; private set; } = new([]);

    protected override Size NaturalSize => new(560, 300);
    private protected override bool IsPointing => _pointer is not null;
    internal int? Pointed => _pointer;

    // 100 % is at the top, whatever number that is. A limit above it still fits.
    private protected override double FixedMaximum => (Limits ?? []).Select(l => l.Value).Where(double.IsFinite).Append(Analysis.Total).Max();

    private void Work()
    {
        Analysis = new(Items ?? [], MaximumColumns);
        _pointer = null;
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    private static string Percent(double share) => $"{(share * 100).ToString("0.#", CultureInfo.CurrentCulture)} %";

    private string Summary => Analysis.CountFor(MarkedShare) is var count && count == 1 ? UiTexts.Fill($"1 of {Analysis.Count} makes {Percent(MarkedShare)}") : UiTexts.Fill($"{count} of {Analysis.Count} make {Percent(MarkedShare)}");

    public override string Description => Analysis.Count == 0 ? UiTexts.Get("No data")
        : (MarkedShare > 0 ? Summary + ". " : "") + string.Join(", ", Analysis.Columns.Select(c => $"{c.Name} {ValueText(c.Value)}"));

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        var columns = Analysis.Columns;
        if (columns.Count == 0)
        {
            DrawNothing(context, size, top);
            return;
        }
        var all = Text("100 %", SmallSize, SecondaryBrush);
        if (MarkedShare > 0)
        {
            context.DrawText(Text(Summary, SmallSize, Foreground, maxWidth: size.Width), new Point(0, top));
            top += all.Height + 4;
        }
        // Room for the names below, and for the percents to the right.
        var right = Math.Ceiling(all.Width) + 8;
        if (!DrawAxes(context, new Size(Math.Max(size.Width - right, 1), Math.Max(size.Height - (NameLines - 1) * all.Height, 1)), top, 0, Analysis.Total)) { Plot = Rect.Empty; return; }
        var tick = new Pen(LineBrush, 1);
        for (var share = 0; share <= 100; share += Plot.Height < 90 ? 50 : 20)
        {
            var y = Math.Round(Y(Analysis.Total * share / 100)) + 0.5;
            if (y < Plot.Top - 1) continue;
            var text = Text(UiTexts.Format("{0} %", share), SmallSize, SecondaryBrush);
            context.DrawLine(tick, new Point(Plot.Right, y), new Point(Plot.Right + 4, y));
            context.DrawText(text, new Point(Plot.Right + 8, y - text.Height / 2));
        }

        var band = Plot.Width / columns.Count;
        var width = Math.Max(band - Math.Clamp(band * 0.2, 1, 14), 1);
        var marked = MarkedShare > 0 ? Analysis.CountFor(MarkedShare) : 0;
        var line = new List<Point> { };
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 4, 4)));
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            var middle = Plot.Left + (i + 0.5) * band;
            if (_pointer == i) context.DrawRectangle(TrackBrush, null, new Rect(Plot.Left + i * band, Plot.Top, band, Plot.Height));
            var isStrong = i < marked && !column.IsRest;
            if (!isStrong) context.PushOpacity(0.45);
            var box = new Rect(new Point(middle - width / 2, Math.Min(Y(column.Value), Plot.Bottom - 1)), new Point(middle + width / 2, Plot.Bottom));
            context.DrawRectangle(SeriesBrush(0), null, box);
            if (!isStrong) context.Pop();
            if (!column.IsRest && column.Name == SelectedName) context.DrawRectangle(null, new Pen(Foreground, 2), box);
            line.Add(new Point(middle, Y(Analysis.Total * column.RunningShare)));
        }
        var pen = new Pen(SeriesBrush(1), 2) { LineJoin = PenLineJoin.Round };
        for (var i = 1; i < line.Count; i++) context.DrawLine(pen, line[i - 1], line[i]);
        foreach (var point in line) context.DrawEllipse(SeriesBrush(1), null, point, 3, 3);
        context.Pop();
        context.DrawLine(tick, new Point(Plot.Left, Math.Round(Plot.Bottom) + 0.5), new Point(Plot.Right, Math.Round(Plot.Bottom) + 0.5));
        context.DrawLine(tick, new Point(Math.Round(Plot.Right) + 0.5, Plot.Top), new Point(Math.Round(Plot.Right) + 0.5, Plot.Bottom));

        for (var i = 0; i < columns.Count && band >= 24; i++)
        {
            var name = Text(columns[i].Name, SmallSize, !columns[i].IsRest && columns[i].Name == SelectedName ? Foreground : SecondaryBrush, maxWidth: band - 6);
            name.MaxLineCount = NameLines;
            name.TextAlignment = TextAlignment.Center;
            context.DrawText(name, new Point(Plot.Left + i * band + 3, Plot.Bottom + 5));
        }
        DrawLimitLines(context);
        if (_pointer is not { } p || p >= columns.Count) return;
        DrawTip(context, new Point(Plot.Left + (p + 0.5) * band, Plot.Top), columns[p].Name,
        [
            (SeriesBrush(0), Label ?? UiTexts.Get("Value"), ValueText(columns[p].Value)), (null, UiTexts.Get("Share"), Percent(columns[p].Share)), (SeriesBrush(1), UiTexts.Get("With all before"), Percent(columns[p].RunningShare)),
        ]);
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.IsEmpty && Analysis.Columns.Count > 0) SetPointer(Math.Clamp((int)((at.X - Plot.Left) / Plot.Width * Analysis.Columns.Count), 0, Analysis.Columns.Count - 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (Analysis.Columns.Count > 0) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 0, Analysis.Columns.Count - 1) : 0);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? column)
    {
        if (_pointer == column) return;
        _pointer = column;
        InvalidateVisual();
    }

    private bool SelectPointed()
    {
        if (_pointer is not { } p || p >= Analysis.Columns.Count || Analysis.Columns[p] is not { IsRest: false } column) return false;
        SetCurrentValue(SelectedNameProperty, SelectedName == column.Name ? null : column.Name);
        return true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        e.Handled = SelectPointed();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key is Key.Enter or Key.Space) e.Handled = SelectPointed();
    }
}
