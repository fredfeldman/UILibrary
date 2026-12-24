using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class ReceiverPage : UserControl
{
    private const double Low = 6_900_000, High = 7_400_000;

    private readonly SpectrumBand _band = new() { MinimumFrequency = 0, MaximumFrequency = 30_000_000, MaximumSpan = High - Low, Center = 7_150_000, Span = 300_000, Frequency = 7_200_000 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Random _random = new(7);
    private readonly float[] _levels = new float[8192];
    private DateTime _time = DateTime.Now.AddSeconds(-30);
    private int _step;

    public ReceiverPage()
    {
        InitializeComponent();
        Colors.ItemsSource = Enum.GetValues<ColorScale>();
        _band.SetFilter(-4500, 4500);
        DataContext = _band;
        _timer.Tick += (_, _) => { if (Live.IsChecked == true) Step(); };
        IsVisibleChanged += (_, _) =>
        {
            _timer.IsEnabled = IsVisible;
            while (IsVisible && _step < 600) Step(); // half a minute to begin with
        };
    }

    // Noise, a broadcast with its sidebands, a few carriers, Morse code and a signal that drifts.
    private void Step()
    {
        _step++;
        _time = _time.AddMilliseconds(50);
        var power = new double[_levels.Length];
        var width = (High - Low) / power.Length;
        for (var i = 0; i < power.Length; i++) power[i] = 1e-12 * -Math.Log(1 - _random.NextDouble());
        void Add(double frequency, double level, double wide)
        {
            var middle = (frequency - Low) / width;
            var reach = (int)Math.Ceiling(wide / width * 3) + 1;
            for (var i = Math.Max((int)middle - reach, 0); i <= Math.Min((int)middle + reach, power.Length - 1); i++)
                power[i] += Math.Pow(10, level / 10) * Math.Exp(-Math.Pow((i - middle) * width / wide, 2));
        }
        var fading = 6 * Math.Sin(_step / 70.0);
        Add(7_200_000, -52 + fading, 60);
        for (var n = 1; n <= 12; n++) foreach (var side in new[] { -1, 1 }) Add(7_200_000 + side * n * 340, -72 + fading - n * 1.6 + 7 * _random.NextDouble(), 90);
        for (var n = 0; n < 9; n++) if ((_step / 150 + n) % 2 == 0) Add(7_072_300 + n * 330, -88 + n % 4 * 5, 45);
        if (_step / 4 % 5 is 0 or 1 or 3) Add(7_028_000, -70, 40);
        Add(7_125_000 + 9000 * Math.Sin(_step / 240.0), -84, 60);
        Add(7_290_000, -95, 50);
        for (var i = 0; i < power.Length; i++) _levels[i] = (float)(10 * Math.Log10(power[i]));
        _band.Add(new SpectrumSweep(Low, High, _levels, _time));

        // What passes the filter.
        double sum = 0;
        for (var i = Math.Max((int)((_band.Frequency + _band.FilterLow - Low) / width), 0); i <= Math.Min((_band.Frequency + _band.FilterHigh - Low) / width, power.Length - 1); i++) sum += power[i];
        Meter.Value = sum > 0 ? 10 * Math.Log10(sum) : double.NaN;
    }

    private void OnMode(object sender, RoutedEventArgs e)
    {
        var edges = ((string)((ToggleButton)e.OriginalSource).Tag).Split(' ').Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        _band.SetFilter(edges[0], edges[1]);
        foreach (ToggleButton mode in Modes.Children) mode.IsChecked = mode == e.OriginalSource;
    }

    private void OnAverage(object sender, RoutedEventArgs e) => Spectrum.Averaging = Average.IsChecked == true ? 8 : 1;
    private void OnResetPeaks(object sender, RoutedEventArgs e) => Spectrum.ResetPeak();
}
