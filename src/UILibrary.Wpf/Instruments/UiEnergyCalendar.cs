using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UILibrary.Wpf.Instruments;

/// <summary>What a <see cref="UiEnergyCalendar"/> shows.</summary>
public enum EnergyCalendarView
{
    /// <summary>A field for each day, with the weeks side by side. It shows weekends, holidays and seasons.</summary>
    Days,
    /// <summary>A field for each hour, with the days side by side and midnight at the top. It shows what runs at night, and what starts too early.</summary>
    Hours,
}

/// <summary>The energy use of a year as colors.</summary>
public class UiEnergyCalendar : UiChart
{
    private static DependencyProperty Add<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(UiEnergyCalendar),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((UiEnergyCalendar)d).Work()));
    public static readonly DependencyProperty UseProperty = DependencyProperty.Register(nameof(Use), typeof(EnergyUse), typeof(UiEnergyCalendar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((UiEnergyCalendar)d).Listen((EnergyUse?)e.OldValue, (EnergyUse?)e.NewValue)));
    public static readonly DependencyProperty YearProperty = Add(nameof(Year), 0);
    public static readonly DependencyProperty ViewProperty = Add(nameof(View), EnergyCalendarView.Days);
    public static readonly DependencyProperty ColorsProperty = Add(nameof(Colors), ColorScale.Heat);
    public static readonly DependencyProperty SelectedDayProperty = DependencyProperty.Register(nameof(SelectedDay), typeof(DateOnly?), typeof(UiEnergyCalendar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private (DateOnly Day, int Hour)? _pointer;
    private string _description;
    private int _year;
    private EnergyDay[] _days = [];

    // Without it the fields of the hours run into each other.
    public UiEnergyCalendar()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        _description = Description;
        Work();
    }

    public EnergyUse? Use { get => (EnergyUse?)GetValue(UseProperty); set => SetValue(UseProperty, value); }
    /// <summary>0, the default, is the last year that something is known of.</summary>
    public int Year { get => (int)GetValue(YearProperty); set => SetValue(YearProperty, value); }
    public EnergyCalendarView View { get => (EnergyCalendarView)GetValue(ViewProperty); set => SetValue(ViewProperty, value); }
    public ColorScale Colors { get => (ColorScale)GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }
    /// <summary>The day that was clicked, or chosen with Enter. Null for none.</summary>
    public DateOnly? SelectedDay { get => (DateOnly?)GetValue(SelectedDayProperty); set => SetValue(SelectedDayProperty, value); }

    /// <summary>The year on show.</summary>
    public int ShownYear => _year;
    /// <summary>What was used in the year on show, as far as it is known.</summary>
    public double Total => _days.Sum(d => d.Energy);

    protected override Size NaturalSize => new(720, 200);
    private protected override bool IsPointing => _pointer is not null;
    internal (DateOnly Day, int Hour)? Pointed => _pointer;

    private DateOnly First => new(_year, 1, 1);
    private int Length => DateTime.IsLeapYear(_year) ? 366 : 365;
    private static DayOfWeek WeekStart => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
    private static int RowOf(DateOnly day) => ((int)day.DayOfWeek - (int)WeekStart + 7) % 7;
    private int ColumnOf(DateOnly day) => (day.DayOfYear - 1 + RowOf(First)) / 7;
    private int Columns => View == EnergyCalendarView.Days ? ColumnOf(First.AddDays(Length - 1)) + 1 : Length;
    private int Rows => View == EnergyCalendarView.Days ? 7 : 24;

    // Weak, so that the numbers of a meter do not keep a closed page alive.
    private void Listen(EnergyUse? before, EnergyUse? now)
    {
        if (before is not null) WeakEventManager<EnergyUse, EventArgs>.RemoveHandler(before, nameof(EnergyUse.Changed), OnChanged);
        if (now is not null) WeakEventManager<EnergyUse, EventArgs>.AddHandler(now, nameof(EnergyUse.Changed), OnChanged);
        Work();
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        Work();
        InvalidateVisual();
    }

    private void Work()
    {
        var days = Use?.Days ?? [];
        var year = Year is >= 1 and <= 9998 ? Year : days.Count > 0 ? days.Max(d => d.Date.Year) : DateTime.Today.Year;
        if (year != _year) _pointer = null;
        _year = year;
        _days = [.. days.Where(d => d.Date.Year == year)];
        var old = _description;
        _description = Description;
        RaiseDescriptionChanged(old);
    }

    // A day that is not over looks like one with little use.
    private EnergyDay[] ToCompare => _days.Where(d => d.IsComplete).ToArray() is { Length: > 0 } complete ? complete : _days;

    private static string DayText(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);

    public override string Description
    {
        get
        {
            if (_days.Length == 0) return UiTexts.Get("No data");
            var days = ToCompare;
            var (low, high) = (days.MinBy(d => d.Energy), days.MaxBy(d => d.Energy));
            return UiTexts.Fill($"{_year}: {ValueText(Total)} on {_days.Length} days. Most {ValueText(high.Energy)} on {DayText(high.Date)}, least {ValueText(low.Energy)} on {DayText(low.Date)}");
        }
    }

    internal Rect FieldOf(DateOnly day, int hour = 0)
    {
        var (column, row) = View == EnergyCalendarView.Days ? (ColumnOf(day), RowOf(day)) : (day.DayOfYear - 1, hour);
        return new Rect(Plot.X + Plot.Width * column / Columns, Plot.Y + Plot.Height * row / Rows, Plot.Width / Columns, Plot.Height / Rows);
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        Plot = Rect.Empty;
        var top = DrawTitle(context, size);
        if (_days.Length == 0)
        {
            DrawNothing(context, size, top);
            return;
        }
        var line = Text("0", SmallSize, SecondaryBrush).Height;
        context.DrawText(Text(Description, SmallSize, SecondaryBrush, maxWidth: size.Width), new Point(0, top));
        top += 2 * line + 10; // and the months
        var isDays = View == EnergyCalendarView.Days;
        double[] hours = isDays ? [] : [.. Enumerable.Range(0, Length).SelectMany(d => Use!.HoursOf(First.AddDays(d)))];
        var numbers = isDays ? ToCompare.Select(d => d.Energy) : hours.Where(double.IsFinite);
        Axis = (double.IsFinite(Minimum) ? Minimum : numbers.Min(), double.IsFinite(Maximum) ? Maximum : numbers.Max());

        var names = isDays ? Enumerable.Range(0, 7).Select(r => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)(((int)WeekStart + r) % 7))).ToArray()
            : [.. Enumerable.Range(0, 24).Select(h => new DateTime(2000, 1, 1, h, 0, 0).ToString("t", CultureInfo.CurrentCulture))];
        var rows = names.Select(n => Text(n, SmallSize, SecondaryBrush)).ToArray();
        var left = rows.Max(r => r.Width) + 8;
        double width = size.Width - left - StripWidth, height = size.Height - top;
        if (width < 40 || height < 20) return;
        // Fields that are much higher than wide do not look like days.
        if (isDays) height = Math.Min(height, width / Columns * 7 * 1.6);
        Plot = new Rect(left, top, width, height);

        if (isDays) DrawDays(context); else DrawHours(context, hours);

        var every = isDays ? Math.Max((int)Math.Ceiling(line / (Plot.Height / 7)), 1) : new[] { 1, 2, 3, 6, 12, 24 }.First(n => n == 24 || Plot.Height / 24 * n >= line + 2);
        for (var r = 0; r < Rows; r += every)
        {
            var y = Plot.Y + Plot.Height * r / Rows;
            context.DrawText(rows[r], new Point(left - 8 - rows[r].Width, isDays ? y + (Plot.Height / 7 - line) / 2 : Math.Min(y, Plot.Bottom - line)));
        }
        var right = double.NegativeInfinity;
        for (var month = 1; month <= 12; month++)
        {
            var text = Text(CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month), SmallSize, SecondaryBrush);
            // Above the first whole week of the month.
            var x = FieldOf(isDays ? new DateOnly(_year, month, 7) : new DateOnly(_year, month, 1)).X;
            if (x < right + 4) continue;
            context.DrawText(text, new Point(x, Plot.Y - line - 3));
            right = x + text.Width;
        }
        DrawStrip(context, Colors);

        if (SelectedDay is { } chosen && chosen.Year == _year)
        {
            var field = FieldOf(chosen);
            Frame(context, isDays ? field : new Rect(field.X - 1, Plot.Y, field.Width + 2, Plot.Height));
        }
        if (_pointer is not { } at) return;
        Frame(context, FieldOf(at.Day, at.Hour));
        var known = Use?[at.Day];
        var tip = new List<(Brush?, string, string)>();
        if (!isDays) tip.Add((null, names[at.Hour], ValueText(hours[(at.Day.DayOfYear - 1) * 24 + at.Hour])));
        tip.Add((null, UiTexts.Get("Day"), known is { } d ? ValueText(d.Energy) : UiTexts.Get("No data")));
        if (known is { IsComplete: false } part) tip.Add((null, "", UiTexts.Fill($"Only {part.Covered.TotalHours.ToString("0.#", CultureInfo.CurrentCulture)} hours of it are known")));
        if (known is { IsEstimated: true }) tip.Add((null, "", UiTexts.Get("Spread evenly over a time without readings")));
        DrawTip(context, new Point(FieldOf(at.Day, at.Hour).Right - 6, Plot.Y), at.Day.ToString("D", CultureInfo.CurrentCulture), tip);
    }

    private void Frame(DrawingContext context, Rect field)
    {
        context.DrawRectangle(null, new Pen(Background, 4), field);
        context.DrawRectangle(null, new Pen(Foreground, 2), field);
    }

    private void DrawDays(DrawingContext context)
    {
        var border = new Pen(LineBrush, 1);
        for (var i = 0; i < Length; i++)
        {
            var day = First.AddDays(i);
            var field = Rect.Inflate(FieldOf(day), -0.75, -0.75);
            var known = Use![day];
            if (known is not { IsComplete: true })
            {
                // Crossed out, as white and black are both colors of a value.
                var box = Rect.Inflate(field, -0.5, -0.5);
                context.DrawRectangle(null, border, box);
                context.DrawLine(border, box.BottomLeft, box.TopRight);
            }
            if (known is not { } some) continue;
            // Only as much of the field as is known of the day.
            if (!some.IsComplete) field.Height *= Math.Clamp(some.Covered / TimeSpan.FromDays(1), 0, 1);
            context.DrawRectangle(new SolidColorBrush(ColorOf(Colors, some.Energy)), null, field);
            // The ends of the scale can be the color of the card behind it.
            if (some.IsComplete) context.DrawRectangle(null, border, Rect.Inflate(field, -0.5, -0.5));
        }
        // Steps between the months.
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            for (var month = 2; month <= 12; month++)
            {
                var field = FieldOf(new DateOnly(_year, month, 1));
                g.BeginFigure(new Point(field.X, Plot.Bottom), false, false);
                g.LineTo(field.TopLeft, true, true);
                if (field.Y <= Plot.Y + 0.5) continue;
                g.LineTo(field.TopRight, true, true);
                g.LineTo(new Point(field.Right, Plot.Y), true, true);
            }
        }
        context.DrawGeometry(null, new Pen(SecondaryBrush, 1.5), geometry);
    }

    private void DrawHours(DrawingContext context, double[] hours)
    {
        var pixels = new int[Length * 24];
        for (var d = 0; d < Length; d++)
            for (var h = 0; h < 24; h++)
                if (double.IsFinite(hours[d * 24 + h]) && ColorOf(Colors, hours[d * 24 + h]) is var c) pixels[h * Length + d] = 255 << 24 | c.R << 16 | c.G << 8 | c.B;
        var picture = BitmapSource.Create(Length, 24, 96, 96, PixelFormats.Pbgra32, null, pixels, Length * 4);
        picture.Freeze();
        var lines = new DrawingBrush(new GeometryDrawing(null, new Pen(LineBrush, 1), new LineGeometry(new Point(0, 8), new Point(8, 0)))) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 8, 8), ViewboxUnits = BrushMappingMode.Absolute };
        context.DrawRectangle(lines, null, Plot); // shows where nothing is known
        context.DrawImage(picture, Plot);
        context.DrawRectangle(null, new Pen(LineBrush, 1), Plot);
    }

    private protected override void PointAt(Point at)
    {
        if (!Plot.Contains(at)) { SetPointer(null); return; }
        int column = Math.Min((int)((at.X - Plot.X) / Plot.Width * Columns), Columns - 1), row = Math.Min((int)((at.Y - Plot.Y) / Plot.Height * Rows), Rows - 1);
        var day = View == EnergyCalendarView.Days ? column * 7 + row - RowOf(First) : column;
        SetPointer(day >= 0 && day < Length ? (First.AddDays(day), View == EnergyCalendarView.Days ? 0 : row) : null);
    }

    private protected override void MovePointer(int steps) => Move(View == EnergyCalendarView.Days ? steps * 7 : steps, 0);
    private protected override void ClearPointer() => SetPointer(null);

    private void Move(int days, int hours)
    {
        if (_days.Length == 0) return;
        if (_pointer is not { } p)
        {
            SetPointer((SelectedDay is { } chosen && chosen.Year == _year ? chosen : _days.Max(d => d.Date), 0));
            return;
        }
        var day = p.Day.DayOfYear - 1 + days;
        SetPointer((day >= 0 && day < Length ? First.AddDays(day) : p.Day, Math.Clamp(p.Hour + hours, 0, 23)));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        PointAt(e.GetPosition(this));
        if (_pointer is not { } p) return;
        Focus();
        SetCurrentValue(SelectedDayProperty, p.Day);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down)
        {
            var step = e.Key == Key.Up ? -1 : 1;
            if (View == EnergyCalendarView.Days) Move(step, 0); else Move(0, step);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _pointer is { } p)
        {
            SetCurrentValue(SelectedDayProperty, p.Day);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private void SetPointer((DateOnly, int)? place)
    {
        if (_pointer == place) return;
        _pointer = place;
        InvalidateVisual();
    }
}
