using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.Reports;

namespace UILibrary.Gallery.Pages;

public partial class CommissioningPage : UserControl
{
    public CommissioningPage()
    {
        InitializeComponent();
        MakeLoops();
        MakeTrips();
        MakeStart();
    }

    private void MakeLoops()
    {
        LoopTest pressure = new(IoKind.AnalogInput, "PT-101", SignalScale.FourToTwenty(-1, 12, "bar")) { Detail = "Suction pressure, -A1 AI1", Reading = 8.76, Note = "Transmitter replaced before the test" };
        LoopTest room = new(IoKind.AnalogInput, "TT-102", SignalScale.Platinum(1000, -50, 50)) { Detail = "Cold store, -A1 AI2", Tolerance = 1 };
        LoopTest valve = new(IoKind.AnalogOutput, "CV-103", SignalScale.Linear("V", 0, 10), [0, 50, 100, 50, 0]) { Detail = "Expansion valve, -A1 AO1" };
        LoopTest door = new(IoKind.DigitalInput, "ZS-104") { Detail = "Door switch, -A1 DI4" };
        foreach (var (point, error) in pressure.Points.Zip([0.01, -0.02, 0.12])) point.Measured = point.Expected + error;
        foreach (var point in room.Points) point.Measured = Math.Round(point.Expected + 0.3, 1);
        room.Finish("A. Miller", new DateTime(2026, 3, 12, 9, 40, 0));
        Loops.ItemsSource = new[] { pressure, room, valve, door };
        Loops.SelectedIndex = 0;
        Record.Click += (_, _) => new UiPrintPreview(LoopRecords.CreateReport(Loops.Items.Cast<LoopTest>(), "Loop check, cold store 2").CreateDocument()) { Owner = Window.GetWindow(this) }.Show();

        Converter.Scale = SignalScale.FourToTwenty(-1, 12, "bar");
        Converter.Signal = 12;
        Sensor.Scale = Sensor.Scales[5];
        Sensor.Signal = 138.5055;
    }

    private void MakeTrips()
    {
        var matrix = new CauseEffectMatrix();
        CauseEffectItem high = matrix.AddCause("High pressure", "-B1"), low = matrix.AddCause("Low pressure", "-B2"), oil = matrix.AddCause("No oil pressure", "-B3"),
            motor = matrix.AddCause("Motor too hot", "-F1"), leak = matrix.AddCause("Refrigerant leak", "-B4"), stop = matrix.AddCause("Emergency stop", "-S1");
        CauseEffectItem one = matrix.AddEffect("Compressor stopped", "-M1"), valve = matrix.AddEffect("Liquid line closed", "-Y1"), fans = matrix.AddEffect("Fans at full speed", "-M2"),
            horn = matrix.AddEffect("Horn", "-P1"), vent = matrix.AddEffect("Ventilation on", "-M3");
        foreach (var cause in new[] { high, low, oil, motor, leak, stop })
        {
            matrix.Link(cause, one, "S", cause == oil ? TimeSpan.FromSeconds(20) : cause == low ? TimeSpan.FromSeconds(5) : default);
            if (cause != stop) matrix.Link(cause, horn, "A");
        }
        matrix.Link(high, fans);
        foreach (var cause in new[] { leak, stop }) matrix.Link(cause, valve, "C");
        matrix.Link(leak, vent);
        foreach (var cause in new[] { high, low, oil, motor }) matrix[cause, one]!.SetResult(TestResult.Passed, "A. Miller");
        matrix[low, horn]!.SetResult(TestResult.Failed, "A. Miller");
        matrix.Grace = TimeSpan.FromSeconds(1);
        foreach (var item in matrix.Causes.Concat(matrix.Effects)) item.IsActive = false;
        Trips.Matrix = matrix;

        foreach (var cause in matrix.Causes)
        {
            var box = new CheckBox { Content = cause.Title, Margin = new Thickness(0, 4, 0, 4), IsChecked = cause == leak };
            box.Click += (_, _) => { cause.IsActive = box.IsChecked; Work(); };
            cause.IsActive = box.IsChecked;
            Switches.Children.Add(box);
        }
        Stuck.Click += (_, _) => Work();
        Work();

        // A made-up controller that does what the table says, a moment later.
        async void Work()
        {
            await Task.Delay(300);
            foreach (var effect in matrix.Effects)
                effect.IsActive = matrix.Links.Any(l => l.Effect == effect && l.Cause.IsActive == true) && !(effect == valve && Stuck.IsChecked == true);
        }
    }

    // The contactors of a star-delta starter, with contacts that bounce.
    private void MakeStart()
    {
        LogicChannel button = new("-S2 Start"), main = new("-K1 Main"), star = new("-K3 Star"), delta = new("-K2 Delta"), back = new("Running"), trip = new("-F1 Trip");
        var recording = new LogicRecording([button, main, star, delta, back, trip]);
        var changes = new List<(double Time, LogicChannel Channel, bool? IsOn)> { (0, button, false), (0, main, false), (0, star, false), (0, delta, false), (0, back, false), (0, trip, null), (0.4, trip, false) };
        Pulse(button, 2, 2.35);
        Pulse(star, 2.03, 5.03);
        Pulse(main, 2.07, 9.4);
        Pulse(delta, 5.09, 9.4);
        Pulse(back, 5.2, 9.45);
        Pulse(trip, 9.36, 12);
        foreach (var (time, channel, isOn) in changes.OrderBy(c => c.Time)) recording.Add(channel, time, isOn);
        recording.Advance(12);
        Analyzer.TriggerChannel = button;
        Analyzer.Recording = recording;
        Analyzer.SelectedChannel = delta;
        Analyzer.Seconds = 10;
        Analyzer.CursorA = 3.03;
        Analyzer.CursorB = 3.09;

        void Pulse(LogicChannel channel, double from, double to)
        {
            foreach (var (time, isOn) in new[] { (from, true), (from + 0.002, false), (from + 0.004, true), (to, false) }) changes.Add((time, channel, isOn));
        }
    }
}
