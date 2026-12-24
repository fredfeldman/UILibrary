using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class ScopePage : UserControl
{
    private const int Rate = 100_000;

    private readonly ScopeChannel _voltage = new("Voltage", Rate) { PerDivision = 200, Position = 1.5 }, _current = new("Current", Rate) { Unit = "A", PerDivision = 5, Position = -2 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Random _random = new(3);
    private double _amperes;

    public ScopePage()
    {
        InitializeComponent();
        Trigger.ItemsSource = Enum.GetValues<TriggerMode>();
        Slope.ItemsSource = Enum.GetValues<TriggerSlope>();
        Scope.Channels.Add(_voltage);
        Scope.Channels.Add(_current);
        Scope.TriggerChannel = _current;
        _timer.Tick += (_, _) => Step(Rate / 25);
        IsVisibleChanged += (_, _) =>
        {
            _timer.IsEnabled = IsVisible;
            if (IsVisible && _voltage.Count == 0) Step(Rate / 5);
        };
    }

    // Pulses at 2 kHz, wider and narrower with a sine of 50 Hz, and the current that a motor makes of them.
    private void Step(int count)
    {
        float[] volts = new float[count], amperes = new float[count];
        for (var i = 0; i < count; i++)
        {
            var time = (_voltage.Count + i) / (double)Rate;
            var wanted = 0.85 * Math.Sin(2 * Math.PI * 50 * time);
            var carrier = Math.Abs(time * 2000 % 1 * 4 - 2) - 1;
            var volt = wanted > 0 ? wanted > (carrier + 1) / 2 ? 325 : 0 : -wanted > (carrier + 1) / 2 ? -325 : 0;
            _amperes += (volt - _amperes * 18) / 0.035 / Rate;
            volts[i] = (float)(volt + 4 * (_random.NextDouble() - 0.5));
            amperes[i] = (float)(_amperes + 0.15 * (_random.NextDouble() - 0.5));
        }
        _voltage.Add(volts);
        _current.Add(amperes);
    }

    private void OnTime(object sender, RoutedEventArgs e)
    {
        double[] times = [0.0001, 0.0002, 0.0005, 0.001, 0.002, 0.005, 0.01, 0.02, 0.05];
        var at = Array.FindIndex(times, t => t >= Scope.TimePerDivision - 1e-9);
        Scope.TimePerDivision = times[Math.Clamp((at < 0 ? times.Length - 1 : at) + int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture), 0, times.Length - 1)];
    }
}
