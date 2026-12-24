using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class OperatorPage : UserControl
{
    private static readonly string[] FanStates = ["On", "Off", "On"];

    private readonly StateTrack _compressor = new("Compressor"), _fan = new("Fan"), _defrost = new("Defrost"), _light = new("Light");
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private double _room = -15, _sum = 45;
    private bool _runs;
    private int _heard = 2;

    public OperatorPage()
    {
        InitializeComponent();
        foreach (var name in new[] { "Hand", "Off", "Auto" }) Fan.Positions.Add(name);
        foreach (var track in new[] { _compressor, _fan, _defrost, _light }) Timeline.Tracks.Add(track);
        Fan.ConfirmedPosition = 2;
        Light.IsConfirmed = false;
        MakeHistory();
        // The machine hears each request a second later.
        Start.StateChanged += (_, _) => { if (Start.State == RequestState.Waiting) Later(() => _runs = true); };
        Stop.StateChanged += (_, _) => { if (Stop.State == RequestState.Waiting) Later(() => _runs = false); };
        Light.StateChanged += (_, _) => { if (Light.State == RequestState.Waiting) Later(() => Light.IsConfirmed = Light.IsOn); };
        Fan.StateChanged += (_, _) => { if (Fan.State == RequestState.Waiting) Later(() => Fan.ConfirmedPosition = _heard = Fan.Position); };
        _timer.Tick += (_, _) => Step();
        IsVisibleChanged += (_, _) => _timer.IsEnabled = IsVisible;
        Step();
    }

    private void Later(Action answer)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => { timer.Stop(); if (Stuck.IsChecked != true) answer(); };
        timer.Start();
    }

    // The room, and a simple controller for its valve.
    private void Step()
    {
        var output = Loop.Output;
        if (Loop.Mode == ControllerMode.Auto)
        {
            var off = _room - Loop.Setpoint;
            _sum = Math.Clamp(_sum + off * 0.4, 0, 100);
            Loop.Output = output = Math.Round(Math.Clamp(_sum + off * 8, 0, 100), 1);
        }
        _room += (12 - _room - output * 0.62) * 0.01;
        Loop.Measured = _room;
        Pressure.Value = 3.2 + Math.Sin(DateTime.Now.TimeOfDay.TotalSeconds / 9) * 0.5;
        (Start.IsConfirmed, Stop.IsConfirmed) = (_runs, !_runs);
        var now = DateTime.Now;
        _compressor.Add(now, _runs ? "On" : "Off");
        _fan.Add(now, FanStates[_heard]);
        _defrost.Add(now, "Off");
        _light.Add(now, Light.IsConfirmed == true ? "On" : "Off");
    }

    private void MakeHistory()
    {
        var from = DateTime.Now.AddHours(-1);
        void Add(StateTrack track, params (double Minute, string? State)[] changes) { foreach (var (minute, state) in changes) track.Add(from.AddMinutes(minute), state); }
        Add(_compressor, (0, "On"), (9, "Off"), (14, "On"), (25, "Off"), (31, "On"), (38, "Fault"), (43, "Off"), (45, "On"), (56, "Off"));
        Add(_fan, (0, "On"), (25, "Off"), (31, "On"));
        Add(_defrost, (0, "Off"), (25, "On"), (31, "Off"));
        Add(_light, (0, "Off"), (3, "On"), (4.5, "Off"), (19, null), (22, "Off"), (40, "On"), (47, "Off"));
    }
}
