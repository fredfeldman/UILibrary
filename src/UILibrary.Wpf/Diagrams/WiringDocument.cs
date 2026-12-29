using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Windows;

namespace UILibrary.Wpf.Diagrams;

/// <summary>A device placed on the diagram.</summary>
/// <param name="Position">Top-left corner, in diagram units.</param>
/// <param name="Tag">Reference designation, such as "-K1".</param>
public sealed record DiagramDevice(string Id, DeviceDefinition Definition, Point Position, string Tag)
{
    private readonly int _rotation;

    /// <summary>Turned clockwise by 0, 90, 180 or 270 degrees. <see cref="Position"/> stays the top-left corner of what is seen.</summary>
    public int Rotation
    {
        get => _rotation;
        init => _rotation = IsRotation(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), "A device can be turned by 0, 90, 180 or 270 degrees.");
    }

    internal static bool IsRotation(int degrees) => degrees is 0 or 90 or 180 or 270;

    /// <summary>The size as it is seen: a quarter turn swaps width and height.</summary>
    public Size Size => Rotation is 90 or 270 ? new Size(Definition.Size.Height, Definition.Size.Width) : Definition.Size;
    public Rect Bounds => new(Position, Size);
    public Point PositionOf(TerminalDefinition terminal) => Position + (Vector)Turn(Definition.PositionOf(terminal), Definition.Size, Rotation);

    /// <summary>The side a terminal is on as it is seen.</summary>
    public TerminalSide SideOf(TerminalDefinition terminal) => Turn(terminal.Side, Rotation);

    /// <summary>Where a point of an upright device of a size goes when the device is turned, from the new top-left corner.</summary>
    internal static Point Turn(Point p, Size size, int rotation) => rotation switch
    {
        90 => new(size.Height - p.Y, p.X), 180 => new(size.Width - p.X, size.Height - p.Y), 270 => new(p.Y, size.Width - p.X), _ => p,
    };

    internal static TerminalSide Turn(TerminalSide side, int rotation)
    {
        TerminalSide[] clockwise = [TerminalSide.Top, TerminalSide.Right, TerminalSide.Bottom, TerminalSide.Left];
        return clockwise[(Array.IndexOf(clockwise, side) + rotation / 90) % 4];
    }
}

public readonly record struct TerminalRef(string DeviceId, string TerminalId);

/// <summary>A connection between two terminals: a wire, or a pipe on a piping drawing.</summary>
public sealed record DiagramWire(string Id, TerminalRef From, TerminalRef To)
{
    public string Number { get; init; } = "";
    /// <summary>True for a number that someone chose, such as by typing it in the inspector. Renumbering a project leaves it.</summary>
    public bool KeepsNumber { get; init; }
    public CircuitType Circuit { get; init; }
    /// <summary>Nominal voltage in volts, when known.</summary>
    public double? Voltage { get; init; }
    public WireSize? Size { get; init; }
    /// <summary>
    /// IEC 60757 code from <see cref="WireColors.All"/> that replaces the profile's color. Null follows the profile;
    /// <see cref="DiagramState.ColorOf"/> gives the resulting color.
    /// </summary>
    public string? ColorOverride { get; init; }
    /// <summary>What flows in a pipe. Null for a wire. A pipe flows from its From end to its To end.</summary>
    public PipeService? Service { get; init; }
    /// <summary>Size of a pipe as it is specified, such as "1 1/8 in" or "DN 25". Never converted.</summary>
    public string? PipeSize { get; init; }
    public bool IsPipe => Service is not null;
    /// <summary>Length in meters, when known.</summary>
    public double? Length { get; init; }

    /// <summary>Where the wire was moved to by hand. Null routes all of it automatically.</summary>
    public WirePath? Path { get; init; }

    public bool Touches(TerminalRef terminal) => From == terminal || To == terminal;
    public bool Touches(string deviceId) => From.DeviceId == deviceId || To.DeviceId == deviceId;
}

/// <summary>Everything on a diagram at one moment. Immutable, so undo only has to keep the earlier ones.</summary>
public sealed record DiagramState(ImmutableList<DiagramDevice> Devices, ImmutableList<DiagramWire> Wires)
{
    public static DiagramState Empty { get; } = new([], []);

    /// <summary>Comments and other texts. The last one is on top.</summary>
    public ImmutableList<DiagramText> Texts { get; init; } = [];

