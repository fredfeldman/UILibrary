using System.Buffers.Binary;
using System.Diagnostics;

namespace UILibrary.Data.Modbus;

/// <summary>The device answered that it cannot do what was asked.</summary>
public sealed class ModbusException(int code) : InvalidOperationException(code switch
{
    1 => "The device does not know this function (Modbus error 1)",
    2 => "The device has no such address (Modbus error 2)",
    3 => "The device does not accept this value or length (Modbus error 3)",
    4 => "The device failed (Modbus error 4)",
    6 => "The device is busy (Modbus error 6)",
    10 => "The gateway has no path to the device (Modbus error 10)",
    11 => "The device behind the gateway does not answer (Modbus error 11)",
    _ => $"Modbus error {code}",
})
{
    public int Code { get; } = code;
}

/// <summary>A Modbus line with one or more devices, over TCP or serial. Neighboring addresses are read in one request.</summary>
public sealed class ModbusConnection : PointConnection
{
    private const int MaxRegisters = 125, MaxBits = 2000;

    private readonly Func<CancellationToken, Task<Stream>> _open;
    private readonly bool _rtu;
    private static readonly PointReading Waiting = PointReading.Failed("Not read yet");

    private readonly Silence<byte> _silence = new();
    private readonly HashSet<(byte Unit, ModbusAddress Address)> _alone = [];
    private readonly SemaphoreSlim _line = new(1);
    private Stream? _stream;
    private ushort _transaction;

    /// <param name="open">Opens the line. Called again after an error.</param>
    /// <param name="rtu">The bytes of a serial line, with a checksum, instead of Modbus TCP.</param>
    public ModbusConnection(string name, Func<CancellationToken, Task<Stream>> open, bool rtu = false) : base(name) => (_open, _rtu) = (open, rtu);

    public byte Unit { get; init; } = 1;
    /// <summary>How long to wait for an answer.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(1);
    public int MaxGap { get; init; }

    public override object ParseAddress(string address)
    {
        var result = ModbusAddress.Parse(address);
        if (_rtu && (result.Unit ?? Unit) is 0 or > 247) throw new FormatException("On a serial line the unit has to be from 1 to 247.");
        return result;
    }

    private sealed record Item(int Index, ModbusAddress Address);

