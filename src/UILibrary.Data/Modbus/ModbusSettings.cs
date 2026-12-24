using System.IO.Ports;
using System.Net.Sockets;

namespace UILibrary.Data.Modbus;

/// <summary>Modbus TCP, or a gateway to a serial line.</summary>
public sealed record ModbusTcpSettings(string Name, string Host) : ConnectionSettings(Name)
{
    public int Port { get; init; } = 502;
    /// <summary>The device for addresses without a unit. Behind a gateway, the number of the device on the serial line.</summary>
    public byte Unit { get; init; } = 1;
    /// <summary>For a gateway that passes the serial bytes on as they are, instead of speaking Modbus TCP.</summary>
    public bool Rtu { get; init; }
    public double TimeoutSeconds { get; init; } = 1;
    /// <summary>Registers nobody asked for that may be read along to save a request. Some devices refuse to read registers they do not have, so it is 0.</summary>
    public int MaxGap { get; init; }

    public override PointConnection CreateConnection() => new ModbusConnection(Name, OpenAsync, Rtu)
        { Unit = Unit, Timeout = TimeSpan.FromSeconds(TimeoutSeconds), MaxGap = MaxGap, PollInterval = PollInterval };

    private async Task<Stream> OpenAsync(CancellationToken cancellation)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(Host, Port, cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(3), cancellation).ConfigureAwait(false);
            return client.GetStream(); // closes the client with it
        }
        catch (Exception e)
        {
            client.Dispose();
            throw e is TimeoutException or SocketException ? new IOException($"Cannot reach {Host}:{Port}. {e.Message}", e) : e;
        }
    }
}

/// <summary>Modbus RTU on a serial port, such as a USB to RS-485 converter.</summary>
public sealed record ModbusRtuSettings(string Name, string Port) : ConnectionSettings(Name)
{
    public int Baud { get; init; } = 19200;
    public Parity Parity { get; init; } = Parity.Even;
    /// <summary>1 or 2. Modbus asks for 2 without parity, but many devices use 1.</summary>
    public int StopBits { get; init; } = 1;
    /// <summary>The device for addresses without a unit.</summary>
    public byte Unit { get; init; } = 1;
    public double TimeoutSeconds { get; init; } = 1;
    /// <summary>As in <see cref="ModbusTcpSettings.MaxGap"/>.</summary>
    public int MaxGap { get; init; }

    public override PointConnection CreateConnection() => new ModbusConnection(Name, Open, rtu: true)
        { Unit = Unit, Timeout = TimeSpan.FromSeconds(TimeoutSeconds), MaxGap = MaxGap, PollInterval = PollInterval };

    private Task<Stream> Open(CancellationToken cancellation)
    {
        var port = new SerialPort(Port, Baud, Parity, 8, StopBits == 2 ? System.IO.Ports.StopBits.Two : System.IO.Ports.StopBits.One);
        try
        {
            port.Open();
            port.DiscardInBuffer();
            return Task.FromResult(port.BaseStream); // closes the port with it
        }
        catch (Exception e)
        {
            port.Dispose();
            throw new IOException($"Cannot open {Port}. {e.Message}", e);
        }
    }
}
