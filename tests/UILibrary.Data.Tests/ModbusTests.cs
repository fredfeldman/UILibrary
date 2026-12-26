using UILibrary.Data.Modbus;

namespace UILibrary.Data.Tests;

public class ModbusTests
{
    [Theory]
    [InlineData("holding 100 float32", ModbusArea.HoldingRegister, 100, ModbusType.Float32)]
    [InlineData("input 7", ModbusArea.InputRegister, 7, ModbusType.UInt16)]
    [InlineData("Coil 5", ModbusArea.Coil, 5, ModbusType.Bit)]
    [InlineData("discrete 0", ModbusArea.DiscreteInput, 0, ModbusType.Bit)]
    [InlineData("40101 int16", ModbusArea.HoldingRegister, 100, ModbusType.Int16)]
    [InlineData("465536", ModbusArea.HoldingRegister, 65535, ModbusType.UInt16)]
    [InlineData("30001", ModbusArea.InputRegister, 0, ModbusType.UInt16)]
    [InlineData("10003", ModbusArea.DiscreteInput, 2, ModbusType.Bit)]
    [InlineData("00001", ModbusArea.Coil, 0, ModbusType.Bit)]
    public void Reads_addresses(string text, ModbusArea area, int number, ModbusType type) =>
        Assert.Equal(new ModbusAddress(area, number) { Type = type }, ModbusAddress.Parse(text));

    [Fact]
    public void Reads_all_parts_of_an_address()
    {
        Assert.Equal(new ModbusAddress(ModbusArea.HoldingRegister, 3) { Type = ModbusType.UInt32, Swapped = true, Unit = 5 }, ModbusAddress.Parse("unit 5 holding 3 uint32 swapped"));
        Assert.Equal(new ModbusAddress(ModbusArea.InputRegister, 3) { Type = ModbusType.Bit, Bit = 15 }, ModbusAddress.Parse("input 3 bit 15"));
    }

    [Theory]
    [InlineData("")] [InlineData("holding")] [InlineData("holding -1")] [InlineData("holding 65536")] [InlineData("holding 65535 float32")] [InlineData("holding 1 real")]
    [InlineData("holding 1 bit")] [InlineData("holding 1 bit 16")] [InlineData("coil 1 int16")] [InlineData("holding 1 int16 swapped")] [InlineData("holding 1 float64 cdab")] [InlineData("holding 1 int16 badc")] [InlineData("holding 1 float32 cdab swapped")] [InlineData("holding 1 byteswapped")] [InlineData("unit 256 coil 1")]
    [InlineData("50001")] [InlineData("40000")] [InlineData("register 4")] [InlineData("holding 1 3")]
    public void Refuses_wrong_addresses(string text) => Assert.Contains("no Modbus address", Assert.Throws<FormatException>(() => ModbusAddress.Parse(text)).Message);

    [Theory]
    [InlineData("holding 0 int16", "FFFE", -2)]
    [InlineData("holding 0 uint16", "FFFE", 65534)]
    [InlineData("holding 0 int32", "FFFFFFFE", -2)]
    [InlineData("holding 0 uint32 swapped", "00020001", 65538)]
    [InlineData("holding 0 uint32 abcd", "01020304", 0x01020304)]
    [InlineData("holding 0 uint32 cdab", "03040102", 0x01020304)]
    [InlineData("holding 0 uint32 badc", "02010403", 0x01020304)]
    [InlineData("holding 0 uint32 byteswapped", "02010403", 0x01020304)]
    [InlineData("holding 0 uint32 dcba", "04030201", 0x01020304)]
    [InlineData("holding 0 float32 swapped byteswapped", "00004842", 50)]
    [InlineData("holding 0 float64 swapped byteswapped", "0000000000004940", 50)]
    [InlineData("holding 0 int16 byteswapped", "FEFF", -2)]
    [InlineData("holding 0 float32", "42480000", 50)]
    [InlineData("holding 0 float32 swapped", "00004248", 50)]
    [InlineData("holding 0 float64", "4049000000000000", 50)]
    [InlineData("holding 0 float64 swapped", "0000000000004049", 50)]
    [InlineData("holding 0 int64", "FFFFFFFFFFFFFFFE", -2)]
    [InlineData("holding 0 uint64", "0000000100000000", 4294967296)]
    public void Turns_registers_into_numbers_and_back(string address, string hex, double value)
    {
        var target = ModbusAddress.Parse(address);
        Assert.Equal(value, target.Decode(Convert.FromHexString(hex)));
        Assert.Equal(hex, Convert.ToHexString(target.Encode(value)));
    }

