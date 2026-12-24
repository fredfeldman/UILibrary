using UILibrary.Data.Bacnet;

namespace UILibrary.Data.Tests;

public class BacnetTests
{
    private static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

    [Fact]
    public void Reads_addresses()
    {
        Assert.Equal(new BacnetAddress(0, 3), BacnetAddress.Parse("analog-input 3"));
        Assert.Equal(new BacnetAddress(5, 12), BacnetAddress.Parse("BV 12"));
        Assert.Equal(new BacnetAddress(2, 7) { Device = 1001, Property = 104 }, BacnetAddress.Parse("device 1001 analog-value 7 property 104"));
        Assert.Equal(new BacnetAddress(130, 1), BacnetAddress.Parse("object 130 1"));
    }

    [Theory]
    [InlineData("")] [InlineData("analog-input")] [InlineData("analog 3")] [InlineData("ai -1")] [InlineData("ai 4194303")] [InlineData("device ai 3")] [InlineData("ai 3 85")]
    public void Refuses_wrong_addresses(string text) => Assert.Contains("no BACnet address", Assert.Throws<FormatException>(() => BacnetAddress.Parse(text)).Message);

    [Fact]
    public void An_address_needs_a_device_when_there_is_no_host()
    {
        Assert.Contains("device 1001", Assert.Throws<FormatException>(() => new BacnetIpSettings("b").CreateConnection().ParseAddress("ai 1")).Message);
        new BacnetIpSettings("b").CreateConnection().ParseAddress("device 5 ai 1");
    }

    // The examples of ANSI/ASHRAE 135, Annex F: F.3.5, F.3.7 and F.3.9. This client asks for longer answers, hence byte 2.
    [Fact]
    public void Makes_and_reads_the_messages_of_the_standard()
    {
        Assert.Equal(Hex("0005010C 0C00000005 1955"), BacnetRequests.Read(1, 5, 85));
        Assert.Equal(72.3, BacnetRequests.ParseOne(new BacnetReader(Hex("0C00000005 1955 3E 444290999A 3F")), 5, 85).Value, 4);

        Assert.Equal(Hex("0005F10E 0C00000010 1E 0955 0967 1F"), BacnetRequests.ReadMany(0xF1, [(16, [85, 103])]));
        var many = BacnetRequests.ParseMany(new BacnetReader(Hex("0C00000010 1E 2955 4E 444290999A 4F 2967 4E 9100 4F 1F")));
        Assert.Equal(72.3, many[(16, 85)].Value, 4);
        Assert.Equal(0, many[(16, 103)].Value);

        Assert.Equal(Hex("0005590F 0C00800001 1955 3E 4443340000 3F 4908"), BacnetRequests.Write(0x59, BacnetAddress.Parse("av 1"), 180, 8));
    }

    [Theory]
    [InlineData("4E 00 4F", double.NaN)] // null
    [InlineData("4E 11 4F", 1)] // true
    [InlineData("4E 10 4F", 0)]
    [InlineData("4E 2105 4F", 5)]
    [InlineData("4E 2203E8 4F", 1000)]
    [InlineData("4E 31FE 4F", -2)]
    [InlineData("4E 32FF00 4F", -256)]
    [InlineData("4E 5508 4049000000000000 4F", 50)]
    [InlineData("4E 7506 00416C6C6F21 4F", double.NaN)] // text
    [InlineData("4E 2101 2102 4F", double.NaN)] // list
    [InlineData("4E 0E 2101 0F 4F", double.NaN)] // structure
    [InlineData("4E 4F", double.NaN)]
    public void Reads_every_kind_of_value(string hex, double value)
    {
        var reading = BacnetRequests.ParseMany(new BacnetReader(Hex("0C00000001 1E 2955" + hex + "1F")))[(1, 85)];
        Assert.Equal(value, reading.Value);
        Assert.Equal(double.IsNaN(value), reading.Error is not null);
    }