    public WireColorProfile ColorProfile { get; init; } = WireColorProfile.Plain;
    /// <summary>Which drawing devices use when they have one for more than one style.</summary>
    public SymbolStyle SymbolStyle { get; init; }
    /// <summary>The page to draw on. Null is an unlimited canvas.</summary>
    public DiagramSheet? Sheet { get; init; }
    /// <summary>Shown only when there is a <see cref="Sheet"/>, as is <see cref="Legend"/>.</summary>
    public DiagramWatermark? Watermark { get; init; }
    public ProjectLegend? Legend { get; init; }

    /// <summary>The color code: its override, or else the profile's color for a wire's circuit type or the color of a pipe's service.</summary>
    public string ColorOf(DiagramWire wire) => wire.ColorOverride ?? (wire.Service is { } service ? PipeServices.Of(service).Color : null) ?? ColorProfile.ColorFor(wire.Circuit);

    public DiagramDevice? FindDevice(string id) => Devices.Find(d => d.Id == id);

    public TerminalDefinition? FindTerminal(TerminalRef terminal) =>
        FindDevice(terminal.DeviceId)?.Definition.FindTerminal(terminal.TerminalId);

    /// <summary>"-K1:13", the usual way to name a terminal.</summary>
    public string NameOf(TerminalRef terminal) => $"{FindDevice(terminal.DeviceId)?.Tag}:{terminal.TerminalId}";

    /// <summary>
    /// What is electrically one, through wires and through what is joined inside devices. Worked out on each call, so keep the
    /// result while using it.
    /// </summary>
    public IReadOnlyList<Potential> FindPotentials() => Potential.Find(this);

    internal DiagramState Move(IReadOnlySet<string> ids, Vector delta, Func<Point, Point> place) => this with
    {
        Devices = Devices.ConvertAll(d => ids.Contains(d.Id) ? d with { Position = place(d.Position + delta) } : d),
        Texts = Texts.ConvertAll(t => ids.Contains(t.Id) ? t with { Position = place(t.Position + delta) } : t),
        // A wire between two devices that move goes along with the places it was moved to.
        Wires = Wires.ConvertAll(w => w.Path is { } path && ids.Contains(w.From.DeviceId) && ids.Contains(w.To.DeviceId)
            && FindDevice(w.From.DeviceId)!.Position is var from ? w with { Path = path.Moved(place(from + delta) - from) } : w),
    };
}

/// <summary>
/// The devices, wires and texts of a diagram, with undo. Every edit goes through a method here and is one undo step;
/// an edit that changes nothing adds no step. Its lists and undo state can be bound to.
/// </summary>
public sealed partial class WiringDocument : INotifyPropertyChanged
{
    private readonly Stack<DiagramState> _undo = new();
    private readonly Stack<DiagramState> _redo = new();
    private double _gridSize = 10;
    private int _lastDevice;
    private IReadOnlyList<DeviceListEntry>? _deviceList;
    private IReadOnlyList<WireListEntry>? _wireList;
    private IReadOnlyList<TerminalListEntry>? _terminalList;
    private IReadOnlyList<PartsListEntry>? _partsList;
    private IReadOnlyList<PipeListEntry>? _pipeList;

    public WiringDocument() { }
    /// <param name="lastDevice">See <see cref="LastDevice"/>.</param>
    internal WiringDocument(DiagramState state, int lastDevice = 0) => (State, _lastDevice) = (state, Math.Max(lastDevice, HighestDevice(state)));

    /// <summary>
    /// The highest number that the id of a device ever had here, also one that is deleted. Data that an app keeps by id must not go to another device,
    /// so ids are never used again. Null when the devices of the drawing say it themselves.
    /// </summary>
    internal int? LastDevice => _lastDevice > HighestDevice(State) ? _lastDevice : null;
    internal const int MaxDevice = 1_000_000_000;

