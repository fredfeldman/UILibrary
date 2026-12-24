using UILibrary.Wpf.Diagrams;
using UILibrary.Wpf.Projects;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Gallery;

/// <summary>Devices of an invented maker, as an app would add its own. No such products exist: the terminals, sizes and limits are made up.</summary>
internal static class DemoDevices
{
    public const string Maker = "Sample Works";
    private const string Category = "Sample Works control", Document = "Made up for the demo";

    /// <summary>The library's devices and those of the invented maker.</summary>
    public static DeviceLibrary CreateLibrary()
    {
        var library = DeviceLibrary.CreateDefault();
        foreach (var device in All) library.Add(device);
        return library;
    }

    /// <summary>The library's piping components and a valve of the invented maker.</summary>
    public static DeviceLibrary CreatePiping()
    {
        var library = DeviceLibrary.CreatePiping();
        library.Add(library.Find("pipe-valve-solenoid")! with
        {
            Id = "pipe-demo-solenoid", Name = "SV solenoid valve", Category = "Sample Works valves", Manufacturer = Maker, Source = Document,
            Notes = "Made up. Order the coil separately.", PoweredParts = [new("", ["demo-solenoid"], ["solenoid-valve"])],
        });
        return library;
    }

    public static IReadOnlyList<DeviceDefinition> All { get; } =
    [
        new("demo-controller", "SC-10 controller", Category,
        [
            new("1", "24V", "Supply", Top, ExtraLowVoltage), new("2", "0V", "Supply", Top, Reference), new("3", "PE", "Supply", Top, Earth),
            new("11", "DI1", "Digital in", Top, DigitalInput), new("12", "DI2", "Digital in", Top, DigitalInput), new("13", "COM", "Digital in", Top, Reference),
            new("21", "AI1", "Analog in", Top, AnalogInput), new("22", "AI2", "Analog in", Top, AnalogInput), new("23", "COM", "Analog in", Top, Reference), new("24", "+15V", "Analog in", Top, SensorSupply),
            new("31", "C", "Relay 1", Bottom, Relay), new("32", "NO", "Relay 1", Bottom, Relay), new("33", "C", "Relay 2", Bottom, Relay), new("34", "NO", "Relay 2", Bottom, Relay),
            new("35", "C", "Relay 3", Bottom, Relay), new("36", "NO", "Relay 3", Bottom, Relay),
            new("41", "AO1", "Analog out", Bottom, AnalogOutput), new("42", "COM", "Analog out", Bottom, Reference),
            new("51", "A", "RS485", Bottom, Communication), new("52", "B", "RS485", Bottom, Communication), Bus("BUS-R", Right),
        ])
        {
            Kind = DeviceKind.Controller, SearchWords = "plc", Manufacturer = Maker, PartNumber = "SC-10", Source = Document, Notes = "Made up.",
            Sizes = [new(null, 100, 120, 0, true, Document)],
            Expansion = Chain(ExpansionRole.Controller) with { MaxModules = 7 },
        },
        Module("demo-io-8", "SE-8 I/O module", 8, 4),
        Module("demo-io-14", "SE-14 I/O module", 14, 3),
        new("demo-supply", "SP-20 supply", Category,
            [new("1", "24V", "Supply", Top, ExtraLowVoltage), new("2", "0V", "Supply", Top, Reference), new("3", "PE", "Supply", Top, Earth), Bus("BUS-L", Left), Bus("BUS-R", Right)])
        {
            Kind = DeviceKind.Controller, TagPrefix = "G", Manufacturer = Maker, PartNumber = "SP-20", Source = Document, Notes = "Made up.",
            Expansion = Chain(ExpansionRole.PowerSupply),
        },
        new("demo-drive", "SD-7 compressor drive", "Sample Works drives",
        [
            new("L1", "L1", "Mains", Top, Mains), new("L2", "L2", "Mains", Top, Mains), new("L3", "L3", "Mains", Top, Mains), new("PE", "PE", "Mains", Top, Earth),
            new("U", "U", "Motor", Top, Motor), new("V", "V", "Motor", Top, Motor), new("W", "W", "Motor", Top, Motor), new("MPE", "PE", "Motor", Top, Earth) { Description = "Motor earth" },
            new("1", "+24V", "Digital", Bottom, ExtraLowVoltage), new("2", "+24V", "Digital", Bottom, ExtraLowVoltage), new("3", "RUN", "Digital", Bottom, DigitalInput),
            new("4", "STOP", "Digital", Bottom, DigitalInput), new("5", "COM", "Digital", Bottom, Reference),
            new("6", "AI", "Analog", Bottom, AnalogInput), new("7", "COM", "Analog", Bottom, Reference),
            new("8", "C", "Fault", Bottom, Relay), new("9", "NC", "Fault", Bottom, Relay),
        ])
        {
            Kind = DeviceKind.Drive, SearchWords = "vfd inverter frequency converter", TagPrefix = "T", Manufacturer = Maker, PartNumber = "SD-7", Source = Document, Notes = "Made up.",
            JoinedTerminals = [["1", "2"]], Sizes = [new("Small", 160, 400, 100, false, Document), new("Large", 240, 520, 200, false, Document)],
        },
        Like("compressor-3ph", "demo-compressor", "SX-7 compressor", "Sample Works compressors", "SX-7") with { Kind = DeviceKind.Compressor },
        Like("solenoid-valve", "demo-solenoid", "SV solenoid valve", "Valves", "SV-10") with { PipingComponents = ["pipe-valve-solenoid"] },
    ];

    private static DeviceDefinition Like(string symbol, string id, string name, string category, string partNumber) => RefrigerationSymbols.All.First(d => d.Id == symbol) with
    {
        Id = id, Name = name, Category = category, Manufacturer = Maker, PartNumber = partNumber, Source = Document, Notes = "Made up.",
    };

    private static DeviceDefinition Module(string id, string name, int inputs, int perSupply) => new(id, name, Category,
    [
        .. Enumerable.Range(1, inputs).SelectMany(n => (TerminalDefinition[])
        [
            new($"{n}", $"AI{n}", "Analog in", Top, AnalogInput), .. n % 2 == 0 ? [new($"{20 + n / 2}", "COM", "Analog in", Top, Reference)] : Array.Empty<TerminalDefinition>(),
        ]),
        .. Enumerable.Range(1, 4).SelectMany(n => (TerminalDefinition[]) [new($"{29 + 2 * n}", "C", $"Relay {n}", Bottom, Relay), new($"{30 + 2 * n}", "NO", $"Relay {n}", Bottom, Relay)]),
        Bus("BUS-L", Left), Bus("BUS-R", Right),
    ])
    {
        Kind = DeviceKind.Controller, SearchWords = "plc", Manufacturer = Maker, PartNumber = name.Split(' ')[0], Source = Document, Notes = "Made up.",
        Expansion = Chain(ExpansionRole.IoModule) with { ModulesPerSupply = perSupply },
    };

    private static TerminalDefinition Bus(string id, TerminalSide side) => new(id, "", "Expansion", side, ExpansionBus);

    private static ExpansionInfo Chain(ExpansionRole role) => new(role)
    {
        SupplyName = "SP-20", MaxCableLength = 2, Source = Document, Plug = new("Side plug", Maker, "SC-P"), Cable = new("Row cable", Maker, "SC-C"),
    };
}
