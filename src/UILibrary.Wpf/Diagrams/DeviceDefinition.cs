using System.Runtime.CompilerServices;
using System.Windows;
using UILibrary.Wpf.Projects;

namespace UILibrary.Wpf.Diagrams;

/// <summary>The side of a device a terminal sits on. Wires leave the terminal in this direction.</summary>
public enum TerminalSide { Top, Bottom, Left, Right }

/// <summary>What a terminal carries. Only <see cref="ExpansionBus"/> and <see cref="Pipe"/> restrict what can be joined; the rest is information for the reader.</summary>
public enum SignalType
{
    Passive, Mains, Motor, ExtraLowVoltage, Earth, Reference, SensorSupply, AnalogInput, AnalogOutput, DigitalInput,
    Relay, Coil, Stepper, Battery, Communication, ExpansionBus, DcLink,
    /// <summary>A pipe port, which only takes a pipe.</summary>
    Pipe,
}

/// <summary>One connection point of a device.</summary>
/// <param name="Id">Unique within the device. Wires and saved files refer to it, so keep it stable.</param>
/// <param name="Label">Text drawn next to the terminal.</param>
/// <param name="Group">Neighbours with the same group are drawn together, under one caption on boxed devices.</param>
public sealed record TerminalDefinition(string Id, string Label, string Group, TerminalSide Side, SignalType Signal)
{
    /// <summary>Distance from the top or left end of the side. Null places the terminal automatically.</summary>
    public double? Offset { get; init; }
    public string? Description { get; init; }
    /// <summary>For a pipe port: which way the fluid goes.</summary>
    public PortFlow Flow { get; init; }
    /// <summary>For a pipe port: the service of a pipe that is joined here. Null leaves it open.</summary>
    public PipeService? Service { get; init; }
    /// <summary>For a pipe port: whether it may stay without a pipe.</summary>
    public bool IsOptional { get; init; }
}

public enum SymbolStyle { Iec, NorthAmerican }

/// <summary>A drawing of a device: path data in device coordinates, and an optional text inside it.</summary>
/// <param name="TextPosition">Center of the text. Null uses the center of the device.</param>
public sealed record SymbolDrawing(string Path, string? Text = null, Point? TextPosition = null)
{
    /// <summary>Areas filled with the device color, under the lines. This turns a symbol into a simple picture.</summary>
    public string? Body { get; init; }
    /// <summary>Parts on the body filled with a darker tone.</summary>
    public string? Accent { get; init; }
}

public enum ExpansionRole { Controller, IoModule, PowerSupply }

/// <summary>A plug or cable that joins two devices of an expansion chain and is ordered as a part of its own.</summary>
public sealed record ExpansionPart(string Name, string? Manufacturer = null, string? PartNumber = null);

/// <summary>A device's part in a controller's expansion chain, checked by <see cref="ExpansionRule"/>.</summary>
public sealed record ExpansionInfo(ExpansionRole Role)
{
    /// <summary>Controllers: the most modules the chain may hold, power supplies included.</summary>
    public int MaxModules { get; init; }
    /// <summary>I/O modules: how many of this module one power supply can feed.</summary>
    public int ModulesPerSupply { get; init; }
    /// <summary>Controllers: what the power supply for more modules is called, for the findings. Null says "power supply".</summary>
    public string? SupplyName { get; init; }
    /// <summary>The part between two devices side by side. Null lists none.</summary>
    public ExpansionPart? Plug { get; init; }
    /// <summary>The part for an expansion wire with a length, such as a cable to a second row.</summary>
    public ExpansionPart? Cable { get; init; }
    /// <summary>The longest cable, in meters. Null does not check it.</summary>
    public double? MaxCableLength { get; init; }
    /// <summary>Document with the rules of the chain.</summary>
    public string? Source { get; init; }
}

