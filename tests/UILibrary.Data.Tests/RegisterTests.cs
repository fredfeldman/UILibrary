using UILibrary.Data.Bacnet;
using UILibrary.Data.Modbus;

namespace UILibrary.Data.Tests;

public class RegisterTests
{
    [Theory]
    [InlineData("holding 100 float32")] [InlineData("input 7 int16")] [InlineData("holding 12 bit 3")] [InlineData("coil 5")] [InlineData("discrete 2")]
    [InlineData("unit 5 holding 3 uint32 swapped")] [InlineData("holding 3 float64 swapped byteswapped")] [InlineData("holding 0 uint16 byteswapped")]
    public void An_address_writes_what_it_reads(string text)
    {
        Assert.Equal(text, ModbusAddress.Parse(text).ToText());
        Assert.Equal(ModbusAddress.Parse(text), ModbusAddress.Parse(ModbusAddress.Parse(text).ToText()));
    }

    [Fact]
    public void A_block_reads_its_registers_in_any_way()
    {
        var block = new RegisterBlock(ModbusArea.HoldingRegister, 10, 7, 0x0000, 0x41AC, 0xFFFE); // 21.5 with the low register first
        Assert.Equal(7, block.Read(ModbusAddress.Parse("holding 10")));
        Assert.Equal(21.5, block.Read(ModbusAddress.Parse("holding 11 float32 cdab")));
        Assert.Equal(-2, block.Read(ModbusAddress.Parse("holding 13 int16")));
        Assert.True(block.Has(ModbusAddress.Parse("holding 12 int32")));
        foreach (var wrong in new[] { "holding 13 int32", "holding 9", "input 10", "holding 11 float64" })
        {
            Assert.False(block.Has(ModbusAddress.Parse(wrong)));
            Assert.Throws<ArgumentException>(() => block.Read(ModbusAddress.Parse(wrong)));
        }
        Assert.Throws<ArgumentException>(() => new RegisterBlock(ModbusArea.Coil, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RegisterBlock(ModbusArea.InputRegister, 65535, 1, 2));
    }

    [Theory]
    [InlineData("holding 1 float32", 21.5, 21.5, 1)]
    [InlineData("holding 1 float32 swapped", 21.5, 21.5, 1)]
    [InlineData("holding 1 float32 byteswapped", -21.5, -21.5, 1)]
    [InlineData("holding 1 float32 swapped byteswapped", 1234.5, 1234.5, 1)]
    [InlineData("holding 1 uint16", 215, 21.5, 0.1)]
    [InlineData("holding 1 int16", -1845, -18.45, 0.01)]
    [InlineData("holding 1 uint32 swapped", 1234567, 1234567, 1)]
    [InlineData("holding 1 int32", -1234567, -1234567, 1)]
    public void Finds_the_way_to_read_a_known_value(string address, double raw, double expected, double scale)
    {
        var target = ModbusAddress.Parse(address);
        var bytes = target.Encode(raw);
        var registers = Enumerable.Range(0, bytes.Length / 2).Select(i => (ushort)(bytes[2 * i] << 8 | bytes[2 * i + 1]));
        var first = new RegisterBlock(ModbusArea.HoldingRegister, 0, [0x5A5A, .. registers, 0x5A5A]).Find(expected, 0.001)[0];
        Assert.Equal((target, raw, scale), (first.Address, first.Value, first.Scale));
    }

    [Fact]
    public void A_rounded_display_finds_it_too_and_nothing_else()
    {
        var bits = BitConverter.SingleToUInt32Bits(21.4837f);
        var block = new RegisterBlock(ModbusArea.InputRegister, 5, 0, (ushort)(bits >> 16), (ushort)bits, 0) { Unit = 3 };
        Assert.Equal("unit 3 input 6 float32", Assert.Single(block.Find(21.5, 0.05)).Address.ToText());
        Assert.Empty(block.Find(21.5, 0.001));
        Assert.Throws<ArgumentOutOfRangeException>(() => block.Find(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => block.Find(double.NaN, 1));
        // A register that sends whole degrees cannot do better than half of one.
        Assert.Equal(1, new RegisterBlock(ModbusArea.InputRegister, 0, 21).Find(21.4, 0.05)[0].Scale);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reads_raw_registers_in_parts(bool rtu)
    {
        using var line = new FakeModbus(rtu);
        line.Set(1, 0, [.. Enumerable.Range(0, 300).Select(i => (ushort)(i * 3))]);
        line.Set(9, 5, 77);
        var connection = (ModbusConnection)line.Settings.CreateConnection();
        // At the same time, as a point source and a person do it. The answers must not be mixed up.
        var blocks = await Task.WhenAll(connection.ReadRegistersAsync(ModbusArea.HoldingRegister, 0, 300), connection.ReadRegistersAsync(ModbusArea.InputRegister, 5, 1, 9), connection.ReadRegistersAsync(ModbusArea.HoldingRegister, 200, 100));
        Assert.Equal(Enumerable.Range(0, 300).Select(i => (ushort)(i * 3)), blocks[0].Values);
        Assert.Equal((ushort)77, Assert.Single(blocks[1].Values));
        Assert.Equal((5, (byte?)9, ModbusArea.InputRegister), (blocks[1].Start, blocks[1].Unit, blocks[1].Area));
        Assert.Equal((ushort)600, blocks[2].Values[0]);
        Assert.Equal(5, line.Requests.Count);
        Assert.Equal(2, (await Assert.ThrowsAsync<ModbusException>(() => connection.ReadRegistersAsync(ModbusArea.HoldingRegister, 290, 20))).Code);
        await Assert.ThrowsAsync<ArgumentException>(() => connection.ReadRegistersAsync(ModbusArea.Coil, 0, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => connection.ReadRegistersAsync(ModbusArea.HoldingRegister, 0, 1001));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => connection.ReadRegistersAsync(ModbusArea.HoldingRegister, 65535, 2));
        connection.Close();
    }

    // ---- How well devices answer ----

    [Fact]
    public void A_device_counts_its_answers()
    {
        var device = new DeviceStatus("Unit 5");
        var changes = 0;
        device.PropertyChanged += (_, _) => changes++;
        Assert.Equal(("Unit 5", null, double.NaN), (device.Name, device.IsAnswering, device.RecentFailures));
        Assert.Equal((double.NaN, double.NaN), (device.MeanTime, device.LongestTime));
        device.Name = "Cold room";
        var at = new DateTime(2026, 3, 1, 8, 0, 0);
        device.AddAnswer(TimeSpan.FromMilliseconds(20), at);
        device.AddAnswer(TimeSpan.FromMilliseconds(40), at.AddSeconds(1));
        device.AddFailure("Gone");
        device.AddFailure("Gone");
        Assert.Equal(("Cold room", false, "Gone", at.AddSeconds(1)), (device.Name, device.IsAnswering, device.Error, device.LastAnswer));
        Assert.Equal((2, 2, 50, 30, 40, 40), (device.Answers, device.Failures, device.RecentFailures, device.MeanTime, device.LongestTime, device.ResponseTime));
        Assert.Equal(5, changes);
        for (var i = 0; i < DeviceStatus.RecentCount; i++) device.AddAnswer(TimeSpan.FromMilliseconds(10));
        Assert.Equal((0, 10, null, 2), (device.RecentFailures, device.LongestTime, device.Error, device.Failures));
        Assert.Equal(DeviceStatus.RecentCount, device.Recent.Count);
    }

    [Fact]
    public async Task A_source_knows_how_each_modbus_device_answers()
    {
        using var line = new FakeModbus();
        line.Set(1, 0, 5);
        line.Set(2, 0, 5);
        line.SilentUnits.Add(3);
        await using var source = new PointSource();
        var status = source.AddConnection(line.Settings.CreateConnection());
        foreach (var address in new[] { "unit 1 holding 0", "unit 2 holding 99", "unit 3 holding 0" }) source.AddPoint(new(address, "line", address));
        source.Start();
        await Wait.Until(() => status.Devices.Count == 3 && status.Devices.All(d => d.IsAnswering is not null) && status.Devices[0].Answers > 2);
        var devices = status.Devices.ToDictionary(d => d.Key);
        Assert.True(devices["Unit 1"].IsAnswering);
        Assert.InRange(devices["Unit 1"].ResponseTime, 0.001, 5000);
        Assert.NotNull(devices["Unit 1"].LastAnswer);
        // A refusal is an answer: the device is there.
        Assert.True(devices["Unit 2"].IsAnswering);
        Assert.Equal((false, "Unit 3 does not answer.", null), (devices["Unit 3"].IsAnswering, devices["Unit 3"].Error, devices["Unit 3"].LastAnswer));
        Assert.True(devices["Unit 3"].Failures >= 1);
    }

    [Fact]
    public async Task A_source_knows_how_each_bacnet_device_answers()
    {
        // Refuses everything, which is an answer.
        using FakeBacnet good = new(r => [0x60, r[2], 9]), silent = new(_ => null);
        await using var source = new PointSource();
        var status = source.AddConnection(new BacnetIpSettings("bms") { Host = good.Host, Devices = new Dictionary<int, string> { [7] = silent.Host }, TimeoutSeconds = 0.1 }.CreateConnection());
        source.AddPoint(new("a", "bms", "ai 1"));
        source.AddPoint(new("b", "bms", "device 7 ai 1"));
        source.Start();
        await Wait.Until(() => status.Devices.Count == 2 && status.Devices.All(d => d.IsAnswering is not null));
        Assert.True(status.Devices.Single(d => d.Key == good.Host).IsAnswering);
        Assert.False(status.Devices.Single(d => d.Key == "Device 7").IsAnswering);
    }
}
