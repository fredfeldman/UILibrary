using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace UILibrary.Data.Bacnet;

/// <summary>BACnet/IP: controllers on the network, and those behind a BACnet router.</summary>
public sealed record BacnetIpSettings(string Name) : ConnectionSettings(Name)
{
    /// <summary>The controller for addresses without a device: "192.168.1.30", or with a port "192.168.1.30:47809".</summary>
    public string? Host { get; init; }
    /// <summary>Hosts of devices by instance number. A device that is not listed is searched for with a broadcast.</summary>
    public IReadOnlyDictionary<int, string> Devices { get; init; } = new Dictionary<int, string>();
    /// <summary>Where to send the search. With several network adapters, give the broadcast address of the right one, such as "192.168.1.255".</summary>
    public string Broadcast { get; init; } = "255.255.255.255";
    /// <summary>UDP port of this computer. Null takes 47808 when devices have to be searched for, as they answer there, or else any free one.</summary>
    public int? LocalPort { get; init; }
    public double TimeoutSeconds { get; init; } = 1;
    /// <summary>Priority of what is written, from 3 (strong) to 16 (weak). At 16, the default, anything the controller decides itself wins.</summary>
    public int WritePriority { get; init; } = 16;

    public override PointConnection CreateConnection() => new BacnetConnection(this, PollInterval);
}

/// <summary>A device that answered a search.</summary>
/// <param name="Instance">Its number, for "device N" in an address.</param>
/// <param name="Address">Its IP address and port, and its place behind a router.</param>
public sealed record BacnetDevice(int Instance, string Address, int Vendor);

/// <summary>An object that a device lists.</summary>
/// <param name="Name">As the device calls it. Empty when it does not say.</param>
public sealed record BacnetObject(BacnetAddress Address, string Name)
{
    public string? Description { get; init; }
    /// <summary>Null when the device gives none, or one that this library does not know.</summary>
    public string? Unit { get; init; }
    /// <summary>Names of the states of a binary or multi-state object.</summary>
    public IReadOnlyDictionary<int, string>? States { get; init; }
    /// <summary>Whether a point can read it. A device also lists schedules, files, and itself.</summary>
    public bool HasValue => Address.HasValue;

    /// <summary>A point for this object. Give it another name when several devices use the same one.</summary>
    public PointDefinition ToPoint(string connection, string? name = null)
    {
        var address = Address.ToText();
        return new(name ?? (Name.Length > 0 ? Name : address), connection, address) { Description = Description, Unit = Unit, States = States };
    }
}

/// <summary>Reads and writes BACnet/IP devices as a client. It asks for values in every round and does not subscribe to changes.</summary>
public sealed class BacnetConnection : PointConnection
{
    private const int DefaultPort = 47808, Attempts = 3;

    private sealed record Place(IPEndPoint Router, int Network, string Mac)
    {
        public override string ToString() => Router + (Network == 0 ? "" : $", network {Network}, address {Mac}");
    }

    private sealed class Device(Place place)
    {
        public Place Place { get; } = place;
        /// <summary>What a report calls it.</summary>
        public string Name { get; set; } = "";
        public int Vendor { get; init; }
        // Objects to ask for at once. An answer has at most 32 bytes for each.
        public int Batch { get; set; } = 25;
        public bool OneByOne { get; set; }
    }

    private sealed class Refused(int kind, int reason, string message) : InvalidOperationException(message)
    {
        public int Kind { get; } = kind;
        public int Reason { get; } = reason;
    }

    private readonly BacnetIpSettings _settings;
    private readonly TimeSpan _timeout;
    private readonly Dictionary<int, Device> _devices = []; // -1 is the host
    private readonly Silence<int> _silence = new();
    private readonly byte[] _buffer = new byte[65536];
    private Socket? _socket;
    private bool _onSearchPort;
    private byte _invoke;

