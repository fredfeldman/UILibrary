using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A grid of values as colors, with the numbers in the fields when there is room, such as the temperatures at the shelves of a cold room.</summary>
public class UiHeatMap : UiChart
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(nameof(Values), typeof(double[,]), typeof(UiHeatMap), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiHeatMap)d)._pointer = null));
    public static readonly DependencyProperty RowNamesProperty = DependencyProperty.Register(nameof(RowNames), typeof(IReadOnlyList<string>), typeof(UiHeatMap), Meta(null));
    public static readonly DependencyProperty ColumnNamesProperty = DependencyProperty.Register(nameof(ColumnNames), typeof(IReadOnlyList<string>), typeof(UiHeatMap), Meta(null));
    public static readonly DependencyProperty ColorsProperty = DependencyProperty.Register(nameof(Colors), typeof(ColorScale), typeof(UiHeatMap), Meta(ColorScale.Heat));
    public static readonly DependencyProperty ShowNumbersProperty = DependencyProperty.Register(nameof(ShowNumbers), typeof(bool), typeof(UiHeatMap), Meta(true));

    private (int Row, int Column)? _pointer;

    /// <summary>Rows from top to bottom, then columns. NaN is a place without a value. After changing numbers in the same array, call InvalidateVisual.</summary>
    public double[,]? Values { get => (double[,]?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IReadOnlyList<string>? RowNames { get => (IReadOnlyList<string>?)GetValue(RowNamesProperty); set => SetValue(RowNamesProperty, value); }
    public IReadOnlyList<string>? ColumnNames { get => (IReadOnlyList<string>?)GetValue(ColumnNamesProperty); set => SetValue(ColumnNamesProperty, value); }
    public ColorScale Colors { get => (ColorScale)GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }
    /// <summary>Writes the numbers into the fields when they fit.</summary>
    public bool ShowNumbers { get => (bool)GetValue(ShowNumbersProperty); set => SetValue(ShowNumbersProperty, value); }

    private int Rows => Values?.GetLength(0) ?? 0;
    private int Columns => Values?.GetLength(1) ?? 0;
    internal (int Row, int Column)? Pointer => _pointer;
    private protected override bool IsPointing => _pointer is not null;

    public override string Description
    {
        get
        {
            if (Values is not { } values || Places().ToList() is not { Count: > 0 } places) return UiTexts.Get("No data");
            var (low, high) = (places.MinBy(p => values[p.Row, p.Column]), places.MaxBy(p => values[p.Row, p.Column]));
            return UiTexts.Fill($"Lowest {ValueText(values[low.Row, low.Column])} at {NameOf(low)}, highest {ValueText(values[high.Row, high.Column])} at {NameOf(high)}");
        }
    }

    private IEnumerable<(int Row, int Column)> Places() => Enumerable.Range(0, Rows).SelectMany(r => Enumerable.Range(0, Columns).Select(c => (r, c))).Where(p => double.IsFinite(Values![p.r, p.c]));
    private static string At(IReadOnlyList<string>? names, int index) => names is not null && index < names.Count ? names[index] : (index + 1).ToString(CultureInfo.CurrentCulture);
    private string NameOf((int Row, int Column) place) => $"{At(RowNames, place.Row)}, {At(ColumnNames, place.Column)}";

    internal Color ColorOf(double value)
    {
        var part = Axis.Max > Axis.Min ? Math.Clamp((value - Axis.Min) / (Axis.Max - Axis.Min), 0, 1) : 0.5;
        var color = ColorTable.Of(Colors)[(int)Math.Round(part * 255)];
        return Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color);
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (Values is not { } values || Rows == 0 || Columns == 0 || !Places().Any())
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var numbers = Places().Select(p => values[p.Row, p.Column]).ToList();
        Axis = (double.IsFinite(Minimum) ? Minimum : numbers.Min(), double.IsFinite(Maximum) ? Maximum : numbers.Max());

        var line = Text("0", SmallSize, SecondaryBrush).Height;
        var rows = Enumerable.Range(0, Rows).Select(r => Text(At(RowNames, r), SmallSize, SecondaryBrush, maxWidth: size.Width / 4)).ToList();
        string[] ends = [Axis.Max.ToString(Format, CultureInfo.CurrentCulture), Axis.Min.ToString(Format, CultureInfo.CurrentCulture)];
        var legend = 12 + 14 + 6 + ends.Max(e => Text(e, SmallSize, SecondaryBrush).Width);
        var left = rows.Max(r => r.Width) + 8;
        var plot = new Rect(left, top, Math.Max(size.Width - left - legend, 0), Math.Max(size.Height - top - line - 6, 0));
        if (plot.Width < 10 || plot.Height < 10) return;
        Plot = plot;
        var most = plot.Width / Columns;
        var fits = ShowNumbers && plot.Height / Rows >= line && numbers.Max(n => Text(n.ToString(Format, CultureInfo.CurrentCulture), SmallSize, Foreground).Width) + 6 <= most;
        for (var r = 0; r < Rows; r++)
        {
            for (var c = 0; c < Columns; c++)
            {
                var field = FieldOf(r, c);
                var value = values[r, c];
                if (!double.IsFinite(value)) { context.DrawRectangle(null, new Pen(TrackBrush, 1), Rect.Inflate(field, -1, -1)); continue; }
                var color = ColorOf(value);
                // A little over the next one, which covers it again. Else thin lines show between them.
                context.DrawRectangle(new SolidColorBrush(color), null, new Rect(field.X, field.Y, field.Width + (c < Columns - 1 ? 0.7 : 0), field.Height + (r < Rows - 1 ? 0.7 : 0)));
                if (!fits) continue;
                var text = Text(value.ToString(Format, CultureInfo.CurrentCulture), SmallSize, InkOn(color));
                context.DrawText(text, new Point(field.X + (field.Width - text.Width) / 2, field.Y + (field.Height - text.Height) / 2));
            }
            if (r % Math.Ceiling(line / (plot.Height / Rows)) == 0) context.DrawText(rows[r], new Point(left - 8 - rows[r].Width, FieldOf(r, 0).Y + (plot.Height / Rows - rows[r].Height) / 2));
        }
        var right = double.NegativeInfinity;
        for (var c = 0; c < Columns; c++)
        {
            var text = Text(At(ColumnNames, c), SmallSize, SecondaryBrush, maxWidth: Math.Max(most, 40));
            var x = FieldOf(0, c).X + (most - text.Width) / 2;
            if (x < right + 6) continue;
            context.DrawText(text, new Point(x, plot.Bottom + 4));
            right = x + text.Width;
        }

        // What the colors stand for.
        var strip = new Rect(plot.Right + 12, plot.Top, 14, plot.Height);
        var stops = new GradientStopCollection(Enumerable.Range(0, 17).Select(i => new GradientStop(ColorOf(Axis.Max - (Axis.Max - Axis.Min) * i / 16), i / 16.0)));
        context.DrawRectangle(new LinearGradientBrush(stops, 90), new Pen(LineBrush, 1), strip);
        context.DrawText(Text(ends[0], SmallSize, SecondaryBrush), new Point(strip.Right + 6, strip.Top));
        if (strip.Height > 2.5 * line) context.DrawText(Text(ends[1], SmallSize, SecondaryBrush), new Point(strip.Right + 6, strip.Bottom - line));

        if (_pointer is not { } at) return;
        var chosen = FieldOf(at.Row, at.Column);
        context.DrawRectangle(null, new Pen(Background, 4), chosen);
        context.DrawRectangle(null, new Pen(Foreground, 2), chosen);
        DrawTip(context, new Point(chosen.Right - 6, chosen.Y), NameOf(at), [(null, "", ValueText(values[at.Row, at.Column]))]);
    }

    // On whole units, so that no gaps show between the fields.
    private Rect FieldOf(int row, int column)
    {
        double X(int c) => Math.Round(Plot.X + Plot.Width * c / Columns);
        double Y(int r) => Math.Round(Plot.Y + Plot.Height * r / Rows);
        return new Rect(new Point(X(column), Y(row)), new Point(X(column + 1), Y(row + 1)));
    }

    private protected override void PointAt(Point at) => SetPointer(Plot.Contains(at)
        ? (Math.Min((int)((at.Y - Plot.Y) / Plot.Height * Rows), Rows - 1), Math.Min((int)((at.X - Plot.X) / Plot.Width * Columns), Columns - 1)) : null);

    private protected override void MovePointer(int steps) => Move(0, steps);
    private protected override void ClearPointer() => SetPointer(null);

    private void Move(int rows, int columns)
    {
        if (Rows == 0 || Columns == 0) return;
        SetPointer(_pointer is { } p ? (Math.Clamp(p.Row + rows, 0, Rows - 1), Math.Clamp(p.Column + columns, 0, Columns - 1)) : (0, 0));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down)
        {
            Move(e.Key == Key.Up ? -1 : 1, 0);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private void SetPointer((int, int)? place)
    {
        if (_pointer == place) return;
        _pointer = place;
        InvalidateVisual();
    }
}
