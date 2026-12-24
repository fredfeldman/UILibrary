using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using UILibrary.Data;
using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;

namespace UILibrary.Wpf.Tests;

public class LiveTests
{
    /// <summary>Values that a test sets. NaN is a point that cannot be read.</summary>
    private sealed class Manual() : PointConnection("m")
    {
        public Dictionary<string, double> Values { get; } = [];
        public override object ParseAddress(string address) => address;
        public override Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation) =>
            Task.FromResult<IReadOnlyList<PointReading>>([.. addresses.Select(a => Values.TryGetValue((string)a, out var v) && !double.IsNaN(v) ? new PointReading(v) : PointReading.Failed("Wire is off"))]);
    }

    private static PointSource Make(Manual manual, params PointDefinition[] points)
    {
        var source = new PointSource(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        source.AddConnection(manual);
        foreach (var point in points) source.AddPoint(point);
        return source;
    }

    // Two rounds, as the first may have begun before the test changed a value.
    private static void Round(PointSource source, int count = 2)
    {
        var frame = new DispatcherFrame();
        void Count(object? sender, PointsUpdatedEventArgs e) { if (--count <= 0) frame.Continue = false; }
        source.Updated += Count;
        var limit = new DispatcherTimer(TimeSpan.FromSeconds(10), DispatcherPriority.Normal, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        limit.Stop();
        source.Updated -= Count;
        Assert.True(count <= 0, "No round of reading ended within 10 seconds.");
        Wpf.Settle();
    }

    private static void Stop(PointSource source)
    {
        var stop = source.StopAsync();
        while (!stop.IsCompleted) Wpf.Settle();
    }

    [Fact]
    public void Components_show_a_point_by_name() => Wpf.Run(window =>
    {
        var manual = new Manual { PollInterval = TimeSpan.FromMilliseconds(10), Values = { ["p"] = 4.25, ["r"] = 1 } };
        var source = Make(manual, new("Suction", "m", "p") { Unit = "bar", Format = "0.0" }, new("Running", "m", "r"));
        var page = (StackPanel)XamlReader.Parse("""
            <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:ui="urn:uilibrary:wpf">
              <ui:UiRadialGauge ui:Live.Point="Suction" Maximum="10" />
              <ui:UiReadout ui:Live.Point="Suction" Label="Own label" Unit="b" />
              <ui:UiLed ui:Live.Point="Running" OnText="Runs" />
              <TextBlock ui:Live.Point="Suction" />
              <ui:UiReadout ui:Live.Point="Later" />
            </StackPanel>
            """);
        window.Content = page;
        Wpf.Settle();
        var (gauge, readout, led, text, later) = ((UiRadialGauge)page.Children[0], (UiReadout)page.Children[1], (UiLed)page.Children[2], (TextBlock)page.Children[3], (UiReadout)page.Children[4]);
        Assert.Equal("No signal", led.Description);

        Live.SetSource(page, source);
        Assert.Equal("Not read yet", gauge.ToolTip);
        source.Start();
        Round(source);
        Assert.Equal((4.25, "Suction", "bar", "0.0"), (gauge.Value, gauge.Label, gauge.Unit, gauge.Format));
        Assert.Equal((4.25, "Own label", "b"), (readout.Value, readout.Label, readout.Unit));
        Assert.Equal(("Runs", "4.3 bar"), (led.Description, text.Text));
        Assert.Null(gauge.ToolTip);
        Assert.Equal(("No signal", "There is no point named \"Later\""), (later.Description, later.ToolTip));

        source.AddPoint(new("later", "m", "p"));
        manual.Values["r"] = double.NaN;
        Round(source);
        Assert.Equal(4.25, later.Value);
        Assert.Equal(("No signal", "Wire is off"), (led.Description, led.ToolTip));

        Live.SetPoint(gauge, null);
        Assert.Equal((double.NaN, null, null), (gauge.Value, gauge.Label, gauge.Unit));
        Live.SetSource(page, null);
        Assert.Equal((double.NaN, "Own label", "b"), (readout.Value, readout.Label, readout.Unit));
        Assert.Throws<InvalidOperationException>(() => Live.SetPoint(new Button(), "Suction"));
        Stop(source);
    });

    [Fact]
    public void Charts_and_alarms_follow_points() => Wpf.Run(window =>
    {
        var manual = new Manual { PollInterval = TimeSpan.FromMilliseconds(10), Values = { ["p"] = 30, ["c"] = 45 } };
        var source = Make(manual, new("P", "m", "p"), new("C", "m", "c"));
        var series = new TrendSeries("P");
        var bar = new BarItem("P");
        AlarmItem high = new("High"), lost = new("Signal lost");
        var envelope = new UiCompressorEnvelope();
        IDisposable[] all = [series.Follow(source, "P"), bar.Follow(source, "P"), high.Follow(source, "P", v => v > 25), lost.FollowSignal(source, "P"), envelope.Follow(source, "P", "C")];
        source.Start();
        Round(source, 4);
        Assert.True(series.Count >= 3);
        Assert.Equal((30, 30, true, false), (series[^1].Value, bar.Value, high.IsActive, lost.IsActive));
        Assert.Equal((30, 45), (envelope.Evaporating, envelope.Condensing));

        manual.Values["p"] = double.NaN;
        Round(source);
        Assert.Equal((double.NaN, true, true), (series[^1].Value, high.IsActive, lost.IsActive)); // the alarm stays: nobody knows

        manual.Values["p"] = 20;
        Round(source);
        Assert.Equal((false, false), (high.IsActive, lost.IsActive));

        foreach (var one in all) one.Dispose();
        var count = series.Count;
        manual.Values["p"] = 40;
        Round(source);
        Assert.Equal((count, 20, false), (series.Count, bar.Value, high.IsActive));
        Stop(source);
    });

    [Fact]
    public void A_drawing_shows_the_values_of_its_devices() => Wpf.Run(window =>
    {
        var manual = new Manual { PollInterval = TimeSpan.FromMilliseconds(10), Values = { ["p"] = 4 } };
        var source = Make(manual, new("P", "m", "p") { Unit = "bar", Device = "PT-1" }, new("T", "m", "t") { Device = "PT-1" });
        var diagram = new UiWiringDiagram { Library = DeviceLibrary.CreatePiping(), DeviceNote = _ => "Sheet 2" };
        window.Content = diagram;
        var device = diagram.Document.AddDevice(diagram.Library.Find("pipe-instrument-pt")!, new(0, 0), "PT-1");
        var before = diagram.DeviceNote;
        var showing = diagram.ShowPoints(source);
        source.Start();
        Round(source);
        Assert.Equal("Sheet 2  4 bar, No signal", diagram.DeviceNote!(device));
        Assert.Equal("Sheet 2", diagram.DeviceNote(device with { Tag = "PT-2" }));
        showing.Dispose();
        Assert.Same(before, diagram.DeviceNote);
        Stop(source);
    });
}