    internal BacnetConnection(BacnetIpSettings settings, TimeSpan pollInterval) : base(settings.Name)
    {
        if (settings.WritePriority is < 3 or > 16) throw new ArgumentException($"Connection \"{Name}\": writePriority has to be from 3 to 16. 1 and 2 are for life safety.");
        if (settings.TimeoutSeconds is not (> 0 and <= 60)) throw new ArgumentException($"Connection \"{Name}\": timeoutSeconds has to be from 0 to 60.");
        (_settings, _timeout, PollInterval) = (settings, TimeSpan.FromSeconds(settings.TimeoutSeconds), pollInterval);
    }

    public override object ParseAddress(string address)
    {
        var result = BacnetAddress.Parse(address);
        return result.Device is null && _settings.Host is null ? throw new FormatException($"\"{address}\" needs a device, such as \"device 1001 {address}\", because the connection has no host.") : result;
    }

    /// <summary>Asks all devices on the network to report, and collects the answers. Do not call it while a source reads this connection.</summary>
    public async Task<IReadOnlyList<BacnetDevice>> FindDevicesAsync(TimeSpan wait, CancellationToken cancellation = default)
    {
        var found = new Dictionary<int, Device>();
        await SearchAsync(null, found, wait, cancellation).ConfigureAwait(false);
        return [.. found.OrderBy(f => f.Key).Select(f => new BacnetDevice(f.Key, f.Value.Place.ToString(), f.Value.Vendor))];
    }

    /// <summary>
    /// Lists what a device has, with the names and units that it gives, so that its points need not be typed. This can take some seconds.
    /// Do not call it while a source reads this connection.
    /// </summary>
    /// <param name="device">Instance number of the device. Null takes the connection's host.</param>
    /// <exception cref="TimeoutException">The device does not answer.</exception>
    /// <exception cref="InvalidOperationException">The device refused.</exception>
    public async Task<IReadOnlyList<BacnetObject>> ListObjectsAsync(int? device = null, CancellationToken cancellation = default)
    {
        if (device is null && _settings.Host is null) throw new ArgumentException("Give the number of the device, because the connection has no host.", nameof(device));
        if (device is < 0 or > 4194302) throw new ArgumentOutOfRangeException(nameof(device), device, "The number of a device is from 0 to 4194302.");
        var place = await FindAsync(device ?? -1, cancellation).ConfigureAwait(false);
        var ids = await ListIdsAsync(place, 8u << 22 | (uint)(device ?? AnyInstance), cancellation).ConfigureAwait(false);
        var texts = await ReadTextsAsync(place, [.. ids.Select(id => (id, Properties(id)))], cancellation).ConfigureAwait(false);
        return [.. ids.Select(id => Describe(id))];

        static int[] Properties(uint id) => (id >> 22) switch
        {
            0 or 1 or 2 or 23 or 45 or 46 or 48 => [ObjectName, Description, Units],
            3 or 4 or 5 => [ObjectName, Description, InactiveText, ActiveText],
            13 or 14 or 19 => [ObjectName, Description, StateText],
            _ => [ObjectName, Description],
        };

        BacnetObject Describe(uint id)
        {
            string? Text(int property) => texts.GetValueOrDefault((id, property))?.OfType<string>().FirstOrDefault() is { Length: > 0 } text ? text : null;
            Dictionary<int, string> states = [];
            if (Text(InactiveText) is { } off) states[0] = off;
            if (Text(ActiveText) is { } on) states[1] = on;
            var number = 0;
            foreach (var state in texts.GetValueOrDefault((id, StateText))?.OfType<string>() ?? [])
                if (++number > 0 && state.Length > 0) states[number] = state;
            return new(new BacnetAddress((int)(id >> 22), (int)(id & 0x3FFFFF)) { Device = device }, Text(ObjectName) ?? "")
            {
                Description = Text(Description), States = states.Count > 0 ? states : null,
                Unit = texts.GetValueOrDefault((id, Units))?.OfType<uint>().Select(u => BacnetUnits.Text((int)u)).FirstOrDefault(),
            };
        }
    }

    // Any device takes the highest number for its own.
    private const int AnyInstance = 0x3FFFFF, ObjectList = 76, ObjectName = 77, Description = 28, Units = 117, StateText = 110, ActiveText = 4, InactiveText = 46, MostObjects = 50_000;