    public override async Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation)
    {
        var readings = new PointReading[addresses.Count];
        var units = addresses.Select((a, i) => new Item(i, (ModbusAddress)a)).GroupBy(i => i.Address.Unit ?? Unit).ToList();
        _silence.See(units.Select(u => u.Key));
        var answered = false;
        Exception? failure = null;
        foreach (var unit in units)
        {
            if (_silence.ErrorNow(unit.Key) is { } known)
            {
                foreach (var item in unit) readings[item.Index] = PointReading.Failed(known);
                continue;
            }
            foreach (var item in unit) readings[item.Index] = Waiting;
            try
            {
                foreach (var block in Blocks(unit.Key, unit)) await ReadBlockAsync(unit.Key, block, readings, cancellation).ConfigureAwait(false);
                answered = true;
                _silence.Remove(unit.Key);
            }
            catch (Exception e) when (e is IOException or TimeoutException or ModbusException && !cancellation.IsCancellationRequested)
            {
                failure = e;
                _silence.Add(unit.Key, e.Message);
                // What was read before the unit fell silent is a moment old, and good.
                foreach (var item in unit.Where(i => readings[i.Index] == Waiting)) readings[item.Index] = PointReading.Failed(e.Message);
            }
        }
        if (!answered && failure is not null) throw failure;
        return readings;
    }

    /// <summary>Puts neighbors together, within what one request may ask for.</summary>
    private IEnumerable<List<Item>> Blocks(byte unit, IEnumerable<Item> items)
    {
        foreach (var area in items.GroupBy(i => i.Address.Area))
        {
            var block = new List<Item>();
            var end = 0;
            foreach (var item in area.OrderBy(i => i.Address.Number))
            {
                var alone = _alone.Contains((unit, item.Address));
                var newEnd = Math.Max(end, item.Address.Number + item.Address.Length);
                if (block.Count > 0 && (alone || item.Address.Number > end + MaxGap || newEnd - block[0].Address.Number > (item.Address.IsRegister ? MaxRegisters : MaxBits)))
                {
                    yield return block;
                    block = [];
                    newEnd = item.Address.Number + item.Address.Length;
                }
                block.Add(item);
                end = newEnd;
                if (!alone) continue;
                yield return block;
                block = [];
                end = 0;
            }
            if (block.Count > 0) yield return block;
        }
    }

    private async Task ReadBlockAsync(byte unit, List<Item> block, PointReading[] readings, CancellationToken cancellation)
    {
        var start = block[0].Address.Number;
        var count = block.Max(i => i.Address.Number + i.Address.Length) - start;
        var registers = block[0].Address.IsRegister;
        var request = new byte[5];
        request[0] = block[0].Address.Area switch { ModbusArea.Coil => 1, ModbusArea.DiscreteInput => 2, ModbusArea.HoldingRegister => 3, _ => 4 };
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(1), (ushort)start);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(3), (ushort)count);
        byte[] answer;
        try
        {
            try { answer = await RequestAsync(unit, request, cancellation).ConfigureAwait(false); }
            // Reading again does no harm. The other end may only have closed a line that was idle.
            catch (Exception e) when (e is IOException or TimeoutException && !cancellation.IsCancellationRequested) { answer = await RequestAsync(unit, request, cancellation).ConfigureAwait(false); }
        }
        catch (ModbusException e) when (e.Code is not (10 or 11))
        {
            if (block.Count == 1)
            {
                readings[block[0].Index] = PointReading.Failed(e.Message);
                return;
            }
            // One wrong address must not take its neighbors along.
            foreach (var item in block)
            {
                if (e.Code == 2) _alone.Add((unit, item.Address));
                await ReadBlockAsync(unit, [item], readings, cancellation).ConfigureAwait(false);
            }
            return;
        }
        var size = registers ? count * 2 : (count + 7) / 8;
        if (answer.Length != size + 2 || answer[1] != size)
        {
            Close();
            throw new IOException($"Unit {unit} sent an answer of the wrong length.");
        }
        foreach (var item in block)
        {
            var at = item.Address.Number - start;
            readings[item.Index] = new(registers ? item.Address.Decode(answer.AsSpan(2 + at * 2)) : answer[2 + at / 8] >> at % 8 & 1);
        }
    }

    public override async Task WriteAsync(object address, double? value, CancellationToken cancellation)
    {
        var target = (ModbusAddress)address;
        if (value is not { } number) throw new NotSupportedException("Modbus cannot give back control. Write the old value instead.");
        byte[] request;
        switch (target.Area)
        {
            case ModbusArea.Coil:
                if (number is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(value), value, "A coil is 0 or 1.");
                request = [5, 0, 0, (byte)(number == 1 ? 0xFF : 0), 0];
                break;
            case ModbusArea.HoldingRegister:
                var registers = target.Encode(number);
                request = registers.Length == 2 ? [6, 0, 0, .. registers] : [16, 0, 0, 0, (byte)(registers.Length / 2), (byte)registers.Length, .. registers];
                break;
            default: throw new InvalidOperationException("Inputs cannot be written.");
        }
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(1), (ushort)target.Number);
        // Sent once: without an answer, only the user can say whether to try again.
        var answer = await RequestAsync(target.Unit ?? Unit, request, cancellation).ConfigureAwait(false);
        if (!answer.AsSpan().SequenceEqual(request.AsSpan(0, 5))) throw new IOException("The device confirmed something else than was written.");
    }

    public override void Close()
    {
        _stream?.Dispose();
        _stream = null;
    }

    /// <summary>
    /// Reads neighboring registers as they are, to look at them in a <c>UiRegisterViewer</c>. A <see cref="PointSource"/> may be reading from this connection at the same time.
    /// </summary>
    /// <param name="area"><see cref="ModbusArea.InputRegister"/> or <see cref="ModbusArea.HoldingRegister"/>.</param>
    /// <param name="start">The first, counted from 0.</param>
    /// <param name="count">Up to 1000. More than 125 take several requests.</param>
    /// <param name="unit">Null takes that of the connection.</param>
    /// <exception cref="ModbusException">The device refused. Many do when one of the registers does not exist: ask for fewer.</exception>
    /// <exception cref="TimeoutException">No answer came.</exception>
    public async Task<RegisterBlock> ReadRegistersAsync(ModbusArea area, int start, int count, byte? unit = null, CancellationToken cancellation = default)
    {
        if (area is not (ModbusArea.InputRegister or ModbusArea.HoldingRegister)) throw new ArgumentException("Only input and holding registers have 16 bits.", nameof(area));
        if (count is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(count), "From 1 to 1000 registers can be read.");
        if (start < 0 || start + count > 65536) throw new ArgumentOutOfRangeException(nameof(start), "Registers are from 0 to 65535.");
        var values = new List<ushort>(count);
        var request = new byte[5];
        request[0] = (byte)(area == ModbusArea.HoldingRegister ? 3 : 4);
        while (values.Count < count)
        {
            var part = Math.Min(count - values.Count, MaxRegisters);
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(1), (ushort)(start + values.Count));
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(3), (ushort)part);
            var answer = await RequestAsync(unit ?? Unit, request, cancellation).ConfigureAwait(false);
            if (answer.Length != part * 2 + 2 || answer[1] != part * 2) throw new IOException($"Unit {unit ?? Unit} sent an answer of the wrong length.");
            for (var i = 0; i < part; i++) values.Add(BinaryPrimitives.ReadUInt16BigEndian(answer.AsSpan(2 + i * 2)));
        }
        return new RegisterBlock(area, start, values) { Unit = unit };
    }

    // One question at a time: the answers on a line do not say what they are for.
    private async Task<byte[]> RequestAsync(byte unit, byte[] pdu, CancellationToken cancellation)
    {
        await _line.WaitAsync(cancellation).ConfigureAwait(false);
        try { return await AskAsync(unit, pdu, cancellation).ConfigureAwait(false); }
        finally { _line.Release(); }
    }

    private async Task<byte[]> AskAsync(byte unit, byte[] pdu, CancellationToken cancellation)
    {
        var started = Stopwatch.GetTimestamp();
        void Tell(string? error) => Report($"Unit {unit}", Stopwatch.GetElapsedTime(started), error);
        try
        {
            _stream ??= await _open(cancellation).ConfigureAwait(false);
            // Devices on a serial line tell messages apart by a short silence.
            if (_rtu) await Task.Delay(5, cancellation).ConfigureAwait(false);
            started = Stopwatch.GetTimestamp();
            var answer = await ExchangeAsync(_stream, unit, pdu, cancellation).WaitAsync(Timeout, cancellation).ConfigureAwait(false);
            if (answer[0] == (pdu[0] | 0x80))
            {
                var refusal = new ModbusException(answer[1]);
                Tell(refusal.Code is 10 or 11 ? refusal.Message : null); // those two are from a gateway, not from the device
                throw refusal;
            }
            if (answer[0] != pdu[0]) throw new IOException($"Unit {unit} answered another question.");
            Tell(null);
            return answer;
        }
        catch (Exception e) when (e is not ModbusException)
        {
            // A late answer would be taken for the next one. A new line has none.
            Close();
            var error = e is TimeoutException ? new TimeoutException($"Unit {unit} does not answer.") : e;
            if (!cancellation.IsCancellationRequested) Tell(error.Message);
            throw error;
        }
    }

    // When the time is up, closing the stream ends this too.
    private async Task<byte[]> ExchangeAsync(Stream stream, byte unit, byte[] pdu, CancellationToken cancellation)
    {
        if (_rtu)
        {
            byte[] frame = [unit, .. pdu, 0, 0];
            BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(frame.Length - 2), Checksum(frame.AsSpan(0, frame.Length - 2)));
            await stream.WriteAsync(frame, cancellation).ConfigureAwait(false);
            var head = await ReadAsync(3).ConfigureAwait(false);
            var rest = (head[1] & 0x80) != 0 ? 2 : head[1] <= 4 ? head[2] + 2 : 5;
            byte[] all = [.. head, .. await ReadAsync(rest).ConfigureAwait(false)];
            if (BinaryPrimitives.ReadUInt16LittleEndian(all.AsSpan(all.Length - 2)) != Checksum(all.AsSpan(0, all.Length - 2))) throw new IOException("An answer arrived damaged. Check the baud rate, parity and wiring.");
            return all[0] == unit ? all[1..^2] : throw new IOException($"Unit {all[0]} answered for unit {unit}.");
        }
        var transaction = ++_transaction;
        var message = new byte[7 + pdu.Length];
        BinaryPrimitives.WriteUInt16BigEndian(message, transaction);
        BinaryPrimitives.WriteUInt16BigEndian(message.AsSpan(4), (ushort)(pdu.Length + 1));
        message[6] = unit;
        pdu.CopyTo(message, 7);
        await stream.WriteAsync(message, cancellation).ConfigureAwait(false);
        while (true)
        {
            var head = await ReadAsync(7).ConfigureAwait(false);
            var length = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(4));
            if (BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(2)) != 0 || length is < 3 or > 254) throw new IOException("The answer is not Modbus TCP.");
            var body = await ReadAsync(length - 1).ConfigureAwait(false);
            if (BinaryPrimitives.ReadUInt16BigEndian(head) == transaction) return body;
        }

        async Task<byte[]> ReadAsync(int count)
        {
            var buffer = new byte[count];
            await stream.ReadExactlyAsync(buffer, cancellation).ConfigureAwait(false);
            return buffer;
        }
    }

    internal static ushort Checksum(ReadOnlySpan<byte> bytes)
    {
        ushort crc = 0xFFFF;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++) crc = (ushort)((crc & 1) != 0 ? crc >> 1 ^ 0xA001 : crc >> 1);
        }
        return crc;
    }
}