    private static int HighestDevice(DiagramState state) => state.Devices
        .Select(d => d.Id.StartsWith('d') && int.TryParse(d.Id.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= MaxDevice ? n : 0).DefaultIfEmpty().Max();

    public DiagramState State { get; private set; } = DiagramState.Empty;
    public IReadOnlyList<DiagramDevice> Devices => State.Devices;
    public IReadOnlyList<DiagramWire> Wires => State.Wires;
    public IReadOnlyList<DiagramText> Texts => State.Texts;

    /// <summary>The devices as read-only rows, for a parts list.</summary>
    public IReadOnlyList<DeviceListEntry> DeviceList => _deviceList ??= [.. State.Devices.Select(d => new DeviceListEntry(d))];
    /// <summary>The wires as read-only rows, for a wire list.</summary>
    public IReadOnlyList<WireListEntry> WireList => _wireList ??= [.. State.Wires.Where(w => !w.IsPipe).Select(w => new WireListEntry(State, w))];
    /// <summary>The pipes as read-only rows, for a line list.</summary>
    public IReadOnlyList<PipeListEntry> PipeList => _pipeList ??= [.. State.Wires.Where(w => w.IsPipe).Select(w => new PipeListEntry(State, w))];
    /// <summary>Every terminal of every device, pipe ports aside, as read-only rows, with the wires on it.</summary>
    public IReadOnlyList<TerminalListEntry> TerminalList => _terminalList ??= ListTerminals();
    /// <summary>
    /// The parts to buy (BOM): equal devices in one row, with their number and tags. Symbols that share a tag are one part.
    /// </summary>
    public IReadOnlyList<PartsListEntry> PartsList => _partsList ??= PartsListEntry.Of(State);

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Snap spacing in diagram units.</summary>
    public double GridSize
    {
        get => _gridSize;
        set => _gridSize = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
    public bool SnapToGrid { get; set; } = true;

    /// <summary>Size given to wires made by <see cref="Connect"/>. Null leaves it open.</summary>
    public WireSize? NewWireSize { get; set; }

    /// <summary>Tags used outside this diagram, such as on other sheets of a project. New devices do not take them.</summary>
    public Func<IEnumerable<string>>? OtherTags { get; set; }
    /// <summary>Wire numbers used outside this diagram. New wires do not take them.</summary>
    public Func<IEnumerable<string>>? OtherWireNumbers { get; set; }
    /// <summary>Chooses the number of a new wire from those that are in use, here and elsewhere. Null, or a null from it, takes the one after the highest.</summary>
    public Func<IReadOnlySet<string>, string?>? NewWireNumber { get; set; }
    /// <summary>Whether the app still keeps data for a deleted device with this id. A new device does not take it then.</summary>
    public Func<string, bool>? KeepsDataOf { get; set; }
    /// <summary>Makes the n-th tag of a device kind. Null gives -K1, -K2. The result must differ for each n.</summary>
    public Func<DeviceDefinition, int, string>? TagFormat { get; set; }

    /// <summary>Gives wires without an override their color. Setting it is an edit, and can be undone.</summary>
    public WireColorProfile ColorProfile
    {
        get => State.ColorProfile;
        set => Commit(State with { ColorProfile = value });
    }

    /// <summary>IEC or North American drawings, where a device has both. Setting it is an edit, and can be undone.</summary>
    public SymbolStyle SymbolStyle
    {
        get => State.SymbolStyle;
        set => Commit(State with { SymbolStyle = value });
    }

    /// <summary>The page to draw on, or null for an unlimited canvas. Setting it is an edit, and can be undone.</summary>
    /// <exception cref="ArgumentException">The page is too small or too large, or its margins leave no room.</exception>
    public DiagramSheet? Sheet
    {
        get => State.Sheet;
        set => Commit(State with { Sheet = value?.WhyInvalid() is { } reason ? throw new ArgumentException(reason) : value });
    }

    /// <summary>A text, a logo or both behind the drawing, or null. Setting it is an edit, and can be undone.</summary>
    /// <exception cref="ArgumentException">The opacity, angle, size or color is not valid.</exception>
    public DiagramWatermark? Watermark
    {
        get => State.Watermark;
        set => Commit(State with { Watermark = value?.WhyInvalid() is { } reason ? throw new ArgumentException(reason) : value });
    }

    /// <summary>A box with project details, symbols and wire colors, or null. Setting it is an edit, and can be undone.</summary>
    public ProjectLegend? Legend
    {
        get => State.Legend;
        set => Commit(State with { Legend = value?.WhyInvalid() is { } reason ? throw new ArgumentException(reason) : value });
    }

    /// <summary>
    /// Writes other details in the <see cref="Legend"/>, for an app that keeps them itself, such as the title block of a project. It is no step to
    /// undo, and changes the earlier and later states too, so that undo and redo never bring old details back. A state without a legend stays without one.
    /// </summary>
    /// <exception cref="ArgumentException">A detail has no name or value.</exception>
    public void ReplaceLegendDetails(IEnumerable<LegendDetail> details)
    {
        var all = details.ToImmutableList();
        if (new ProjectLegend { Details = all }.WhyInvalid() is { } reason) throw new ArgumentException(reason, nameof(details));
        Rewrite(state => state.Legend is not { } legend || legend.Details.SequenceEqual(all) ? state : state with { Legend = legend with { Details = all } });
    }

    /// <summary>
    /// Sets the <see cref="ColorProfile"/> for an app that keeps it itself, such as the wire colors of a project. It is no step to undo, and changes
    /// the earlier and later states too, so that undo and redo never bring old colors back.
    /// </summary>
    public void ReplaceColorProfile(WireColorProfile colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        Rewrite(state => state.ColorProfile == colors ? state : state with { ColorProfile = colors });
    }

    /// <summary>
    /// Sets the <see cref="SymbolStyle"/> for an app that keeps it itself, such as the drawing convention of a project. It is no step to undo, and
    /// changes the earlier and later states too, so that undo and redo never bring old symbols back.
    /// </summary>
    public void ReplaceSymbolStyle(SymbolStyle style) => Rewrite(state => state.SymbolStyle == style ? state : state with { SymbolStyle = style });

    // Changes every state without a step. The change returns the same state where there is nothing to do.
    private void Rewrite(Func<DiagramState, DiagramState> change)
    {
        DiagramState Next(DiagramState state)
        {
            var next = change(state);
            if (!ReferenceEquals(next, state)) WireRouter.ReuseRoutes(state, next);
            return next;
        }
        foreach (var steps in new[] { _undo, _redo })
        {
            var kept = steps.Reverse().Select(Next).ToList();
            steps.Clear();
            foreach (var step in kept) steps.Push(step);
        }
        var state = Next(State);
        if (ReferenceEquals(state, State)) return;
        State = state;
        RaiseChanged();
    }

    /// <summary>Raised once after each edit, undo or redo.</summary>
    public event EventHandler? Changed;
    public event PropertyChangedEventHandler? PropertyChanged;

    private void RaiseChanged()
    {
        (_deviceList, _wireList, _terminalList, _partsList, _pipeList) = (null, null, null, null, null);
        // An empty name means every property.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private List<TerminalListEntry> ListTerminals()
    {
        var wires = State.Wires.SelectMany(w => new[] { (End: w.From, Wire: w), (End: w.To, Wire: w) }).ToLookup(e => e.End, e => e.Wire);
        return [.. from device in State.Devices
                   from terminal in device.Definition.Terminals
                   where terminal.Signal != SignalType.Pipe
                   select new TerminalListEntry(device, terminal, wires[new TerminalRef(device.Id, terminal.Id)])];
    }

    public Point Snap(Point point) => SnapToGrid
        ? new Point(Snap(point.X), Snap(point.Y))
        : point;

    private double Snap(double value) => Math.Round(value / GridSize, MidpointRounding.AwayFromZero) * GridSize;

    /// <summary>Places a device. Without a tag it gets the next free one, such as -K2.</summary>
    public DiagramDevice AddDevice(DeviceDefinition definition, Point position, string? tag = null)
    {
        var device = new DiagramDevice(NewDeviceId(), definition, Snap(position),
            tag ?? NextTag(definition));
        Commit(State with { Devices = State.Devices.Add(device) });
        return device;
    }

    /// <summary>Puts a block of text on the drawing, such as a comment. <see cref="UpdateText"/> changes its size, frame and so on.</summary>
    /// <param name="width">Where lines wrap. Null makes the block as wide as its longest line.</param>
    /// <exception cref="ArgumentException">The text is empty or too long, or the width is not valid.</exception>
    public DiagramText AddText(string text, Point position, double? width = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var added = Checked(new DiagramText(NewId("t", State.Devices.Select(d => d.Id).Concat(State.Wires.Select(w => w.Id)).Concat(State.Texts.Select(t => t.Id))), text, Snap(position)) { Width = width });
        Commit(State with { Texts = State.Texts.Add(added) });
        return added;
    }

    /// <summary>Changes a text: <c>UpdateText(id, t => t with { HasFrame = true })</c>.</summary>
    /// <exception cref="ArgumentException">The text is empty or too long, or a size is not valid.</exception>
    public void UpdateText(string id, Func<DiagramText, DiagramText> change) => Commit(State with
    {
        Texts = State.Texts.ConvertAll(t => t.Id == id && Checked(change(t) with { Id = id }) is var next && next != t ? next : t),
    });

    private static DiagramText Checked(DiagramText text)
    {
        // Text boxes end lines in their own way.
        text = text with { Text = text.Text.ReplaceLineEndings("\n") };
        return text.WhyInvalid() is { } reason ? throw new ArgumentException(reason) : text;
    }

    /// <summary>Moves devices and texts. Wires follow.</summary>
    public void MoveDevices(IEnumerable<string> ids, Vector delta) => Commit(Moved(ids, delta));

    /// <summary>What <see cref="MoveDevices"/> would produce, for previews while dragging.</summary>
    internal DiagramState Moved(IEnumerable<string> ids, Vector delta) => State.Move(ids.ToHashSet(), delta, Snap);

    /// <summary>
    /// Turns each of the devices around its own middle, clockwise for a positive multiple of 90 degrees. Wires stay connected.
    /// Turning back always returns a device to where it was.
    /// </summary>
    public void Rotate(IEnumerable<string> ids, int degrees)
    {
        if (degrees % 90 != 0) throw new ArgumentOutOfRangeException(nameof(degrees), "Turn by a multiple of 90 degrees.");
        var turned = ids.ToHashSet();
        Commit(State with
        {
            Devices = State.Devices.ConvertAll(d =>
            {
                var rotation = ((d.Rotation + degrees) % 360 + 360) % 360;
                if (!turned.Contains(d.Id) || rotation == d.Rotation) return d;
                var next = d with { Rotation = rotation };
                // Whole grid steps, cut the same way for both directions, so that it neither leaves the grid nor wanders.
                double Shift(double before, double after) => Math.Truncate((before - after) / 2 / GridSize) * GridSize;
                return next with { Position = d.Position + new Vector(Shift(d.Size.Width, next.Size.Width), Shift(d.Size.Height, next.Size.Height)) };
            }),
        });
    }

    /// <summary>
    /// Makes a device another kind, such as another model of the same controller. It keeps its id, tag, place and the wires on terminals that
    /// both have, by terminal id. Wires on other terminals are removed.
    /// </summary>
    /// <param name="terminals">For devices that name the same terminals differently: the new terminal id for each old one. Wires on terminals that are not in it are removed.</param>
    public void ReplaceDevice(string deviceId, DeviceDefinition definition, IReadOnlyDictionary<string, string>? terminals = null) => Commit(Replaced(deviceId, definition, terminals));

    /// <summary>What <see cref="ReplaceDevice"/> would produce, to say beforehand what it does.</summary>
    public DiagramState Replaced(string deviceId, DeviceDefinition definition, IReadOnlyDictionary<string, string>? terminals = null)
    {
        TerminalRef? End(TerminalRef end) => end.DeviceId != deviceId ? end
            : (terminals is null ? end.TerminalId : terminals.GetValueOrDefault(end.TerminalId)) is { } id && definition.FindTerminal(id) is not null ? end with { TerminalId = id } : null;
        // Two old terminals can become one, and then a wire can lead nowhere or be there twice.
        var joined = new HashSet<(TerminalRef, TerminalRef)>();
        DiagramWire? Moved(DiagramWire wire) => !wire.Touches(deviceId) ? wire
            : End(wire.From) is { } from && End(wire.To) is { } to && from != to && !joined.Contains((to, from)) && joined.Add((from, to))
                ? (from, to) == (wire.From, wire.To) ? wire : wire with { From = from, To = to } : null;
        return State with
        {
            Devices = State.Devices.ConvertAll(d => d.Id == deviceId ? d with { Definition = definition } : d),
            Wires = [.. State.Wires.Select(Moved).OfType<DiagramWire>()],
        };
    }

    public void SetTag(string deviceId, string tag) => Commit(State with
    {
        Devices = State.Devices.ConvertAll(d => d.Id == deviceId && d.Tag != tag ? d with { Tag = tag } : d),
    });

    /// <summary>Changes the tags of several devices, by device id, in one undo step.</summary>
    public void SetTags(IReadOnlyDictionary<string, string> tags) => Commit(State with
    {
        Devices = State.Devices.ConvertAll(d => tags.TryGetValue(d.Id, out var tag) && d.Tag != tag ? d with { Tag = tag } : d),
    });

    /// <summary>Null when a wire can join these terminals, otherwise the reason it cannot.</summary>
    public string? WhyNotConnect(TerminalRef from, TerminalRef to) => WhyNotJoin(State, from, to);

    private static string? WhyNotJoin(DiagramState state, TerminalRef from, TerminalRef to)
    {
        if (state.FindTerminal(from) is not { } a || state.FindTerminal(to) is not { } b) return UiTexts.Get("There is no such terminal.");
        if (from == to) return UiTexts.Get("A wire needs two different terminals.");
        if (a.Signal != b.Signal && (a.Signal == SignalType.Pipe || b.Signal == SignalType.Pipe)) return UiTexts.Get("A pipe port only joins another pipe port.");
        if (state.Wires.Any(w => w.Touches(from) && w.Touches(to))) return UiTexts.Get("These terminals are already connected.");
        if (a.Signal == SignalType.Pipe)
            return state.Wires.Any(w => w.Touches(from) || w.Touches(to)) ? UiTexts.Get("A port takes one pipe. Put a tee in the pipe to branch off.") : null;
        if (a.Signal != SignalType.ExpansionBus && b.Signal != SignalType.ExpansionBus) return null;
        if (a.Signal != b.Signal) return UiTexts.Get("The expansion connector only joins another expansion connector.");
        if (from.DeviceId == to.DeviceId) return UiTexts.Get("A module cannot be joined to itself.");
        return state.Wires.Any(w => w.Touches(from) || w.Touches(to))
            ? UiTexts.Get("An expansion connector joins one module only.") : null;
    }

    /// <summary>
    /// Joins two terminals. The wire takes the number, circuit type and voltage of a wire already on either terminal, or
    /// else of one elsewhere on the same potential, such as the far side of a feed-through terminal. Without one it gets
    /// the next free number.
    /// </summary>
    /// <exception cref="InvalidOperationException">The terminals cannot be joined; see <see cref="WhyNotConnect"/>.</exception>
    public DiagramWire Connect(TerminalRef from, TerminalRef to)
    {
        if (WhyNotConnect(from, to) is { } reason) throw new InvalidOperationException(reason);
        if (State.FindTerminal(from)!.Signal == SignalType.Pipe) return ConnectPipe(from, to);
        var isBus = State.FindTerminal(from)!.Signal == SignalType.ExpansionBus;
        List<DiagramWire> near = isBus ? [] : [.. State.Wires.Where(w => w.Touches(from) || w.Touches(to))];
        if (!isBus) near.AddRange(State.FindPotentials().Where(p => p.Terminals.Contains(from) || p.Terminals.Contains(to)).SelectMany(p => p.Wires));
        var same = near.FirstOrDefault();
        var wire = new DiagramWire(NewId("w", State.Wires.Select(w => w.Id)), from, to)
        {
            Number = isBus ? "" : near.Find(w => w.Number != "")?.Number ?? NextNumber(),
            Circuit = same?.Circuit ?? CircuitType.Unspecified, Voltage = same?.Voltage, Size = isBus ? null : NewWireSize,
        };
        Commit(State with { Wires = State.Wires.Add(wire) });
        return wire;
    }

    // The arrow goes from an outlet or to an inlet, whichever end the user began at. A pipe through a valve stays the same line.
    private DiagramWire ConnectPipe(TerminalRef from, TerminalRef to)
    {
        var (a, b) = (State.FindTerminal(from)!, State.FindTerminal(to)!);
        if ((b.Flow == PortFlow.Out && a.Flow != PortFlow.Out) || (a.Flow == PortFlow.In && b.Flow != PortFlow.In)) (from, to, a, b) = (to, from, b, a);
        List<DiagramWire> Beyond(TerminalRef end, PipeRun least) => State.FindDevice(end.DeviceId)!.Definition.PipeRun >= least
            ? [.. State.Wires.Where(w => w.IsPipe && w.Touches(end.DeviceId))] : [];
        var line = Beyond(from, PipeRun.SameLine).Concat(Beyond(to, PipeRun.SameLine)).ToList();
        var fluid = Beyond(from, PipeRun.SameFluid).Concat(Beyond(to, PipeRun.SameFluid)).Select(w => w.Service).FirstOrDefault(s => s != PipeService.Unspecified);
        var pipe = new DiagramWire(NewId("w", State.Wires.Select(w => w.Id)), from, to)
        {
            Number = line.Find(w => w.Number != "")?.Number ?? NextNumber(), PipeSize = line.Find(w => w.PipeSize is not null)?.PipeSize,
            Service = a.Service ?? b.Service ?? fluid ?? PipeService.Unspecified,
        };
        var wires = State.Wires.Add(pipe);
        // Pipes drawn before their fluid was known get it now.
        if (pipe.Service != PipeService.Unspecified)
        {
            var devices = new Queue<string>([from.DeviceId, to.DeviceId]);
            var seen = devices.ToHashSet();
            while (devices.TryDequeue(out var id))
            {
                if (State.FindDevice(id)!.Definition.PipeRun == PipeRun.None) continue;
                foreach (var next in wires.Where(w => w is { Service: PipeService.Unspecified } && w.Touches(id)).ToList())
                {
                    wires = wires.Replace(next, next with { Service = pipe.Service });
                    foreach (var end in new[] { next.From.DeviceId, next.To.DeviceId }) if (seen.Add(end)) devices.Enqueue(end);
                }
            }
        }
        Commit(State with { Wires = wires });
        return pipe;
    }

    /// <summary>Turns the flow in pipes around. Wires stay as they are.</summary>
    public void ReversePipes(IEnumerable<string> ids)
    {
        var chosen = ids.ToHashSet();
        Commit(State with
        {
            Wires = State.Wires.ConvertAll(w => w.IsPipe && chosen.Contains(w.Id)
                ? w with { From = w.To, To = w.From, Path = w.Path is { } path ? new WirePath(path.Points.Reverse()) : null } : w),
        });
    }

    /// <summary>Changes anything about a wire but its ends: <c>UpdateWire(id, w => w with { Circuit = CircuitType.Power })</c>.</summary>
    public void UpdateWire(string id, Func<DiagramWire, DiagramWire> change) => UpdateWires(w => w.Id == id ? change(w) : w);

    /// <summary>Changes any number of wires, but not their ends, in one undo step. Return a wire as it is to leave it alone.</summary>
    public void UpdateWires(Func<DiagramWire, DiagramWire> change) => Commit(State with
    {
        Wires = State.Wires.ConvertAll(w =>
        {
            var next = change(w) with { Id = w.Id, From = w.From, To = w.To };
            if (next.IsPipe != w.IsPipe) throw new ArgumentException("A wire cannot become a pipe, or a pipe a wire.");
            if (WhyInvalid(next) is { } reason) throw new ArgumentException(reason);
            return next == w ? w : next;
        }),
    });

    /// <summary>The corners of a wire as it is drawn, from its From terminal to its To terminal.</summary>
    public IReadOnlyList<Point> RouteOf(string wireId) => WireRouter.RoutesOf(State)[wireId];

    /// <summary>
    /// Moves one straight part of a wire sideways, to make a drawing easier to read. The part stays there; the rest of the
    /// wire follows, and the other wires make way. See <see cref="DiagramWire.Path"/>.
    /// </summary>
    /// <param name="part">0 for the part between the first two corners of <see cref="RouteOf"/>.</param>
    /// <param name="offset">Down for a horizontal part, right for a vertical one.</param>
    public void MoveWirePart(string wireId, int part, double offset) => Commit(WithPartMoved(wireId, part, offset) ?? State);

    /// <summary>What <see cref="MoveWirePart"/> would produce, for previews while dragging. Null when the part is too short to move.</summary>
    internal DiagramState? WithPartMoved(string wireId, int part, double offset)
    {
        var (wire, route) = (State.Wires.Find(w => w.Id == wireId) ?? throw new ArgumentException($"There is no wire '{wireId}'.", nameof(wireId)), WireRouter.RoutesOf(State)[wireId]);
        ArgumentOutOfRangeException.ThrowIfNegative(part);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(part, route.Length - 2);
        var steps = Math.Round(offset / WireRouter.Cell) * WireRouter.Cell;
        if (WireRouter.MovePart(wire, route, part, steps) is not { } path) return null;
        return steps == 0 ? State : State with { Wires = State.Wires.Replace(wire, wire with { Path = path }) };
    }

    /// <summary>Routes wires automatically again after they were moved by hand.</summary>
    public void ResetWirePaths(IEnumerable<string> ids)
    {
        var chosen = ids.ToHashSet();
        UpdateWires(w => chosen.Contains(w.Id) ? w with { Path = null } : w);
    }

    internal static string? WhyInvalid(DiagramWire wire) =>
        wire.Path is { IsValid: false } ? UiTexts.Get("The path of the wire is not valid.") :
        wire.ColorOverride is { } color && WireColors.All.All(c => c.Code != color) ? UiTexts.Fill($"Unknown wire color '{color}'.")
        : wire.Size is { IsValid: false } ? UiTexts.Get("The wire size is not valid.")
        : wire.Service is { } service && !Enum.IsDefined(service) ? UiTexts.Get("There is no such pipe service.")
        : !wire.IsPipe && wire.PipeSize is not null ? UiTexts.Get("Only a pipe has a pipe size.")
        : wire.IsPipe && (wire.Circuit != CircuitType.Unspecified || wire.Voltage is not null || wire.Size is not null) ? UiTexts.Get("A pipe has no circuit, voltage or wire size.")
        : wire.PipeSize is { } text && (string.IsNullOrWhiteSpace(text) || text.Length > 40) ? UiTexts.Get("A pipe size is a text of at most 40 characters.")
        : wire.Length is { } length && !(length >= 0) ? UiTexts.Get("The length cannot be negative.")
        : wire.Voltage is { } voltage && !(voltage >= 0) ? UiTexts.Get("The voltage cannot be negative.")
        : null;

    /// <summary>Removes devices, wires and texts. Wires on a removed device go with it.</summary>
    public void Delete(IEnumerable<string> ids)
    {
        var set = ids.ToHashSet();
        Commit(State with
        {
            Devices = State.Devices.RemoveAll(d => set.Contains(d.Id)),
            Texts = State.Texts.RemoveAll(t => set.Contains(t.Id)),
            Wires = State.Wires.RemoveAll(w => set.Contains(w.Id) || set.Contains(w.From.DeviceId) || set.Contains(w.To.DeviceId)),
        });
    }

    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);

    /// <summary>Makes all edits of an action one undo step.</summary>
    public void AsOneStep(Action edits)
    {
        var (before, steps) = (State, _undo.Count);
        try { edits(); }
        finally
        {
            if (_undo.Count > steps + 1)
            {
                while (_undo.Count > steps) _undo.Pop();
                _undo.Push(before);
            }
        }
    }

    /// <summary>Forgets earlier states, so that a diagram built in code opens with nothing to undo.</summary>
    public void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
        RaiseChanged();
    }

    private void Step(Stack<DiagramState> from, Stack<DiagramState> to)
    {
        if (!from.TryPop(out var state)) return;
        to.Push(State);
        State = state;
        RaiseChanged();
    }

    private void Commit(DiagramState next)
    {
        if (next.ColorProfile == State.ColorProfile && next.SymbolStyle == State.SymbolStyle && next.Sheet == State.Sheet
            && next.Watermark == State.Watermark && next.Legend == State.Legend
            && next.Devices.SequenceEqual(State.Devices) && next.Wires.SequenceEqual(State.Wires) && next.Texts.SequenceEqual(State.Texts)) return;
        WireRouter.ReuseRoutes(State, next);
        _undo.Push(State);
        _redo.Clear();
        State = next;
        RaiseChanged();
    }

    private string NewDeviceId()
    {
        var taken = State.Devices.Select(d => d.Id).ToHashSet();
        string id;
        do id = "d" + ++_lastDevice;
        while (taken.Contains(id) || KeepsDataOf?.Invoke(id) == true);
        return id;
    }

    private static string NewId(string prefix, IEnumerable<string> used)
    {
        var taken = used.ToHashSet();
        var n = taken.Count + 1;
        while (taken.Contains(prefix + n)) n++;
        return prefix + n;
    }

    private string NextTag(DeviceDefinition definition) => FreeTag(definition, State.Devices.Select(d => d.Tag).Concat(OtherTags?.Invoke() ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase));

    private string FreeTag(DeviceDefinition definition, HashSet<string> used)
    {
        // Fittings such as a tee have no tag.
        if (definition.TagPrefix == "") return "";
        // Piping drawings write SV-1 where wiring diagrams write -Y1.
        var format = TagFormat ?? ((d, n) => d.Terminals.Any(t => t.Signal == SignalType.Pipe) ? $"{d.TagPrefix}-{n}" : $"-{d.TagPrefix}{n}");
        var n = 1;
        while (used.Contains(format(definition, n))) n++;
        return format(definition, n);
    }

    private HashSet<string> NumbersInUse() => [.. State.Wires.Select(w => w.Number), .. OtherWireNumbers?.Invoke() ?? []];
    private string NextNumber() => NextNumber(NumbersInUse());

    private string NextNumber(HashSet<string> used) => NewWireNumber?.Invoke(used) ?? (used.Select(number => int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty().Max() + 1).ToString(CultureInfo.InvariantCulture);
}
