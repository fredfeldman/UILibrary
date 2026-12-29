using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace UILibrary.Wpf.Instruments;

/// <summary>A named value of a <see cref="UiBarChart"/>. <see cref="double.NaN"/> means no signal.</summary>
public sealed class BarItem(string name, double value = double.NaN) : INotifyPropertyChanged
{
    private double _value = value;

    public string Name { get; } = name;
    public double Value
    {
        get => _value;
        set
        {
            if (_value.Equals(value)) return;
            _value = value;
            PropertyChanged?.Invoke(this, new(nameof(Value)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public override string ToString() => Name;
}

/// <summary>Compares one measure across items, as columns from zero.</summary>
public class UiBarChart : UiChart
{
    private readonly HashSet<BarItem> _watched = [];
    private int? _pointer;

    public UiBarChart() => Items.CollectionChanged += OnItemsChanged;

    public ObservableCollection<BarItem> Items { get; } = [];

    internal int? Pointer => _pointer;
    private protected override bool IsPointing => _pointer is not null;

    public override string Description => Items.Count == 0 ? UiTexts.Get("No data") : string.Join(", ", Items.Select(i => $"{i.Name} {ValueText(i.Value)}"));

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Items).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnValueChanged, nameof(BarItem.Value));
        }
        foreach (var item in Items)
            if (_watched.Add(item)) PropertyChangedEventManager.AddHandler(item, OnValueChanged, nameof(BarItem.Value));
        if (_pointer >= Items.Count) _pointer = null;
        InvalidateVisual();
    }

    private void OnValueChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

    protected override void Draw(DrawingContext context, Size size)
    {
        var top = DrawTitle(context, size);
        if (Items.Count == 0)
        {
            var empty = Text(UiTexts.Get("No data"), FontSize, SecondaryBrush);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        // Always from zero: a cut-off column misstates the comparison.
        var values = Items.Select(i => i.Value).Where(double.IsFinite).Append(0).ToArray();
        if (!DrawAxes(context, size, top, values.Min(), values.Max())) return;
        DrawLimitLines(context);

        var band = Plot.Width / Items.Count;
        var width = Math.Min(24, Math.Max(band - 2, 1));
        var zero = Y(Math.Clamp(0, Axis.Min, Axis.Max));
        var columns = new List<Rect>();
        context.PushClip(new RectangleGeometry(Rect.Inflate(Plot, 0, 1)));
        for (var i = 0; i < Items.Count; i++)
        {
            if (_pointer == i) context.DrawRectangle(TrackBrush, null, new Rect(Plot.Left + i * band, Plot.Top, band, Plot.Height));
            if (double.IsFinite(Items[i].Value)) Column(Plot.Left + (i + 0.5) * band - width / 2, Y(Items[i].Value));
        }
        context.Pop();
        context.DrawLine(new Pen(LineBrush, 1), new Point(Plot.Left, Math.Round(zero) + 0.5), new Point(Plot.Right, Math.Round(zero) + 0.5));
        for (var i = 0; i < Items.Count; i++)
        {
            var name = Text(Items[i].Name, SmallSize, SecondaryBrush, maxWidth: Math.Max(band - 4, 1));
            if (band >= 16) context.DrawText(name, new Point(Plot.Left + (i + 0.5) * band - name.Width / 2, Plot.Bottom + 6));
            if (!double.IsFinite(Items[i].Value))
            {
                var none = Text("—", SmallSize, SecondaryBrush);
                context.DrawText(none, new Point(Plot.Left + (i + 0.5) * band - none.Width / 2, zero - none.Height - 2));
            }
        }
        DrawLimitNames(context, columns);
        if (_pointer is { } p)
            DrawTip(context, new Point(Plot.Left + (p + 0.5) * band, Plot.Top), Items[p].Name,
                [(SeriesBrush(0), Label ?? UiTexts.Get("Value"), ValueText(Items[p].Value)), .. (Limits ?? []).Where(l => double.IsFinite(l.Value)).Select(l => ((Brush?)null, l.Name, ValueText(l.Value)))]);

        // Round at the value, square at zero.
        void Column(double x, double y)
        {
            var height = Math.Abs(zero - y);
            if (height < 0.5) return;
            columns.Add(new Rect(new Point(x, zero), new Point(x + width, y)));
            var r = Math.Min(Math.Min(4, height), width / 2);
            var up = y < zero ? 1 : -1;
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                var turn = up > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
                g.BeginFigure(new Point(x, zero), true, true);
                g.LineTo(new Point(x, y + r * up), false, false);
                g.ArcTo(new Point(x + r, y), new Size(r, r), 0, false, turn, false, false);
                g.LineTo(new Point(x + width - r, y), false, false);
                g.ArcTo(new Point(x + width, y + r * up), new Size(r, r), 0, false, turn, false, false);
                g.LineTo(new Point(x + width, zero), false, false);
            }
            context.DrawGeometry(SeriesBrush(0), null, geometry);
        }
    }

    private protected override void PointAt(Point at)
    {
        if (Items.Count > 0 && Plot.Width > 0) SetPointer(Math.Clamp((int)((at.X - Plot.Left) / Plot.Width * Items.Count), 0, Items.Count - 1));
    }

    private protected override void MovePointer(int steps)
    {
        if (Items.Count > 0) SetPointer(_pointer is { } p ? Math.Clamp(p + steps, 0, Items.Count - 1) : 0);
    }

    private protected override void ClearPointer() => SetPointer(null);

    private void SetPointer(int? index)
    {
        if (_pointer == index) return;
        _pointer = index;
        InvalidateVisual();
    }
}