    [Theory]
    [InlineData("holding 0 int16", 32768)] [InlineData("holding 0 uint16", -1)] [InlineData("holding 0 float32", 1e39)] [InlineData("holding 0 uint64", 1e30)]
    public void Refuses_numbers_that_do_not_fit(string address, double value) => Assert.Throws<ArgumentOutOfRangeException>(() => ModbusAddress.Parse(address).Encode(value));

    // The well-known example of a request for ten registers of unit 1.
    [Fact]
    public void Makes_the_checksum_of_the_standard() => Assert.Equal(0xCDC5, ModbusConnection.Checksum([0x01, 0x03, 0x00, 0x00, 0x00, 0x0A]));

    private static async Task<IReadOnlyList<PointReading>> Read(PointConnection connection, params string[] addresses) =>
        await connection.ReadAsync([.. addresses.Select(connection.ParseAddress)], default);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reads_neighbors_in_one_request(bool rtu)
    {
        using var line = new FakeModbus(rtu);
        line.Set(1, 10, 7, 0x4248, 0, 0b1000);
        line.Coils[3] = line.Coils[12] = true;
        var connection = line.Settings.CreateConnection();
        var values = await Read(connection, "holding 13 bit 3", "holding 11 float32", "holding 10", "coil 12", "coil 3", "coil 4", "holding 13 bit 2");
        Assert.Equal([1, 50, 7, 1, 1, 0, 0], values.Select(v => v.Value));
        Assert.All(values, v => Assert.Null(v.Error));
        Assert.Equal(["010100030002", "0101000C0001", "0103000A0004"], line.Requests.Select(Convert.ToHexString).Order(StringComparer.Ordinal));
        connection.Close();
    }

    // For tests that count requests: on a busy computer a late answer makes the connection ask again, as it should.
    private static ModbusTcpSettings Patient(FakeModbus line) => line.Settings with { TimeoutSeconds = 10 };

    [Fact]
    public async Task Splits_at_the_size_limit_and_at_gaps()
    {
        using var line = new FakeModbus();
        line.Set(1, 0, [.. Enumerable.Range(0, 300).Select(i => (ushort)i)]);
        var connection = Patient(line).CreateConnection();
        var values = await Read(connection, [.. Enumerable.Range(0, 200).Select(i => $"holding {i}"), "holding 210"]);
        Assert.Equal([.. Enumerable.Range(0, 200).Select(i => (double)i), 210], values.Select(v => v.Value));
        Assert.Equal(["01030000007D", "0103007D004B", "010300D20001"], line.Requests.Select(Convert.ToHexString));
        connection.Close();

        line.Requests.Clear();
        connection = (Patient(line) with { MaxGap = 10 }).CreateConnection();
        await Read(connection, "holding 0", "holding 11", "holding 23");
        Assert.Equal(2, line.Requests.Count);
        connection.Close();
    }

    [Fact]
    public async Task One_wrong_address_does_not_harm_its_neighbors()
    {
        using var line = new FakeModbus();
        line.Set(1, 0, 5);
        line.Set(1, 2, 6);
        var connection = Patient(line).CreateConnection();
        for (var round = 0; round < 2; round++)
        {
            line.Requests.Clear();
            var values = await Read(connection, "holding 0", "holding 1", "holding 2");
            Assert.Equal([5, double.NaN, 6], values.Select(v => v.Value));
            Assert.Contains("no such address", values[1].Error);
        }
        Assert.Equal(3, line.Requests.Count); // it remembers, and does not try the three together again
        connection.Close();
    }