    private async Task<List<uint>> ListIdsAsync(Device device, uint deviceId, CancellationToken cancellation)
    {
        async Task<List<object>> Ask(Func<byte, byte[]> request) =>
            BacnetRequests.Answer((await RequestAsync(device, request, cancellation).ConfigureAwait(false))!, null, ObjectList).Contents(3);

        List<object> list;
        try { list = await Ask(invoke => BacnetRequests.Read(invoke, deviceId, ObjectList)).ConfigureAwait(false); }
        catch (Refused e) when (e.Kind is 6 or 7)
        {
            // Too long for one answer. Then one after the other.
            var count = (await Ask(invoke => BacnetRequests.ReadPart(invoke, deviceId, ObjectList, 0)).ConfigureAwait(false)).OfType<uint>().FirstOrDefault();
            if (count > MostObjects) throw new InvalidDataException($"The device says that it has {count} objects.");
            list = [];
            for (var i = 1; i <= count; i++)
                try { list.AddRange(await Ask(invoke => BacnetRequests.ReadPart(invoke, deviceId, ObjectList, i)).ConfigureAwait(false)); }
                catch (Refused gone) when (gone.Kind == 5) { break; } // it has become shorter
        }
        return [.. list.OfType<BacnetObjectId>().Select(o => o.Id).Distinct()];
    }

    /// <summary>Texts and numbers of several properties. What a device does not have is missing.</summary>
    private async Task<Dictionary<(uint, int), List<object>>> ReadTextsAsync(Device device, List<(uint Id, int[] Properties)> objects, CancellationToken cancellation)
    {
        var values = new Dictionary<(uint, int), List<object>>();
        var batch = 10;
        var oneByOne = device.OneByOne;
        for (var i = 0; i < objects.Count;)
        {
            var part = objects.Skip(i).Take(oneByOne ? 1 : batch).ToList();
            if (!oneByOne)
                try
                {
                    var answer = await RequestAsync(device, invoke => BacnetRequests.ReadMany(invoke, part), cancellation).ConfigureAwait(false);
                    foreach (var (key, value) in BacnetRequests.ParseMany(answer!, r => r.Contents(4), _ => [])) values[key] = value;
                    i += part.Count;
                    continue;
                }
                catch (Refused e) when (e.Kind == 7 && part.Count > 1) { batch = part.Count / 2; continue; }
                catch (Refused e) { oneByOne = e.Kind != 7; } // 7 is only that this one object has too much text
            foreach (var property in part[0].Properties)
                try
                {
                    var answer = await RequestAsync(device, invoke => BacnetRequests.Read(invoke, part[0].Id, property), cancellation).ConfigureAwait(false);
                    values[(part[0].Id, property)] = BacnetRequests.Answer(answer!, part[0].Id, property).Contents(3);
                }
                catch (Refused) { }
            i++;
        }
        return values;
    }

    public override void Close()
    {
        _socket?.Dispose();
        _socket = null;
        _devices.Clear();
        _silence.Clear();
    }