/// <summary>
/// Describes a kind of device. A new device needs only one of these: without a <see cref="Symbol"/> it is drawn as a
/// box with numbered terminals, and its size and terminal positions are worked out from the terminal list.
/// </summary>
public sealed record DeviceDefinition(string Id, string Name, string Category, IReadOnlyList<TerminalDefinition> Terminals)
{
    /// <summary>Spacing between terminals, and between a terminal and the end of its side.</summary>
    public const double Pitch = 20;

    // Outside the record: a copy made with "with" must not inherit them.
    private sealed record Layout(Size Size, Dictionary<string, double> Offsets);
    private static readonly ConditionalWeakTable<DeviceDefinition, Layout> Layouts = new();

    private readonly DeviceKind? _kind;
    private readonly bool? _isOnPlate;
    private readonly MountingPlace? _place;
    /// <summary>What the device is. Worked out for the library's own devices; set it on yours.</summary>
    public DeviceKind Kind { get => _kind ?? DeviceKinds.Of(this); init => _kind = value; }
    /// <summary>False for what is normally out on the machine, in the pipes or in the door, and so not on the mounting plate.</summary>
    public bool IsOnPlate { get => Place == MountingPlace.Plate; init => (_isOnPlate, _place) = (value, null); }
    /// <summary>Where it normally is. Buttons, selectors and pilot lamps are on the door.</summary>
    public MountingPlace Place
    {
        get => _place ?? (_isOnPlate ?? Kind is DeviceKind.Other or DeviceKind.Drive or DeviceKind.Controller or DeviceKind.TerminalBlock or DeviceKind.Contact ? MountingPlace.Plate
            : Kind == DeviceKind.Operator || Id == "lamp" ? MountingPlace.Door : MountingPlace.Field);
        init => (_place, _isOnPlate) = (value, null);
    }

    /// <summary>Letter for new tags, e.g. "K" gives -K1, -K2.</summary>
    public string TagPrefix { get; init; } = "A";
    /// <summary>Path data for the symbol, in device coordinates with (0,0) at the top left. Null draws a box.</summary>
    public string? Symbol { get; init; }
    /// <summary>Text inside the symbol, such as "M".</summary>
    public string? SymbolText { get; init; }
    /// <summary>Center of <see cref="SymbolText"/>. Null uses the center of the device.</summary>
    public Point? SymbolTextPosition { get; init; }
    /// <summary>Path data for areas of the symbol to fill. See <see cref="SymbolDrawing.Body"/>.</summary>
    public string? SymbolBody { get; init; }
    /// <summary>Path data for parts to fill with a darker tone. See <see cref="SymbolDrawing.Accent"/>.</summary>
    public string? SymbolAccent { get; init; }
    /// <summary>
    /// Other drawings of the same device, by style. They share its size and terminals, so changing the style never moves a
    /// wire. A style that is not listed uses <see cref="Symbol"/>.
    /// </summary>
    public IReadOnlyDictionary<SymbolStyle, SymbolDrawing>? AlternativeSymbols { get; init; }
    /// <summary>Null works the size out from the terminals.</summary>
    public double? Width { get; init; }
    public double? Height { get; init; }
    /// <summary>Path data for pipe inside the symbol, such as a tee. It takes the color of the pipe that is joined.</summary>
    public string? SymbolPipe { get; init; }
    /// <summary>What a pipe keeps when it goes through this component.</summary>
    public PipeRun PipeRun { get; init; }
    public string? Manufacturer { get; init; }
    public string? PartNumber { get; init; }
    public string? Notes { get; init; }
    /// <summary>Document the terminals were taken from.</summary>
    public string? Source { get; init; }
    public ExpansionInfo? Expansion { get; init; }
    /// <summary>Other words that <see cref="DeviceSearch"/> finds it by, with spaces between them.</summary>
    public string? SearchWords { get; init; }
    /// <summary>Outline sizes for the panel layout, the usual one first. Null has <see cref="PhysicalData"/> guess one.</summary>
    public IReadOnlyList<PhysicalSize>? Sizes { get; init; }
    /// <summary>What it gives off as heat at full load, in watts, from the data sheet. Null when it is not known. See <see cref="ProjectHeat"/>.</summary>
    public double? HeatLoss { get; init; }
    /// <summary>For a wiring device: ids of the piping components that it can be, such as "pipe-valve-solenoid" for a solenoid valve of a make. See <see cref="PipingLink"/>.</summary>
    public IReadOnlyList<string> PipingComponents { get; init; } = [];
    /// <summary>For a piping component: what of it needs wiring. Null leaves it to <see cref="PipingLink"/>, which knows the general symbols.</summary>
    public IReadOnlyList<PoweredPart>? PoweredParts { get; init; }
    /// <summary>
    /// Groups of terminal ids that a conductor inside the device joins for good, such as the two ends of a feed-through
    /// terminal. Leave out what can open or drops a voltage: contacts, disconnects, fuses and coils.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> JoinedTerminals { get; init; } = [];
    /// <summary>
    /// Groups of terminal ids of which exactly one gets a wire, such as two earths that must not be used together. Checked by
    /// <see cref="TerminalChoiceRule"/>.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> TerminalChoices { get; init; } = [];