    [Theory]
    [InlineData("bo 1", 1, "9101")] [InlineData("mv 1", 3, "2103")] [InlineData("mv 1", 300, "22012C")] [InlineData("object 45 1", -2, "34FFFFFFFE")] [InlineData("object 46 1", 50, "55084049000000000000")] [InlineData("ao 1", null, "00")]
    public void Writes_the_type_of_the_object(string address, int? value, string hex) => Assert.Equal(hex, Convert.ToHexString(new BacnetWriter().Value(BacnetAddress.Parse(address), value).ToArray()));

    [Theory]
    [InlineData("bo 1", 2)] [InlineData("mv 1", 0)] [InlineData("object 48 1", -1)] [InlineData("av 1", 1e39)]
    public void Refuses_values_the_object_cannot_take(string address, double value) => Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetWriter().Value(BacnetAddress.Parse(address), value));

    // Broken messages can come from anywhere, and may only ever give this one exception.
    [Fact]
    public void Broken_messages_are_noticed()
    {
        var good = Hex("0C00000010 1E 2955 4E 444290999A 4F 296F 4E 820400 4F 2967 5E 9102 9120 5F 1F");
        BacnetRequests.ParseMany(new BacnetReader(good));
        var random = new Random(1);
        for (var i = 0; i < 20_000; i++)
        {
            var bad = good.ToArray();
            for (var n = random.Next(1, 4); n > 0; n--) bad[random.Next(bad.Length)] = (byte)random.Next(256);
            try { BacnetRequests.ParseMany(new BacnetReader(bad.AsMemory(0, random.Next(bad.Length + 1)))); }
            catch (InvalidDataException) { }
        }
    }

    // Value 21.5 of analog input 1, without and with the fault flag, and an object that is missing.
    private static byte[]? Device(byte[] request, bool multiple, int most)
    {
        var invoke = request[2];
        if (request[3] == 12)
        {
            var id = Convert.ToHexString(request[5..9]);
            var property = request[10];
            return id == "00000009" ? [0x50, invoke, 12, 0x91, 1, 0x91, 31]
                : [0x30, invoke, 12, .. request[4..11], 0x3E, .. property == 85 ? Hex("4441AC0000") : Hex(id == "00000002" ? "82 04 40" : "82 04 00"), 0x3F];
        }
        if (request[3] != 14) return null;
        if (!multiple) return [0x60, invoke, 9];
        var objects = new BacnetReader(request.AsMemory(4));
        var answer = new BacnetWriter().Raw(0x30, invoke, 14);
        var count = 0;
        while (!objects.AtEnd)
        {
            if (++count > most) return [0x71, invoke, 4];
            var id = objects.Context(0);
            answer.ObjectId(0, id).Open(1);
            objects.Expect(1, true);
            while (!objects.Next(1, closing: true))
            {
                var property = objects.Context(0);
                answer.Context(2, property);
                if (id == 9) answer.Open(5).Raw(0x91, 1, 0x91, 31).End(5);
                else answer.Open(4).Raw(property == 85 ? Hex("4441AC0000") : Hex(id == 2 ? "820440" : "820400")).End(4);
            }
            answer.End(1);
        }
        return answer.ToArray();
    }

    [Theory]
    [InlineData(true, 100)]
    [InlineData(true, 2)] // more than two objects do not fit its answers
    [InlineData(false, 0)] // only knows single questions
    public async Task Reads_a_device(bool multiple, int most)
    {
        using var device = new FakeBacnet(r => Device(r, multiple, most));
        var connection = new BacnetIpSettings("bms") { Host = device.Host, TimeoutSeconds = 0.3 }.CreateConnection();
        for (var round = 0; round < 2; round++)
        {
            var values = await connection.ReadAsync([.. new[] { "ai 1", "ai 2", "ai 9", "ai 3", "ai 4", "ai 1" }.Select(connection.ParseAddress)], default);
            Assert.Equal([21.5, double.NaN, double.NaN, 21.5, 21.5, 21.5], values.Select(v => v.Value));
            Assert.Contains("fault", values[1].Error);
            Assert.Contains("no such object", values[2].Error);
        }
        connection.Close();
    }

    [Fact]
    public async Task Asks_again_and_ignores_strangers()
    {
        var count = 0;
        // First nothing, then an answer to another question, then the right one.
        using var device = new FakeBacnet(r => ++count switch { 1 => null, 2 => [0x30, (byte)(r[2] + 1), 14, 0x00], _ => Device(r, true, 100) });
        var connection = new BacnetIpSettings("bms") { Host = device.Host, TimeoutSeconds = 0.2 }.CreateConnection();
        Assert.Equal(21.5, (await connection.ReadAsync([connection.ParseAddress("ai 1")], default))[0].Value);
        Assert.Equal(3, count);
        connection.Close();
    }

    [Fact]
    public async Task A_silent_device_does_not_hold_up_the_others()
    {
        using FakeBacnet good = new(r => Device(r, true, 100)), silent = new(_ => null);
        var connection = new BacnetIpSettings("bms") { Host = good.Host, Devices = new Dictionary<int, string> { [7] = silent.Host }, TimeoutSeconds = 0.1 }.CreateConnection();
        object[] addresses = [connection.ParseAddress("device 7 ai 1"), connection.ParseAddress("ai 1")];
        for (var round = 0; round < 2; round++)
        {
            var values = await connection.ReadAsync(addresses, default);
            Assert.Equal([double.NaN, 21.5], values.Select(v => v.Value));
            Assert.Contains("does not answer", values[0].Error);
        }
        Assert.Equal(3, silent.Packets.Count); // three attempts in the first round, and then a pause
        connection.Close();
    }

    // The device is number 1001, behind a router as address 0C on network 7.
    [Fact]
    public async Task Finds_a_device_behind_a_router()
    {
        using var router = new FakeBacnet(r => r[0] == 0x10 ? Hex("1000 C4020003E9 2201E0 9103 22015E") : Device(r, true, 100), "0108 0007 01 0C".Replace(" ", ""));
        var settings = new BacnetIpSettings("bms") { Broadcast = router.Host, LocalPort = 0, TimeoutSeconds = 0.3 };
        var connection = (BacnetConnection)settings.CreateConnection();
        Assert.Equal(21.5, (await connection.ReadAsync([connection.ParseAddress("device 1001 ai 1")], default))[0].Value);
        var packets = router.Packets.ToArray();
        Assert.Equal("810B00120120FFFF00FF10080A03E91A03E9", Convert.ToHexString(packets[0]));
        Assert.StartsWith("0124 0007 01 0C FF".Replace(" ", ""), Convert.ToHexString(packets[1])[8..]);
        Assert.Equal(new BacnetDevice(1001, $"{router.Host}, network 7, address 0C", 350), Assert.Single(await connection.FindDevicesAsync(TimeSpan.FromSeconds(0.2))));
        connection.Close();
    }

    [Fact]
    public async Task Writes_with_a_priority_and_releases()
    {
        using var device = new FakeBacnet(r => r[3] != 15 ? null : r[5..9] is [0, 0, 0, 1] ? [0x50, r[2], 15, 0x91, 2, 0x91, 40] : [0x20, r[2], 15]);
        var connection = new BacnetIpSettings("bms") { Host = device.Host, TimeoutSeconds = 0.3 }.CreateConnection();
        await connection.WriteAsync(connection.ParseAddress("av 1"), 180, default);
        await connection.WriteAsync(connection.ParseAddress("av 1"), null, default);
        Assert.Equal(["0C008000011955 3E 4443340000 3F 4910", "0C008000011955 3E 00 3F 4910"], device.Packets.Select(p => Convert.ToHexString(p[10..])).Select(h => h.Insert(14, " ").Insert(17, " ")
            .Replace("3F4910", " 3F 4910")));
        Assert.Contains("does not allow writing", (await Assert.ThrowsAnyAsync<InvalidOperationException>(() => connection.WriteAsync(connection.ParseAddress("ai 1"), 1, default))).Message);
        connection.Close();
        Assert.Throws<ArgumentException>(() => new BacnetIpSettings("b") { WritePriority = 1 }.CreateConnection());
    }
}
