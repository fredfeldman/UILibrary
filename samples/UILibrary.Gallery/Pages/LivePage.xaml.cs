using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using UILibrary.Data;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;

namespace UILibrary.Gallery.Pages;

public partial class LivePage : UserControl
{
    private readonly PointSource _demo;

    public LivePage()
    {
        InitializeComponent();
        Diagram.Library = DemoDevices.CreatePiping();
        // The high-pressure side of the piping sample, large enough to read.
        var circuit = PipingPage.SampleCircuit(Diagram.Library);
        circuit.Delete(circuit.Devices.Where(d => d.Position.Y > 330).Select(d => d.Id));
        (circuit.Sheet, circuit.Legend) = (null, null);
        circuit.ClearHistory();
        Diagram.Document = circuit;
        using (var file = new StreamReader(Application.GetResourceStream(new Uri("Assets/demo-points.json", UriKind.Relative)).Stream))
            _demo = PointFile.Parse(file.ReadToEnd()).CreateSource();

        // The components in the XAML need only Live.Source. What is no element follows in code.
        Diagram.ShowPoints(_demo);
        foreach (var name in new[] { "Suction pressure", "Discharge pressure" })
        {
            var series = new TrendSeries(name);
            Trend.Series.Add(series);
            series.Follow(_demo, name);
        }
        var cooler = new StateTrack("Cooler");
        States.States.Add(new TimelineState { Name = "Cooling", Tone = UILibrary.Wpf.Controls.Tone.Success });
        States.States.Add(new TimelineState { Name = "Defrost", Tone = UILibrary.Wpf.Controls.Tone.Warning });
        States.Tracks.Add(cooler);
        cooler.Follow(_demo, "Cooler");
        Trend.TimeView = States.TimeView = new ChartTimeView();
        AlarmItem high = new("High discharge pressure") { Limit = 25, Deadband = 1 }, door = new("Door open", AlarmSeverity.Warning), lost = new("Rack controller lost");
        high.Follow(_demo, "Discharge pressure");
        door.Follow(_demo, "Door open", v => v != 0);
        lost.FollowSignal(_demo, "Suction pressure");
        foreach (var alarm in new[] { high, door, lost }) Alarms.Alarms.Add(alarm);

        Source = _demo;
        Show(_demo, "Simulated values. The demo reads no equipment.");
        IsVisibleChanged += async (_, _) => { if (IsVisible) Source.Start(); else await Source.StopAsync(); };
    }

    internal PointSource Source { get; private set; }

    private async void Show(PointSource source, string intro)
    {
        var old = Source;
        Source = source;
        Intro.Text = intro;
        Components.Visibility = source == _demo ? Visibility.Visible : Visibility.Collapsed;
        Demo.Visibility = source == _demo ? Visibility.Collapsed : Visibility.Visible;
        Live.SetSource(Components, _demo);
        Connections.ItemsSource = source.Connections;
        Points.ItemsSource = source.Points;
        if (old != source) await old.StopAsync();
        if (IsVisible && Source == source) source.Start();
    }

    private void OnDemo(object sender, RoutedEventArgs e) => Show(_demo, "Simulated values. The demo reads no equipment.");

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Point files (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        try { Show(PointFile.Load(dialog.FileName).CreateSource(), $"{Path.GetFileName(dialog.FileName)}. This page only reads."); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            MessageBox.Show(error.Message, "Open point file", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
