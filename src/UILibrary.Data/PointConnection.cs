using System.ComponentModel;

namespace UILibrary.Data;

/// <summary>What a connection read for one point: a value, or the reason there is none.</summary>
public readonly record struct PointReading(double Value, string? Error = null)
{
    public static PointReading Failed(string error) => new(double.NaN, error);
}

/// <summary>A way to reach values, such as a Modbus line or a BACnet network. Derive from it to add another protocol.</summary>
/// <remarks>A <see cref="PointSource"/> never makes two calls at the same time, and makes them on a background thread.</remarks>
public abstract class PointConnection(string name)
{
    public string Name { get; } = name;

    /// <summary>Time from the start of one round of reading to the next, for points without a <see cref="PointDefinition.PollSeconds"/> of their own.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Turns the text of an address into what <see cref="ReadAsync"/> gets.</summary>
    /// <exception cref="FormatException">The text is no address here. The message says what is wrong.</exception>
    public abstract object ParseAddress(string address);

    /// <summary>Reads addresses made by <see cref="ParseAddress"/>. Returns one reading for each, in the same order. Throws when nothing can be reached.</summary>
    /// <remarks>Gets only the points whose turn it is, so not always the same ones.</remarks>
    public abstract Task<IReadOnlyList<PointReading>> ReadAsync(IReadOnlyList<object> addresses, CancellationToken cancellation);

    /// <summary>Writes a value, or null to give back control where the protocol knows that. Returns once the device has confirmed it.</summary>
    public virtual Task WriteAsync(object address, double? value, CancellationToken cancellation) =>
        throw new NotSupportedException($"{Name} only reads.");

    /// <summary>Lets go of ports and sockets. A later read opens them again.</summary>
    public virtual void Close() { }
}

/// <summary>Whether a connection works, to show or to raise an alarm.</summary>
public sealed class ConnectionStatus : INotifyPropertyChanged
{
    internal ConnectionStatus(PointConnection connection) => Connection = connection;

    public PointConnection Connection { get; }
    public string Name => Connection.Name;
    /// <summary>The last round of reading reached something. Single points can still have an error of their own.</summary>
    public bool IsConnected { get; private set; }
    /// <summary>Why nothing can be reached, or null.</summary>
    public string? Error { get; private set; }
    public string StateText { get; private set; } = "Not started";

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Set(bool connected, string? error, string text)
    {
        if ((connected, error, text) == (IsConnected, Error, StateText)) return;
        (IsConnected, Error, StateText) = (connected, error, text);
        PropertyChanged?.Invoke(this, new(null));
    }
}

/// <summary>Remembers which devices do not answer, so that one that is off does not hold up the others in every round.</summary>
internal sealed class Silence<T> where T : notnull
{
    private readonly Dictionary<T, (int Times, long Until, string Error)> _silent = [];
    private readonly HashSet<T> _seen = [];

    /// <summary>Why not to ask a device now, or null. A device that is the only one on its connection is always asked, as the source itself waits longer and longer.</summary>
    /// <remarks>A round may have the points of one device only, so all that were ever asked for count.</remarks>
    public string? ErrorNow(T device) => _seen.Count > 1 && _silent.TryGetValue(device, out var s) && Environment.TickCount64 < s.Until ? s.Error : null;

    public void See(IEnumerable<T> devices) => _seen.UnionWith(devices);

    public void Add(T device, string error)
    {
        var times = Math.Min(_silent.TryGetValue(device, out var s) ? s.Times + 1 : 1, 5);
        _silent[device] = (times, Environment.TickCount64 + Math.Min(1000 << times, 30_000), error);
    }

    public void Remove(T device) => _silent.Remove(device);
    public void Clear() => _silent.Clear();
}