    public Size Size => Layouts.GetValue(this, d => d.LayOut()).Size;

    /// <summary>The drawing for a style, or null for a box.</summary>
    public SymbolDrawing? DrawingFor(SymbolStyle style) => AlternativeSymbols?.GetValueOrDefault(style)
        ?? (Symbol is null ? null : new SymbolDrawing(Symbol, SymbolText, SymbolTextPosition) { Body = SymbolBody, Accent = SymbolAccent });

    /// <summary>The other terminals that are joined to this one inside the device.</summary>
    public IEnumerable<string> JoinedTo(string terminalId) => JoinedTerminals.Where(g => g.Contains(terminalId)).SelectMany(g => g).Where(id => id != terminalId).Distinct();

    public TerminalDefinition? FindTerminal(string id) => Terminals.FirstOrDefault(t => t.Id == id);

    public override string ToString() => Name;

    /// <summary>The terminal's position relative to the device's top-left corner.</summary>
    public Point PositionOf(TerminalDefinition terminal)
    {
        var offset = Layouts.GetValue(this, d => d.LayOut()).Offsets[terminal.Id];
        return terminal.Side switch
        {
            TerminalSide.Top => new Point(offset, 0),
            TerminalSide.Bottom => new Point(offset, Size.Height),
            TerminalSide.Left => new Point(0, offset),
            _ => new Point(Size.Width, offset),
        };
    }

    // By id: a library has one definition per id, and comparing whole terminal lists would be slow.
    public bool Equals(DeviceDefinition? other) => other?.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();

    private Layout LayOut()
    {
        var size = new Size(
            Width ?? Math.Max(120, Math.Max(Length(TerminalSide.Top), Length(TerminalSide.Bottom))),
            Height ?? Math.Max(Symbol is null ? 180 : 60, Math.Max(Length(TerminalSide.Left), Length(TerminalSide.Right))));
        var offsets = new Dictionary<string, double>();
        foreach (var side in Terminals.GroupBy(t => t.Side))
        {
            // Left and right runs are centered on the grid; top and bottom runs start at the left.
            var start = side.Key is TerminalSide.Left or TerminalSide.Right
                ? Math.Floor((size.Height - Length(side.Key)) / 20) * 10 : 0;
            foreach (var (terminal, offset) in Run(side)) offsets.Add(terminal.Id, terminal.Offset ?? start + offset);
        }
        return new Layout(size, offsets);
    }

    private double Length(TerminalSide side)
    {
        var length = 0.0;
        foreach (var (terminal, offset) in Run(Terminals.Where(t => t.Side == side)))
            length = Math.Max(length, terminal.Offset ?? offset);
        return length + Pitch;
    }

    private static IEnumerable<(TerminalDefinition Terminal, double Offset)> Run(IEnumerable<TerminalDefinition> terminals)
    {
        var offset = 0.0;
        string? group = null;
        foreach (var terminal in terminals)
        {
            offset += group is null || group == terminal.Group ? Pitch : 2 * Pitch;
            group = terminal.Group;
            yield return (terminal, offset);
        }
    }
}
