using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using UILibrary.Data.Modbus;

namespace UILibrary.Data.Tests;

internal static class Wait
{
    public static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 1000 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition(), "It did not happen within 10 seconds.");
    }
}

/// <summary>A Modbus line on this computer. It knows registers and coils of units, and can fail on purpose.</summary>
internal sealed class FakeModbus : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly bool _rtu;

    public FakeModbus(bool rtu = false)
    {
        _rtu = rtu;
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public ConcurrentDictionary<(int Unit, int Number), ushort> Registers { get; } = [];
    public ConcurrentDictionary<int, bool> Coils { get; } = [];
    public ConcurrentQueue<byte[]> Requests { get; } = [];
    public HashSet<int> SilentUnits { get; } = [];
    public HashSet<int> SilentFunctions { get; } = [];
    public volatile int DropNext;
    public volatile bool Damage;
    public TimeSpan Delay { get; set; }

    public void Set(int unit, int number, params ushort[] values) { for (var i = 0; i < values.Length; i++) Registers[(unit, number + i)] = values[i]; }

    public ModbusTcpSettings Settings => new("line", "127.0.0.1") { Port = Port, Rtu = _rtu, PollSeconds = 0.05, TimeoutSeconds = 0.3 };

    private async Task AcceptAsync()
    {
        try { while (true) _ = ServeAsync(await _listener.AcceptTcpClientAsync()); }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
            try
            {
                var stream = client.GetStream();
                var buffer = new byte[300];
                while (true)
                {
                    byte unit; byte[] pdu, head = [];
                    if (_rtu)
                    {
                        // One request comes in one piece here.
                        var n = await stream.ReadAsync(buffer);
                        if (n < 4) return;
                        Assert.Equal(ModbusConnection.Checksum(buffer.AsSpan(0, n - 2)), BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(n - 2)));
                        (unit, pdu) = (buffer[0], buffer[1..(n - 2)]);
                    }
                    else
                    {
                        head = new byte[7];
                        await stream.ReadExactlyAsync(head);
                        pdu = new byte[BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(4)) - 1];
                        await stream.ReadExactlyAsync(pdu);
                        unit = head[6];
                    }
                    Requests.Enqueue([unit, .. pdu]);
                    if (DropNext > 0) { DropNext--; return; }
                    if (SilentUnits.Contains(unit) || SilentFunctions.Contains(pdu[0])) continue;
                    if (Delay > TimeSpan.Zero) await Task.Delay(Delay);
                    var answer = Answer(unit, pdu);
                    byte[] frame;
                    if (_rtu)
                    {
                        frame = [unit, .. answer, 0, 0];
                        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(frame.Length - 2), ModbusConnection.Checksum(frame.AsSpan(0, frame.Length - 2)));
                        if (Damage) frame[^1] ^= 1;
                    }
                    else frame = [head[0], head[1], 0, 0, 0, (byte)(answer.Length + 1), unit, .. answer];
                    // In two parts, as a network may deliver it.
                    await stream.WriteAsync(frame.AsMemory(0, 4));
                    await stream.FlushAsync();
                    await stream.WriteAsync(frame.AsMemory(4));
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException) { }
    }

    private byte[] Answer(byte unit, byte[] pdu)
    {
        int function = pdu[0], start = pdu[1] << 8 | pdu[2], count = pdu[3] << 8 | pdu[4];
        byte[] Fail(int code) => [(byte)(function | 0x80), (byte)code];
        switch (function)
        {
            case 1 or 2:
                var bits = new byte[(count + 7) / 8];
                for (var i = 0; i < count; i++) if (Coils.GetValueOrDefault(start + i)) bits[i / 8] |= (byte)(1 << i % 8);
                return [(byte)function, (byte)bits.Length, .. bits];
            case 3 or 4:
                var data = new List<byte>();
                for (var i = 0; i < count; i++)
                {
                    if (!Registers.TryGetValue((unit, start + i), out var value)) return Fail(2);
                    data.AddRange([(byte)(value >> 8), (byte)value]);
                }
                return [(byte)function, (byte)data.Count, .. data];
            case 5: Coils[start] = pdu[3] == 0xFF; return pdu;
            case 6: if (!Registers.ContainsKey((unit, start))) return Fail(2); Registers[(unit, start)] = (ushort)count; return pdu;
            case 16: for (var i = 0; i < count; i++) Registers[(unit, start + i)] = (ushort)(pdu[6 + 2 * i] << 8 | pdu[7 + 2 * i]); return pdu[..5];
            default: return Fail(1);
        }
    }

    public void Dispose() => _listener.Stop();
}

/// <summary>A BACnet device on this computer. A function makes its answers from the application part of a request.</summary>
internal sealed class FakeBacnet : IDisposable
{
    private readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));

    public FakeBacnet(Func<byte[], byte[]?> answer, string answerNetworkPart = "0100")
    {
        _ = ServeAsync();

        async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    var received = await _udp.ReceiveAsync();
                    var packet = received.Buffer;
                    Assert.Equal(packet.Length, packet[2] << 8 | packet[3]);
                    Packets.Enqueue(packet);
                    // Past the network part: with a destination it has 4 bytes more, and its address.
                    var at = 6 + ((packet[5] & 0x20) != 0 ? 4 + packet[8] : 0);
                    if (answer(packet[at..]) is not { } apdu) continue;
                    byte[] npdu = Convert.FromHexString(answerNetworkPart);
                    byte[] reply = [0x81, 0x0A, (byte)((4 + npdu.Length + apdu.Length) >> 8), (byte)(4 + npdu.Length + apdu.Length), .. npdu, .. apdu];
                    await _udp.SendAsync(reply, reply.Length, received.RemoteEndPoint);
                }
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
        }
    }

    public ConcurrentQueue<byte[]> Packets { get; } = [];
    public int Port => ((IPEndPoint)_udp.Client.LocalEndPoint!).Port;
    public string Host => $"127.0.0.1:{Port}";
    public void Dispose() => _udp.Dispose();
}
