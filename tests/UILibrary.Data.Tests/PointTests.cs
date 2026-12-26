using System.Text.Json;
using UILibrary.Data.Bacnet;
using UILibrary.Data.Modbus;

namespace UILibrary.Data.Tests;

public class PointTests
{
    /// <summary>A protocol of an app's own.</summary>
    private sealed class Own(Func<IReadOnlyList<object>, IReadOnlyList<PointReading>> read) : PointConnection("own")
    {
        public int Closed;
        public override object ParseAddress(string address) => address;
        public override Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation) => Task.FromResult(read(addresses));
        public override void Close() => Closed++;
    }

    [Fact]
    public async Task Modbus_and_BACnet_come_from_one_source()
    {
        using var line = new FakeModbus();
        line.Set(1, 0, 425);
        using var device = new FakeBacnet(r => r[3] == 14 ? [0x30, r[2], 14, .. Convert.FromHexString("0C000000011E29554E4441AC00004F1F")] : null);
        await using var source = new PointSource();
        source.AddConnection(line.Settings.CreateConnection());
        source.AddConnection(new BacnetIpSettings("bms") { Host = device.Host, PollSeconds = 0.05 }.CreateConnection());
        var pressure = source.AddPoint(new("Suction", "line", "holding 0") { Scale = 0.1, Offset = -1, Unit = "bar", Format = "0.0" });
        var room = source.AddPoint(new("Room", "BMS", "ai 1") { Unit = "°C" });
        Assert.Equal(("No signal", "Not read yet", false), (pressure.ValueText, pressure.Error, pressure.IsOn));
        source.Start();
        await Wait.Until(() => pressure.HasSignal && room.HasSignal);
        Assert.Equal(41.5, pressure.Value, 6);
        Assert.Equal(21.5, source["room"].Value);
        Assert.Null(pressure.Error);
        Assert.All(source.Connections, c => Assert.True(c.IsConnected));

        await source.StopAsync();
        Assert.False(pressure.HasSignal);
        Assert.NotNull(pressure.Time);
        source.Start();
        await Wait.Until(() => pressure.HasSignal);
    }

    [Fact]
    public async Task A_lost_connection_takes_the_values_away_and_comes_back()
    {
        var fail = false;
        await using var source = new PointSource();
        var own = new Own(a => fail ? throw new IOException("Cable is out") : [.. a.Select(_ => new PointReading(1))]) { PollInterval = TimeSpan.FromMilliseconds(20) };
        var status = source.AddConnection(own);
        var point = source.AddPoint(new("A", "own", "x"));
        source.Start();
        await Wait.Until(() => point.IsOn && status.IsConnected);
        fail = true;
        await Wait.Until(() => !point.HasSignal);
        Assert.Equal(("Cable is out", "Cable is out", false), (point.Error, status.Error, status.IsConnected));
        fail = false;
        await Wait.Until(() => point.IsOn && status.IsConnected);
        await source.StopAsync();
        Assert.Equal(1, own.Closed);
        Assert.Equal("Stopped", status.StateText);
    }

    [Fact]
    public async Task A_faulty_connection_never_leaves_old_values()
    {
        var good = true;
        await using var source = new PointSource();
        source.AddConnection(new Own(a => good ? [new(5)] : []) { PollInterval = TimeSpan.FromMilliseconds(20) });
        var point = source.AddPoint(new("A", "own", "x"));
        source.Start();
        await Wait.Until(() => point.HasSignal);
        good = false;
        await Wait.Until(() => !point.HasSignal);
    }

    [Fact]
    public async Task What_is_no_number_is_no_signal()
    {
        await using var source = new PointSource();
        source.AddConnection(new Own(a => [new(double.NaN), new(double.PositiveInfinity)]) { PollInterval = TimeSpan.FromMilliseconds(20) });
        var points = new[] { source.AddPoint(new("A", "own", "x")), source.AddPoint(new("B", "own", "y")) };
        source.Start();
        await Wait.Until(() => points.All(p => p.Error == "The device sends no number"));
        Assert.All(points, p => Assert.False(p.HasSignal));
    }

    [Fact]
    public async Task Writes_only_what_is_writable_and_undoes_the_scale()
    {
        using var line = new FakeModbus();
        line.Set(1, 0, 0, 0);
        await using var source = new PointSource();
        source.AddConnection(line.Settings.CreateConnection());
        var fixedPoint = source.AddPoint(new("Fixed", "line", "holding 0"));
        var setpoint = source.AddPoint(new("Setpoint", "line", "holding 1") { Scale = 0.1, Offset = 2, Writable = true });
        await Assert.ThrowsAsync<InvalidOperationException>(() => source.WriteAsync(fixedPoint, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => source.WriteAsync(setpoint, double.NaN));
        Assert.Empty(line.Requests);
        source.Start();
        await source.WriteAsync(setpoint, 7.5);
        Assert.Equal(55, line.Registers[(1, 1)]);
        await Wait.Until(() => Math.Abs(setpoint.Value - 7.5) < 1e-9);
    }

    [Fact]
    public async Task Updates_come_every_round_and_points_can_be_added_while_it_runs()
    {
        await using var source = new PointSource();
        source.AddConnection(new SimulatedConnection("sim") { PollInterval = TimeSpan.FromMilliseconds(20) });
        source.AddPoint(new PointDefinition("A", "sim", "value 5"));
        var rounds = 0;
        source.Updated += (_, e) => { if (e.Points.Count == 2) rounds++; };
        source.Start();
        var b = source.AddPoint(new PointDefinition("B", "sim", "sine 20 80 60"));
        await Wait.Until(() => rounds >= 3);
        Assert.InRange(b.Value, 20, 80);
        Assert.Equal(5, source["A"].Value);
    }

    private static PointDefinition Seldom(string name, string address) => new(name, "own", address) { PollSeconds = 3600 };

    [Fact]
    public async Task A_point_can_be_read_less_or_more_often_than_its_connection()
    {
        var reads = new System.Collections.Concurrent.ConcurrentQueue<string>();
        await using var source = new PointSource();
        source.AddConnection(new Own(a => { foreach (var x in a) reads.Enqueue((string)x); return [.. a.Select(_ => new PointReading(1))]; }) { PollInterval = TimeSpan.FromSeconds(0.4) });
        source.AddPoint(new("Fast", "own", "fast") { PollSeconds = 0.05 });
        source.AddPoint(new("Normal", "own", "normal"));
        var seldom = source.AddPoint(Seldom("Seldom", "seldom"));
        source.Start();
        await Wait.Until(() => reads.Count(r => r == "normal") >= 3);
        Assert.Equal(1, reads.Count(r => r == "seldom"));
        Assert.True(seldom.HasSignal);
        Assert.True(reads.Count(r => r == "fast") > reads.Count(r => r == "normal"));
    }

    [Fact]
    public async Task A_seldom_read_point_loses_its_signal_with_the_others_and_gets_it_back()
    {
        string[] away = [];
        await using var source = new PointSource();
        source.AddConnection(new Own(a => a.All(x => away.Contains(x)) ? throw new IOException("Away") : [.. a.Select(x => away.Contains(x) ? PointReading.Failed("Away") : new(1))])
            { PollInterval = TimeSpan.FromMilliseconds(20) });
        var often = source.AddPoint(new("Often", "own", "a"));
        var seldom = source.AddPoint(Seldom("Seldom", "b"));
        var other = source.AddPoint(Seldom("Other", "c"));
        source.Start();
        await Wait.Until(() => often.HasSignal && seldom.HasSignal && other.HasSignal);

        away = ["a", "b"]; // one device of two
        await Wait.Until(() => !often.HasSignal && !seldom.HasSignal);
        var lost = false;
        other.PropertyChanged += (_, _) => lost |= !other.HasSignal;
        await Task.Delay(200);
        Assert.False(lost);
        Assert.True(source.Connections[0].IsConnected);

        away = [];
        await Wait.Until(() => often.HasSignal && seldom.HasSignal);
        away = ["a", "b", "c"];
        await Wait.Until(() => !often.HasSignal && !seldom.HasSignal && !other.HasSignal && !source.Connections[0].IsConnected);
        away = [];
        await Wait.Until(() => often.HasSignal && seldom.HasSignal && other.HasSignal);
    }

    [Fact]
    public async Task A_silent_unit_does_not_take_the_line_along_when_only_its_points_are_read()
    {
        using var line = new FakeModbus();
        line.SilentUnits.Add(9);
        line.Set(1, 0, 5);
        await using var source = new PointSource();
        source.AddConnection(line.Settings.CreateConnection());
        var good = source.AddPoint(new("Good", "line", "holding 0") { PollSeconds = 3600 });
        var silent = source.AddPoint(new("Silent", "line", "unit 9 holding 0"));
        source.Start();
        await Wait.Until(() => good.HasSignal && silent.Error is not null and not "Not read yet");
        var lost = false;
        good.PropertyChanged += (_, _) => lost |= !good.HasSignal;
        await Task.Delay(3500); // long enough to ask the silent unit again
        Assert.False(lost);
        Assert.True(source.Connections[0].IsConnected);
    }

    [Fact]
    public async Task A_written_value_shows_soon_also_when_the_point_is_seldom_read()
    {
        await using var source = new PointSource();
        source.AddConnection(new SimulatedConnection("sim") { PollInterval = TimeSpan.FromMilliseconds(20) });
        var setpoint = source.AddPoint(new("Setpoint", "sim", "value 5") { PollSeconds = 3600, Writable = true });
        source.Start();
        await Wait.Until(() => setpoint.Value == 5);
        await source.WriteAsync(setpoint, 8);
        await Wait.Until(() => setpoint.Value == 8);
    }

    [Fact]
    public void Says_what_is_wrong_with_a_point()
    {
        var source = new PointSource();
        source.AddConnection(new SimulatedConnection("sim"));
        source.AddPoint(new PointDefinition("A", "sim", "value 5"));
        Assert.Contains("already", Assert.Throws<ArgumentException>(() => source.AddPoint(new PointDefinition("a", "sim", "value 5"))).Message);
        Assert.Contains("no connection", Assert.Throws<ArgumentException>(() => source.AddPoint(new PointDefinition("B", "other", "value 5"))).Message);
        Assert.Contains("\"C\"", Assert.Throws<ArgumentException>(() => source.AddPoint(new PointDefinition("C", "sim", "wave"))).Message);
        foreach (var seconds in new[] { 0, -1, 100000, double.NaN })
            Assert.Contains("pollSeconds", Assert.Throws<ArgumentException>(() => source.AddPoint(new PointDefinition("D", "sim", "value 5") { PollSeconds = seconds })).Message);
        Assert.Throws<ArgumentException>(() => source.AddConnection(new SimulatedConnection("SIM")));
        Assert.Throws<KeyNotFoundException>(() => source["B"]);
    }

    private const string Json = """
        {
          // Comments are allowed.
          "connections": [
            { "name": "rack", "kind": "modbus-tcp", "host": "192.168.1.20", "unit": 2, "pollSeconds": 0.5 },
            { "kind": "modbus-rtu", "name": "drives", "port": "COM3", "baud": 9600, "parity": "None" },
            { "kind": "bacnet-ip", "name": "bms", "host": "192.168.1.30", "devices": { "1001": "192.168.1.31" }, "writePriority": 12 },
            { "kind": "simulated", "name": "demo" },
          ],
          "points": [
            { "name": "Suction pressure", "connection": "rack", "address": "holding 100 float32", "unit": "bar", "format": "0.0", "device": "-B1" },
            { "name": "Drive speed", "connection": "drives", "address": "unit 3 holding 16129 int32", "scale": 0.1, "unit": "Hz", "writable": true, "pollSeconds": 60 },
            { "name": "Room", "connection": "bms", "address": "device 1001 analog-input 3", "unit": "°C" },
          ]
        }
        """;

    [Fact]
    public void A_file_describes_connections_and_points()
    {
        var file = PointFile.Parse(Json);
        var source = file.CreateSource();
        Assert.Equal(["rack", "drives", "bms", "demo"], source.Connections.Select(c => c.Name));
        Assert.Equal(TimeSpan.FromSeconds(0.5), source.Connections[0].Connection.PollInterval);
        Assert.Equal(2, ((ModbusTcpSettings)file.Connections[0]).Unit);
        Assert.Equal(("-B1", 0.1, true), (source["Suction pressure"].Definition.Device, source["Drive speed"].Definition.Scale, source["Drive speed"].Definition.Writable));

        Assert.Equal((null, 60.0), (source["Suction pressure"].Definition.PollSeconds, source["Drive speed"].Definition.PollSeconds));

        var again = PointFile.Parse(file.ToJson());
        Assert.Equal(file.Points, again.Points);
        Assert.Equal(file.ToJson(), again.ToJson());
        Assert.Contains("°C", file.ToJson());
    }

    [Theory]
    [InlineData("""{ "connections": [ { "kind": "modbus-tcp", "name": "a", "host": "h", "prot": 5 } ], "points": [] }""", "prot")]
    [InlineData("""{ "connections": [ { "kind": "profibus", "name": "a" } ], "points": [] }""", "profibus")]
    [InlineData("""{ "connections": [ { "kind": "modbus-tcp", "name": "a" } ], "points": [] }""", "host")]
    [InlineData("""{ "points": [] }""", "connections")]
    public void A_wrong_file_says_where(string json, string word) => Assert.Contains(word, Assert.Throws<JsonException>(() => PointFile.Parse(json)).Message);

    [Fact]
    public async Task States_have_names()
    {
        var value = 3.0;
        await using var source = new PointSource();
        source.AddConnection(new Own(a => [new(value)]) { PollInterval = TimeSpan.FromMilliseconds(20) });
        var states = new Dictionary<int, string> { [0] = "Off", [3] = "Defrost", [4] = "" };
        var mode = source.AddPoint(new("Mode", "own", "x") { States = states, Unit = "x" });
        Assert.Equal((null, "No signal"), (mode.StateName, mode.ValueText));
        source.Start();
        await Wait.Until(() => mode.ValueText == "Defrost");
        foreach (var (next, text) in new[] { (0, "Off"), (4, "4 x"), (7, "7 x"), (3.5, "3.5 x"), (1e12, "1000000000000 x") })
        {
            value = next;
            await Wait.Until(() => mode.ValueText == text);
        }
        // In a file, with numbers as keys.
        var file = PointFile.Parse("""{ "connections": [], "points": [{ "name": "Mode", "connection": "own", "address": "x", "states": { "0": "Off", "3": "Defrost" } }] }""");
        Assert.Equal("Defrost", file.Points[0].States![3]);
        Assert.Equal("Off", PointFile.Parse(file.ToJson()).Points[0].States![0]);
        Assert.Throws<JsonException>(() => PointFile.Parse("""{ "connections": [], "points": [{ "name": "M", "connection": "o", "address": "x", "states": { "x": "Off" } }] }"""));
    }
}