    public override async Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation)
    {
        var readings = new PointReading[addresses.Count];
        var groups = addresses.Select((a, i) => (Index: i, Address: (BacnetAddress)a)).GroupBy(a => a.Address.Device ?? -1).ToList();
        _silence.See(groups.Select(g => g.Key));
        var answered = false;
        Exception? failure = null;
        foreach (var group in groups)
        {
            string? error = _silence.ErrorNow(group.Key);
            if (error is null)
            {
                try
                {
                    var values = await ReadDeviceAsync(await FindAsync(group.Key, cancellation).ConfigureAwait(false), [.. group.Select(g => g.Address).Distinct()], cancellation).ConfigureAwait(false);
                    foreach (var (index, address) in group) readings[index] = Combine(values, address);
                    answered = true;
                    _silence.Remove(group.Key);
                    continue;
                }
                catch (Exception e) when (e is TimeoutException or InvalidDataException or Refused && !cancellation.IsCancellationRequested)
                {
                    failure = e;
                    error = e.Message;
                    _silence.Add(group.Key, error);
                    _devices.Remove(group.Key); // it may have another address now
                }
            }
            foreach (var (index, _) in group) readings[index] = PointReading.Failed(error);
        }
        if (!answered && failure is not null) throw failure;
        return readings;
    }

    private static PointReading Combine(Dictionary<(uint, int), PointReading> values, BacnetAddress address)
    {
        if (!values.TryGetValue((address.ObjectId, address.Property), out var value)) return PointReading.Failed("The device left this value out");
        // Bit 2 is "fault": the device itself does not trust the value.
        return value.Error is null && address.Property == BacnetAddress.PresentValue && values.TryGetValue((address.ObjectId, BacnetAddress.StatusFlags), out var flags)
            && flags.Error is null && ((int)flags.Value & 4) != 0 ? PointReading.Failed("The device reports a fault at this value") : value;
    }

    private async Task<Dictionary<(uint, int), PointReading>> ReadDeviceAsync(Device device, List<BacnetAddress> addresses, CancellationToken cancellation)
    {
        var values = new Dictionary<(uint, int), PointReading>();
        var objects = addresses.GroupBy(a => a.ObjectId).Select(o => (o.Key, o.SelectMany(a => a.Property == BacnetAddress.PresentValue
            ? new[] { a.Property, BacnetAddress.StatusFlags } : [a.Property]).Distinct().ToArray())).ToList();
        for (var i = 0; i < objects.Count && !device.OneByOne;)
        {
            var part = objects.Skip(i).Take(device.Batch).ToList();
            try
            {
                var answer = await RequestAsync(device, invoke => BacnetRequests.ReadMany(invoke, part), cancellation).ConfigureAwait(false);
                foreach (var (key, value) in BacnetRequests.ParseMany(answer!)) values[key] = value;
                i += part.Count;
            }
            // Too much for one answer: ask for less. A device that cannot do it at all gets single questions.
            catch (Refused e) when (e.Kind == 7 && part.Count > 1) { device.Batch = part.Count / 2; }
            catch (Refused) { device.OneByOne = true; }
        }
        foreach (var (id, properties) in device.OneByOne ? objects : [])
            foreach (var property in properties.Where(p => !values.ContainsKey((id, p))))
                try
                {
                    var answer = await RequestAsync(device, invoke => BacnetRequests.Read(invoke, id, property), cancellation).ConfigureAwait(false);
                    values[(id, property)] = BacnetRequests.ParseOne(answer!, id, property);
                }
                catch (Refused e) { values[(id, property)] = PointReading.Failed(e.Message); }
        return values;
    }

    public override async Task WriteAsync(object address, double? value, CancellationToken cancellation)
    {
        var target = (BacnetAddress)address;
        if (target.Property != BacnetAddress.PresentValue) throw new InvalidOperationException("Only the present value can be written.");
        _ = BacnetRequests.Write(0, target, value, _settings.WritePriority); // finds a wrong value before anything is sent
        var device = await FindAsync(target.Device ?? -1, cancellation).ConfigureAwait(false);
        await RequestAsync(device, invoke => BacnetRequests.Write(invoke, target, value, _settings.WritePriority), cancellation).ConfigureAwait(false);
    }

    private async Task<Device> FindAsync(int instance, CancellationToken cancellation)
    {
        var name = instance == -1 ? _settings.Host! : $"Device {instance}";
        var started = Stopwatch.GetTimestamp();
        try
        {
            var device = await LookUpAsync(instance, cancellation).ConfigureAwait(false);
            device.Name = name;
            return device;
        }
        catch (TimeoutException e)
        {
            Report(name, Stopwatch.GetElapsedTime(started), e.Message);
            throw;
        }
    }

    private async Task<Device> LookUpAsync(int instance, CancellationToken cancellation)
    {
        if (_devices.TryGetValue(instance, out var known)) return known;
        if ((instance == -1 ? _settings.Host : _settings.Devices.GetValueOrDefault(instance)) is { } host) return _devices[instance] = new Device(new(await ResolveAsync(host, cancellation).ConfigureAwait(false), 0, ""));
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await SearchAsync(instance, _devices, _timeout, cancellation).ConfigureAwait(false);
            if (_devices.TryGetValue(instance, out var found)) return found;
        }
        throw new TimeoutException($"BACnet device {instance} was not found.");
    }

    private static async Task<IPEndPoint> ResolveAsync(string host, CancellationToken cancellation)
    {
        var parts = host.Split(':');
        var port = DefaultPort;
        if (parts.Length > 2 || parts.Length == 2 && !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out port)) throw new InvalidDataException($"\"{host}\" is no host.");
        if (IPAddress.TryParse(parts[0], out var address)) return new(address, port);
        try { return new((await Dns.GetHostAddressesAsync(parts[0], AddressFamily.InterNetwork, cancellation).ConfigureAwait(false))[0], port); }
        catch (Exception e) when (e is SocketException or IndexOutOfRangeException) { throw new TimeoutException($"There is no host named {parts[0]}.", e); }
    }

    private Socket OpenSocket(bool toSearch)
    {
        if (_socket is not null && (!toSearch || _onSearchPort)) return _socket;
        _socket?.Dispose();
        _socket = null;
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true };
        var port = _settings.LocalPort ?? (toSearch ? DefaultPort : 0);
        try
        {
            // Without this, one unreachable device would end the reception from all others.
            if (OperatingSystem.IsWindows()) socket.IOControl(-1744830452, [0, 0, 0, 0], null);
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
        }
        catch (SocketException e)
        {
            socket.Dispose();
            throw new IOException($"UDP port {port} is not free. Another BACnet program may be running. {e.Message}", e);
        }
        (_socket, _onSearchPort) = (socket, toSearch || _settings.LocalPort is not null);
        return socket;
    }

    private async Task SearchAsync(int? instance, Dictionary<int, Device> found, TimeSpan wait, CancellationToken cancellation)
    {
        var socket = OpenSocket(toSearch: true);
        var target = await ResolveAsync(_settings.Broadcast, cancellation).ConfigureAwait(false);
        // To every network that routers know.
        byte[] message = [0x01, 0x20, 0xFF, 0xFF, 0x00, 0xFF, .. BacnetRequests.WhoIs(instance)];
        await SendAsync(socket, 0x0B, message, target, cancellation).ConfigureAwait(false);
        await ReceiveAsync(socket, wait, (place, apdu) =>
        {
            if (apdu.Length < 2 || apdu.Span[0] >> 4 != 1 || apdu.Span[1] != 0) return false; // only "I am"
            var reader = new BacnetReader(apdu[2..]);
            uint Number() => BacnetReader.Unsigned(reader.Take(reader.Tag().Length));
            var (id, most, _, vendor) = (Number(), Number(), Number(), Number());
            if (id >> 22 != 8) return false;
            var number = (int)(id & 0x3FFFFF);
            if (instance is null || number == instance) found[number] = new Device(place) { Vendor = (int)vendor, Batch = Math.Clamp(((int)Math.Min(most, 1476) - 20) / 32, 1, 25) };
            return number == instance;
        }, cancellation).ConfigureAwait(false);
    }

    /// <summary>Sends a request until it is answered. Returns the data of the answer, or null for a plain confirmation.</summary>
    private async Task<BacnetReader?> RequestAsync(Device device, Func<byte, byte[]> request, CancellationToken cancellation)
    {
        var place = device.Place;
        var socket = OpenSocket(toSearch: false);
        var invoke = ++_invoke;
        byte[] npdu = place.Network == 0 ? [0x01, 0x04]
            : [0x01, 0x24, (byte)(place.Network >> 8), (byte)place.Network, (byte)(place.Mac.Length / 2), .. Convert.FromHexString(place.Mac), 0xFF];
        byte[] message = [.. npdu, .. request(invoke)];
        BacnetReader? answer = null;
        Refused? refused = null;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var started = Stopwatch.GetTimestamp();
            await SendAsync(socket, 0x0A, message, place.Router, cancellation).ConfigureAwait(false);
            if (await ReceiveAsync(socket, _timeout, (from, apdu) =>
            {
                if (from != place || apdu.Length < 3) return false;
                var kind = apdu.Span[0] >> 4;
                if (kind is < 2 or > 7 or 4 || apdu.Span[1] != invoke) return false;
                switch (kind)
                {
                    case 3 when (apdu.Span[0] & 8) != 0: refused = new(7, 4, "The answer comes in several parts, which is not supported"); break;
                    case 3: answer = new(apdu[3..]); break;
                    case 5: refused = new(5, 0, new BacnetReader(apdu[3..]).Error()); break;
                    case 6: refused = new(6, apdu.Span[2], $"The device rejected the request (BACnet reason {apdu.Span[2]})"); break;
                    case 7: refused = new(7, apdu.Span[2], $"The device aborted the request (BACnet reason {apdu.Span[2]})"); break;
                }
                return true;
            }, cancellation).ConfigureAwait(false))
            {
                Report(device.Name, Stopwatch.GetElapsedTime(started));
                return refused is null ? answer : throw refused;
            }
            Report(device.Name, Stopwatch.GetElapsedTime(started), "The device does not answer");
        }
        throw new TimeoutException($"BACnet device at {place} does not answer.");
    }

    private static async Task SendAsync(Socket socket, byte function, byte[] npdu, IPEndPoint target, CancellationToken cancellation)
    {
        byte[] packet = [0x81, function, 0, 0, .. npdu];
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(2), (ushort)packet.Length);
        try { await socket.SendToAsync(packet, SocketFlags.None, target, cancellation).ConfigureAwait(false); }
        catch (SocketException e) { throw new TimeoutException($"Cannot send to {target}. {e.Message}", e); }
    }

    /// <summary>Hands each message to the function until it returns true, or false when the time is up.</summary>
    private async Task<bool> ReceiveAsync(Socket socket, TimeSpan wait, Func<Place, ReadOnlyMemory<byte>, bool> take, CancellationToken cancellation)
    {
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        end.CancelAfter(wait);
        try
        {
            while (true)
            {
                // More than any BACnet message, so that a longer one is no error.
                var received = await socket.ReceiveFromAsync(_buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), end.Token).ConfigureAwait(false);
                try
                {
                    if (Unpack(_buffer.AsMemory(0, received.ReceivedBytes), (IPEndPoint)received.RemoteEndPoint) is var (place, apdu) && take(place, apdu.ToArray())) return true;
                }
                catch (InvalidDataException) { } // anybody can send anything to this port
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { return false; }
        catch (SocketException e)
        {
            // A new socket next time, such as after the network was away.
            _socket?.Dispose();
            _socket = null;
            throw new IOException(e.Message, e);
        }
    }

    /// <summary>Takes the network parts off a message. Null when it is not for an application.</summary>
    private static (Place, ReadOnlyMemory<byte>)? Unpack(ReadOnlyMemory<byte> packet, IPEndPoint from)
    {
        var reader = new BacnetReader(packet);
        if (reader.Byte() != 0x81) return null;
        var function = reader.Byte();
        if (reader.UInt16() != packet.Length) return null;
        var used = 4;
        if (function == 0x04) // passed on by a broadcast device, for this address
        {
            from = new(new IPAddress(reader.Take(4)), reader.UInt16());
            used += 6;
        }
        else if (function is not (0x0A or 0x0B)) return null;
        if (reader.Byte() != 1) return null;
        var control = reader.Byte();
        used += 2;
        if ((control & 0x80) != 0) return null;
        var (network, mac) = (0, "");
        if ((control & 0x20) != 0)
        {
            reader.UInt16();
            var length = reader.Byte();
            reader.Take(length);
            used += 3 + length;
        }
        if ((control & 0x08) != 0)
        {
            network = reader.UInt16();
            var length = reader.Byte();
            mac = Convert.ToHexString(reader.Take(length));
            used += 3 + length;
        }
        if ((control & 0x20) != 0) { reader.Byte(); used++; }
        return (new Place(from, network, mac), packet[used..]);
    }
}
