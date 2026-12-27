using System.Collections.ObjectModel;
using System.Diagnostics;

namespace UILibrary.Data;

/// <summary>Points of a connection that were read, or could not be, at one time.</summary>
public sealed class PointsUpdatedEventArgs(IReadOnlyList<DataPoint> points, DateTime time) : EventArgs
{
    public IReadOnlyList<DataPoint> Points { get; } = points;
    public DateTime Time { get; } = time;
}

/// <summary>
/// The common source of live values. It holds named points from any number of connections, reads them in the background
/// and keeps them up to date, so that a component needs only a name and never knows the protocol.
/// </summary>
/// <remarks>Make it and use it on the user interface thread: values change and events are raised there.</remarks>
public sealed class PointSource : IAsyncDisposable
{
    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(30);

    private sealed class Link(PointConnection connection)
    {
        public PointConnection Connection { get; } = connection;
        public ConnectionStatus Status { get; } = new(connection);
        public SemaphoreSlim Busy { get; } = new(1);
        // Replaced as a whole, as the background reads it.
        public volatile DataPoint[] Points = [];
    }

    private readonly SynchronizationContext _context;
    private readonly Lock _update = new();
    private readonly Dictionary<string, Link> _links = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DataPoint> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly ObservableCollection<DataPoint> _points = [];
    private readonly ObservableCollection<ConnectionStatus> _connections = [];
    private readonly List<Task> _loops = [];
    private CancellationTokenSource? _stop;

    /// <param name="context">Where values change. Null takes the current one, which is the user interface thread in an app with a window.</param>
    public PointSource(SynchronizationContext? context = null)
    {
        _context = context ?? SynchronizationContext.Current ?? new SynchronizationContext();
        Points = new(_points);
        Connections = new(_connections);
    }

    /// <summary>Every point, in the order they were added. A table can show it.</summary>
    public ReadOnlyObservableCollection<DataPoint> Points { get; }
    public ReadOnlyObservableCollection<ConnectionStatus> Connections { get; }
    public bool IsRunning => _stop is not null;

    /// <exception cref="KeyNotFoundException">There is no point with this name.</exception>
    public DataPoint this[string name] => Find(name) ?? throw new KeyNotFoundException($"There is no point named \"{name}\".");
    public DataPoint? Find(string name) => _byName.GetValueOrDefault(name);

    /// <summary>Raised after each round of a connection with the points that were read in it, also when no value changed, so that a trend gets regular readings.</summary>
    public event EventHandler<PointsUpdatedEventArgs>? Updated;

    public ConnectionStatus AddConnection(PointConnection connection)
    {
        var link = new Link(connection);
        if (!_links.TryAdd(connection.Name, link)) throw new ArgumentException($"There already is a connection named \"{connection.Name}\".");
        _connections.Add(link.Status);
        if (_stop is { } stop) Begin(link, stop.Token);
        return link.Status;
    }

