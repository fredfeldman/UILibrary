using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UILibrary.Wpf.Instruments;

/// <summary>The sweeps of a receiver as lines of color, the newest at the top. Below a <see cref="UiSpectrum"/> of the same width the frequencies line up.</summary>
public class UiWaterfall : UiSpectrumBase
{
    public static readonly DependencyProperty ColorsProperty = DependencyProperty.Register(nameof(Colors), typeof(ColorScale), typeof(UiWaterfall), Meta(ColorScale.Heat));
    public static readonly DependencyProperty HistoryProperty = DependencyProperty.Register(nameof(History), typeof(int), typeof(UiWaterfall), Meta(2000), v => (int)v >= 1);

    private readonly List<SpectrumSweep> _rows = []; // the newest last
    private int[] _pixels = [];
    private WriteableBitmap? _picture;
    private (double, double, double, double, ColorScale) _pictureOf;
    private int _pending; // rows that the picture does not have yet

    // Its points are those of the screen, and smoothing would only blur them.
    public UiWaterfall() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);

    public ColorScale Colors { get => (ColorScale)GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }
    /// <summary>How many sweeps are kept, to draw them again after zooming or moving. Each takes one line of the screen and 4 bytes per level.</summary>
    public int History { get => (int)GetValue(HistoryProperty); set => SetValue(HistoryProperty, value); }

    internal int Rows => _rows.Count;
    /// <summary>How often the whole picture was drawn, and not just the new lines.</summary>
    internal int Redraws { get; private set; }

    protected override Size NaturalSize => new(640, 260);
    private protected override Rect Plot => new(ScaleWidth, 0, Math.Max(ActualWidth - ScaleWidth, 1), Math.Max(ActualHeight, 1));

    public void Clear()
    {
        Forget();
        InvalidateVisual();
    }

    private protected override void Forget()
    {
        _rows.Clear();
        _picture = null;
        _pending = 0;
    }

    private protected override void Take(SpectrumSweep sweep)
    {
        _rows.Add(sweep);
        _pending++;
        // Seldom, because it moves all others.
        if (_rows.Count > History + History / 4) _rows.RemoveRange(0, _rows.Count - History);
    }

    protected override void Draw(DrawingContext context, Size size)
    {
        var plot = Plot;
        if (plot.Width < 20 || plot.Height < 20) return;
        context.DrawRectangle(DisplayBrush, null, plot);
        if (Band is not { } band) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        UpdatePicture(band, (int)Math.Round(plot.Width * dpi.DpiScaleX), (int)Math.Round(plot.Height * dpi.DpiScaleY));
        context.DrawImage(_picture, plot);
        DrawTimes(context, plot, dpi.DpiScaleY);
        context.PushClip(new RectangleGeometry(plot));
        DrawTuning(context, plot, shade: 0.12, line: 0.5); // faint, because it lies on the signal
        context.Pop();
    }

    private void UpdatePicture(SpectrumBand band, int width, int height)
    {
        var of = (Low: band.Low, High: band.High, Minimum, Maximum, Colors);
        if (_picture is null || (_picture.PixelWidth, _picture.PixelHeight) != (width, height))
        {
            _picture = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
            _pixels = new int[width * height];
            _pending = height;
        }
        else if (of != _pictureOf) _pending = height;
        _pictureOf = of;
        if (_pending == 0) return;
        var table = ColorTable.Of(Colors);
        var fresh = Math.Min(_pending, height);
        if (fresh == height) Redraws++;
        else Array.Copy(_pixels, 0, _pixels, fresh * width, (height - fresh) * width);
        if (fresh < 64) for (var y = 0; y < fresh; y++) Row(y, new float[width]);
        else Parallel.For(0, fresh, () => new float[width], (y, _, levels) => { Row(y, levels); return levels; }, _ => { });
        _pending = 0;
        _picture.WritePixels(new Int32Rect(0, 0, width, height), _pixels, width * 4, 0);

        // It can run on other threads, so it takes nothing from the control.
        void Row(int y, float[] levels)
        {
            var row = _pixels.AsSpan(y * width, width);
            if (y >= _rows.Count) { row.Clear(); return; }
            _rows[^(y + 1)].Sample(of.Low, of.High, levels);
            var (from, times) = ((float)of.Minimum, of.Maximum > of.Minimum ? (float)(255 / (of.Maximum - of.Minimum)) : 0);
            for (var x = 0; x < width; x++) row[x] = float.IsNaN(levels[x]) ? 0 : table[(int)Math.Clamp((levels[x] - from) * times, 0, 255)];
        }
    }

    /// <summary>The lines whose age is a whole step, with their ages, such as 5, 10 and 15 seconds.</summary>
    internal IEnumerable<(int Row, TimeSpan Age)> Times(int height, int spacing)
    {
        var count = Math.Min(height, _rows.Count);
        if (count < 2) yield break;
        var newest = _rows[^1].Time;
        var whole = (newest - _rows[^count].Time).TotalSeconds;
        if (!(whole > 0)) yield break;
        var wanted = whole * spacing / count;
        var step = new double[] { 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600 }.FirstOrDefault(s => s >= wanted, Math.Ceiling(wanted / 3600) * 3600);
        var next = step;
        for (var row = 1; row < count; row++)
        {
            var age = (newest - _rows[^(row + 1)].Time).TotalSeconds;
            if (age < next) continue;
            yield return (row, TimeSpan.FromSeconds(next));
            next = (Math.Floor(age / step) + 1) * step;
        }
    }

    private void DrawTimes(DrawingContext context, Rect plot, double linesPerUnit)
    {
        if (_rows.Count == 0) return;
        Write(UiTexts.Get("Now"), 0);
        foreach (var (row, age) in Times((int)(plot.Height * linesPerUnit), (int)(50 * linesPerUnit)))
            Write(age.TotalMinutes < 1 ? $"{age.TotalSeconds:0} s" : age.TotalMinutes % 1 == 0 ? UiTexts.Fill($"{age.TotalMinutes:0} min") : $"{age.TotalSeconds:0} s", row / linesPerUnit);

        void Write(string words, double y)
        {
            var text = Text(words, SmallSize - 1, SecondaryBrush, maxWidth: ScaleWidth - 6);
            var top = y == 0 ? 0 : y - text.Height / 2;
            if (y == 0 || top > text.Height && top + text.Height <= plot.Height) context.DrawText(text, new Point(ScaleWidth - 6 - text.Width, top));
        }
    }
}