    [Fact]
    public async Task A_silent_unit_does_not_hold_up_the_others()
    {
        using var line = new FakeModbus(rtu: true);
        line.Set(1, 0, 5);
        line.Set(3, 0, 7);
        line.SilentUnits.Add(2);
        var connection = line.Settings.CreateConnection();
        for (var round = 0; round < 2; round++)
        {
            line.Requests.Clear();
            var values = await Read(connection, "holding 0", "unit 2 holding 0", "unit 3 holding 0");
            Assert.Equal([5, double.NaN, 7], values.Select(v => v.Value));
            Assert.Equal("Unit 2 does not answer.", values[1].Error);
        }
        Assert.Equal(2, line.Requests.Count); // unit 2 gets a pause
        connection.Close();
    }

    [Fact]
    public async Task What_was_read_before_a_unit_fell_silent_is_good_also_when_it_is_zero()
    {
        using var line = new FakeModbus(rtu: true);
        line.Set(1, 0, 0);
        line.Set(3, 0, 7);
        line.SilentFunctions.Add(4);
        var connection = line.Settings.CreateConnection();
        var values = await Read(connection, "holding 0", "input 0", "unit 3 holding 0");
        Assert.Equal([0, double.NaN, 7], values.Select(v => v.Value));
        connection.Close();
    }

    [Fact]
    public async Task Reconnects_when_the_line_was_closed_and_never_takes_a_late_answer()
    {
        using var line = new FakeModbus(rtu: true);
        line.Set(1, 0, 5);
        line.Set(1, 9, 6);
        var connection = line.Settings.CreateConnection();
        line.DropNext = 1;
        Assert.Equal(5, (await Read(connection, "holding 0"))[0].Value);

        line.Delay = TimeSpan.FromSeconds(0.45);
        await Assert.ThrowsAsync<TimeoutException>(() => Read(connection, "holding 0"));
        line.Delay = TimeSpan.Zero;
        await Task.Delay(300);
        Assert.Equal(6, (await Read(connection, "holding 9"))[0].Value);

        line.Damage = true;
        Assert.Contains("damaged", (await Assert.ThrowsAsync<IOException>(() => Read(connection, "holding 0"))).Message);
        connection.Close();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Writes_and_reads_back(bool rtu)
    {
        using var line = new FakeModbus(rtu);
        line.Set(1, 0, 0, 0, 0);
        var connection = line.Settings.CreateConnection();
        await connection.WriteAsync(connection.ParseAddress("holding 0 int16"), -3, default);
        await connection.WriteAsync(connection.ParseAddress("holding 1 float32"), 50, default);
        await connection.WriteAsync(connection.ParseAddress("coil 8"), 1, default);
        Assert.Equal(["01060000FFFD", "0110000100020442480000", "01050008FF00"], line.Requests.Select(Convert.ToHexString));
        Assert.Equal([-3, 50, 1], (await Read(connection, "holding 0 int16", "holding 1 float32", "coil 8")).Select(v => v.Value));

        await Assert.ThrowsAsync<ModbusException>(() => connection.WriteAsync(connection.ParseAddress("holding 99"), 1, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => connection.WriteAsync(connection.ParseAddress("input 0"), 1, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => connection.WriteAsync(connection.ParseAddress("holding 0 bit 1"), 1, default));
        await Assert.ThrowsAsync<NotSupportedException>(() => connection.WriteAsync(connection.ParseAddress("holding 0"), null, default));
        // Without an answer it is not sent again.
        line.Requests.Clear();
        line.SilentUnits.Add(1);
        await Assert.ThrowsAsync<TimeoutException>(() => connection.WriteAsync(connection.ParseAddress("holding 0"), 1, default));
        Assert.Single(line.Requests);
        connection.Close();
    }
}