    /// <summary>Adds a point. Its connection has to be there already.</summary>
    /// <exception cref="ArgumentException">The name is taken, the connection is missing, or the address is wrong.</exception>
    public DataPoint AddPoint(PointDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.Name);
        if (!_links.TryGetValue(definition.Connection, out var link)) throw new ArgumentException($"Point \"{definition.Name}\": there is no connection named \"{definition.Connection}\".");
        if (_byName.ContainsKey(definition.Name)) throw new ArgumentException($"There already is a point named \"{definition.Name}\".");
        if (definition.Scale == 0 || !double.IsFinite(definition.Scale) || !double.IsFinite(definition.Offset)) throw new ArgumentException($"Point \"{definition.Name}\": the scale cannot be {definition.Scale}.");
        if (definition.PollSeconds is not (null or >= 0.05 and <= 86400)) throw new ArgumentException($"Point \"{definition.Name}\": pollSeconds must be from 0.05 to 86400.");
        object target;
        try { target = link.Connection.ParseAddress(definition.Address); }
        catch (FormatException e) { throw new ArgumentException($"Point \"{definition.Name}\": {e.Message}", e); }
        var point = new DataPoint(definition, target);
        _byName.Add(definition.Name, point);
        link.Points = [.. link.Points, point];
        _points.Add(point);
        return point;
    }

    /// <summary>Starts reading in the background. A connection that fails is tried again, after longer and longer pauses of up to 30 seconds.</summary>
    public void Start()
    {
        if (_stop is not null) return;
        _stop = new CancellationTokenSource();
        foreach (var link in _links.Values) Begin(link, _stop.Token);
    }

    private void Begin(Link link, CancellationToken stop)
    {
        link.Status.Set(false, null, "Connecting");
        _loops.Add(Task.Run(() => PollAsync(link, stop), CancellationToken.None));
    }

    /// <summary>Stops reading and closes the connections. The points lose their signal.</summary>
    public async Task StopAsync()
    {
        if (_stop is not { } stop) return;
        _stop = null;
        var loops = _loops.ToArray();
        _loops.Clear();
        await stop.CancelAsync();
        await Task.WhenAll(loops);
        var now = DateTime.Now;
        foreach (var link in _links.Values)
        {
            await link.Busy.WaitAsync(); // a write may still be under way
            try { link.Connection.Close(); }
            finally { link.Busy.Release(); }
            if (_stop is not null) continue; // started again meanwhile
            link.Status.Set(false, null, "Stopped");
            foreach (var point in link.Points) point.Set(PointReading.Failed("Reading is stopped"), now);
            Updated?.Invoke(this, new(link.Points, now));
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    /// <summary>
    /// Writes a value, and returns once the device has confirmed it. The point itself changes with the next reading.
    /// This acts on real equipment: ask the operator first, and leave limits and interlocks to the controller.
    /// </summary>
    /// <exception cref="InvalidOperationException">The point is not <see cref="PointDefinition.Writable"/>, or the device refused.</exception>
    /// <exception cref="TimeoutException">No answer came. The device may or may not have taken the value.</exception>
    public Task WriteAsync(DataPoint point, double value, CancellationToken cancellation = default)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), value, "Only a number can be written.");
        return Send(point, (value - point.Definition.Offset) / point.Definition.Scale, cancellation);
    }

    /// <summary>Takes back what <see cref="WriteAsync"/> wrote, so that the device's own logic decides again. Only BACnet has this.</summary>
    public Task ReleaseAsync(DataPoint point, CancellationToken cancellation = default) => Send(point, null, cancellation);

    private async Task Send(DataPoint point, double? raw, CancellationToken cancellation)
    {
        if (Find(point.Name) != point) throw new ArgumentException($"\"{point.Name}\" is not a point of this source.");
        if (!point.Definition.Writable) throw new InvalidOperationException($"\"{point.Name}\" is read-only.");
        var link = _links[point.Definition.Connection];
        await link.Busy.WaitAsync(cancellation);
        try { await Task.Run(() => link.Connection.WriteAsync(point.Target, raw, cancellation), CancellationToken.None); }
        finally
        {
            point.ReadSoon = true; // also after an error, as the device may have taken it
            link.Busy.Release();
        }
    }

    private async Task PollAsync(Link link, CancellationToken stop)
    {
        var clock = Stopwatch.StartNew();
        var turns = new Dictionary<DataPoint, (TimeSpan Due, bool Failed)>(); // a point that is not in it is due
        var normal = link.Connection.PollInterval;
        var failures = 0;
        try
        {
            while (true)
            {
                var started = clock.Elapsed;
                var all = link.Points;
                var round = all.Aggregate(normal, (least, p) => Interval(p) < least ? Interval(p) : least);
                // To the nearest round, so that points are read together, and neighbors in one request.
                var points = Array.FindAll(all, p => p.ReadSoon || !turns.TryGetValue(p, out var turn) || turn.Due <= started + round / 2);
                string? error = null;
                if (points.Length > 0 || all.Length == 0)
                {
                    (var readings, error) = await ReadAsync(link, points, stop).ConfigureAwait(false);
                    if (error is not null && points.Length < all.Length)
                    {
                        // Perhaps only the device of these points is away. All points together tell.
                        points = all;
                        (readings, error) = await ReadAsync(link, points, stop).ConfigureAwait(false);
                    }
                    await PublishAsync(link, points, readings, error, stop).ConfigureAwait(false);
                    var lost = error is not null;
                    for (var i = 0; i < points.Length; i++)
                    {
                        var known = turns.TryGetValue(points[i], out var last);
                        var failed = readings[i].Error is not null;
                        lost |= failed && known && !last.Failed;
                        var interval = failed && normal < Interval(points[i]) ? normal : Interval(points[i]);
                        // Counted from when it was due, so that the average is right. Not after a delay, as there is nothing to catch up on.
                        var due = known && last.Due + interval > started && last.Due <= started + round / 2 ? last.Due + interval : started + interval;
                        turns[points[i]] = (due, failed);
                    }
                    // What took one value away may have taken others that are seldom read. They must not stay as if they were good.
                    if (lost) foreach (var point in turns.Keys.ToArray()) turns[point] = (TimeSpan.Zero, turns[point].Failed);
                }
                failures = error is null ? 0 : Math.Min(failures + 1, 10);
                var pause = round;
                if (failures > 1) pause = TimeSpan.FromTicks(Math.Max(pause.Ticks, Math.Min(LongestPause.Ticks, Math.Max(pause.Ticks, TimeSpan.TicksPerSecond / 2) << (failures - 1))));
                pause -= clock.Elapsed - started;
                await Task.Delay(pause > TimeSpan.Zero ? pause : TimeSpan.FromMilliseconds(1), stop).ConfigureAwait(false);
            }
        }
        catch (Exception) when (stop.IsCancellationRequested) { }

        TimeSpan Interval(DataPoint point) => point.Definition.PollSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : normal;
    }

    private static async Task<(IReadOnlyList<PointReading> Readings, string? Error)> ReadAsync(Link link, DataPoint[] points, CancellationToken stop)
    {
        if (points.Length == 0) return ([], null);
        await link.Busy.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            foreach (var point in points) point.ReadSoon = false; // no write is under way now
            var readings = await link.Connection.ReadAsync(Array.ConvertAll(points, p => p.Target), stop).ConfigureAwait(false);
            if (readings.Count != points.Length) throw new InvalidOperationException($"{link.Connection.GetType().Name} returned {readings.Count} readings for {points.Length} addresses.");
            return (readings, null);
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            // Whatever went wrong, the points must show that they have no signal.
            return (Array.ConvertAll(points, _ => PointReading.Failed(e.Message)), e.Message);
        }
        finally { link.Busy.Release(); }
    }

    // Waits until the values are shown, so that rounds cannot pile up behind a busy user interface.
    private Task PublishAsync(Link link, DataPoint[] points, IReadOnlyList<PointReading> readings, string? error, CancellationToken stop)
    {
        var shown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _context.Post(_ =>
        {
            try
            {
                // Without a user interface thread, connections can get here at the same time.
                lock (_update)
                {
                    if (stop.IsCancellationRequested) return;
                    var now = DateTime.Now;
                    link.Status.Set(error is null, error, error ?? "Connected");
                    link.Status.TakeReports();
                    for (var i = 0; i < points.Length; i++) points[i].Set(readings[i], now);
                    if (points.Length > 0) Updated?.Invoke(this, new(points, now));
                }
            }
            finally { shown.TrySetResult(); }
        }, null);
        return shown.Task.WaitAsync(stop);
    }
}
