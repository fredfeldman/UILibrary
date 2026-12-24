using System.Windows;
using static UILibrary.Wpf.Diagrams.GenericSymbols;
using static UILibrary.Wpf.Diagrams.SignalType;
using static UILibrary.Wpf.Diagrams.TerminalSide;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// Manufacturer-independent symbols for industrial refrigeration panels: sensors, field switches, current transformers, valves,
/// fans, heaters, and the protection, starters and instruments that go with them.
/// </summary>
/// <remarks>
/// Terminal marks are common ones or plain names such as "OUT", because makes differ. For a real device, register a definition
/// with the marks of its data sheet. The drawings follow common practice and were not checked against a standard.
/// </remarks>
public static class RefrigerationSymbols
{
    private const string GenericNote = "Generic symbol. Check the terminal marks against the data sheet of the device you use.";
    private const string ShortNote = " Never leave the secondary open while current flows in the primary: it can develop a dangerous voltage. "
        + "Short it before disconnecting the load.";

    public static IReadOnlyList<DeviceDefinition> All { get; } = new[]
    {
        // ---- Sensors ----
        Loop("pressure-transmitter", "Pressure transmitter, 4-20 mA, 2 wires", "PT"),
        Loop("pressure-difference-transmitter", "Differential pressure transmitter, 4-20 mA, 2 wires", "PDT"),
        Loop("temperature-transmitter", "Temperature transmitter, 4-20 mA, 2 wires", "TT"),
        Loop("level-transmitter", "Liquid level transmitter, 4-20 mA, 2 wires", "LT"),
        Loop("flow-transmitter", "Flow transmitter, 4-20 mA, 2 wires", "FT"),
        Loop("vibration-transmitter", "Vibration transmitter, 4-20 mA, 2 wires", "VT"),
        Powered("pressure-transducer", "Pressure transducer, voltage or ratiometric, 3 wires", "PT", Out("OUT", "Signal")),
        Powered("level-probe", "Liquid level probe, powered, 3 wires", "LT", Out("OUT", "Signal")),
        Powered("humidity-temperature-sensor", "Humidity and temperature sensor", "MT  TT", Out("RH", "Humidity signal"), Out("T", "Temperature signal")),
        Resistor("temperature-ntc", "Temperature sensor, NTC", "NTC", 1, 1),
        Resistor("temperature-ptc", "Temperature sensor, PTC", "PTC", 1, 1),
        Resistor("temperature-rtd-2w", "Temperature sensor, Pt100 or Pt1000, 2 wires", "RTD", 1, 1),
        Resistor("temperature-rtd-3w", "Temperature sensor, Pt100 or Pt1000, 3 wires", "RTD", 1, 2),
        Resistor("temperature-rtd-4w", "Temperature sensor, Pt100 or Pt1000, 4 wires", "RTD", 2, 2),
        Symbol("thermocouple", "Thermocouple", "Sensors", "B", 60, 60, "M20,0 V32 L30,46 L40,32 V0 M28,46 A2,2 0 1 1 32,46 A2,2 0 1 1 28,46",
            At("+", "+", Top, 20, Passive), At("-", "−", Top, 40, Passive)),
        Symbol("position-potentiometer", "Position sensor, potentiometer", "Sensors", "B", 80, 60,
            "M20,0 V44 H26 M26,38 H54 V50 H26 Z M54,44 H60 V0 M40,0 V37 M37,31 L40,37 L43,31",
            At("1", "1", Top, 20, Passive) with { Description = "End of travel, for example 0% slide valve" },
            At("2", "2", Top, 40, Passive) with { Description = "Wiper" },
            At("3", "3", Top, 60, Passive) with { Description = "Other end of travel" }),
        Box("gas-detector", "Refrigerant leak detector", "Sensors", "B",
            [In("V+", "Supply"), Common("V-", "Supply"), Out("OUT", "Signal", "Signal"), Common("COM", "Signal"),
            .. Changeover("Alarm")]),

        // ---- Field switches ----
        FieldSwitch("pressure-switch-nc", "Pressure switch, opens on rise (high pressure)", "P>", Actuator.Pressure, closed: true),
        FieldSwitch("pressure-switch-nc-reset", "High pressure cutout, opens on rise, manual reset", "P>", Actuator.Pressure, closed: true, reset: true),
        FieldSwitch("pressure-switch-no", "Pressure switch, closes on rise (low pressure, fan)", "P>", Actuator.Pressure, closed: false),
        FieldSwitch("pressure-difference-switch", "Differential pressure switch, closes on rise (oil)", "ΔP", Actuator.Pressure, closed: false),
        ChangeoverSwitch("pressure-switch-co", "Pressure switch, changeover", "P>"),
        FieldSwitch("temperature-switch-nc", "Temperature switch, opens on rise (heating, defrost end)", "T>", Actuator.Temperature, closed: true),
        FieldSwitch("temperature-switch-nc-reset", "Temperature cutout, opens on rise, manual reset", "T>", Actuator.Temperature, closed: true, reset: true),
        FieldSwitch("temperature-switch-no", "Temperature switch, closes on rise (cooling, fan)", "T>", Actuator.Temperature, closed: false),
        ChangeoverSwitch("temperature-switch-co", "Temperature switch, changeover", "T>"),
        FieldSwitch("level-switch-nc", "Float switch, opens on rise (high level)", "L>", Actuator.Level, closed: true),
        FieldSwitch("level-switch-no", "Float switch, closes on rise", "L>", Actuator.Level, closed: false),
        FieldSwitch("flow-switch-no", "Flow switch, closes on flow", "F>", Actuator.Flow, closed: false),
        FieldSwitch("flow-switch-nc", "Flow switch, opens on flow", "F>", Actuator.Flow, closed: true),
        FieldSwitch("limit-switch-no", "Limit or door switch, NO", null, Actuator.Limit, closed: false),
        FieldSwitch("limit-switch-nc", "Limit or door switch, NC", null, Actuator.Limit, closed: true),

        // ---- Current transformers. The primary is the conductor itself, so a wire goes in at P1 and leaves at P2. ----
        Symbol("current-transformer", "Current transformer, 1 phase", "Current transformers", "CT", 80, 80, Transformer(20),
            [.. TransformerTerminals("", 20)]) with { JoinedTerminals = [["P1", "P2"]], Notes = GenericNote + ShortNote },
        Symbol("current-transformer-3ph", "Current transformers, 3 phases", "Current transformers", "CT", 200, 80,
            Transformer(20) + Transformer(80) + Transformer(140),
            [.. TransformerTerminals("1", 20), .. TransformerTerminals("2", 80), .. TransformerTerminals("3", 140)]) with { JoinedTerminals = [["1P1", "1P2"], ["2P1", "2P2"], ["3P1", "3P2"]], Notes = GenericNote + ShortNote },
        Symbol("current-transformer-core-balance", "Core balance transformer, ground fault", "Current transformers", "CT", 100, 80,
            "M20,0 V80 M40,0 V80 M60,0 V80 M8,40 A32,10 0 1 1 72,40 A32,10 0 1 1 8,40 M69.3,36 H80 V30 H100 M69.3,44 H80 V50 H100",
            Through("L1", 20), Through("T1", 20), Through("L2", 40), Through("T2", 40), Through("L3", 60), Through("T3", 60),
            At("S1", "S1", Right, 30, Passive), At("S2", "S2", Right, 50, Passive))
            with { JoinedTerminals = [["L1", "T1"], ["L2", "T2"], ["L3", "T3"]] },
        Symbol("current-transducer", "Current transducer, 4-20 mA", "Current transformers", "CT", 80, 80, "M20,0 V80 M20,40 H32 M32,22 H68 V56 H32 Z M40,56 V80 M60,56 V80",
            At("P1", "P1", Top, 20, Mains), At("P2", "P2", Bottom, 20, Mains), At("+", "+", Bottom, 40, ExtraLowVoltage), At("-", "−", Bottom, 60, AnalogOutput))
            with { JoinedTerminals = [["P1", "P2"]], SymbolText = "I/mA", SymbolTextPosition = new Point(50, 39) },
        Symbol("current-switch", "Current switch, closes with current", "Current transformers", "CT", 80, 80, "M20,0 V80 M20,40 H32 M32,22 H68 V56 H32 Z M40,56 V80 M60,56 V80",
            At("P1", "P1", Top, 20, Mains), At("P2", "P2", Bottom, 20, Mains), At("13", "13", Bottom, 40, Relay), At("14", "14", Bottom, 60, Relay))
            with { JoinedTerminals = [["P1", "P2"]], SymbolText = "I>", SymbolTextPosition = new Point(50, 39) },
        Strip(4) with
        {
            Id = "terminal-ct-shorting", Name = "Shorting terminals for current transformers, 4 positions", Category = "Current transformers",
            Symbol = Strip(4).Symbol + Link(20, 80, 32), Notes = GenericNote + " The dashed line stands for the shorting bar. It is not a connection in the diagram." + ShortNote,
        },
        Box("power-meter", "Power meter, 3 phases", "Current transformers", "P",
            [Named("V1", "Voltage", Top, Mains), Named("V2", "Voltage", Top, Mains), Named("V3", "Voltage", Top, Mains), Named("VN", "Voltage", Top, Mains),
            .. new[] { "I1 S1", "I1 S2", "I2 S1", "I2 S2", "I3 S1", "I3 S2" }.Select(id => Named(id, "Current", Top, Passive)),
            Named("L", "Supply", Bottom, Mains), Named("N", "Supply", Bottom, Mains), Named("PE", "Supply", Bottom, Earth),
            .. Serial(Bottom), Named("PULSE+", "Pulse", Bottom, Passive), Named("PULSE-", "Pulse", Bottom, Passive)]) with { Notes = GenericNote + ShortNote },

        // ---- Valves ----
        Symbol("solenoid-valve", "Solenoid valve", "Valves", "Y", 80, 70, "M20,0 V18 M40,0 V18 M60,0 V27 H48 M12,18 H48 V36 H12 Z M12,36 L48,18 M30,36 V56 " + Valve(30, 56),
            At("A1", "A1", Top, 20, Coil), At("A2", "A2", Top, 40, Coil), At("PE", "PE", Top, 60, Earth)),
        Symbol("expansion-valve-stepper", "Electronic expansion valve, stepper, 4 wires", "Valves", "Y", 100, 80,
            "M20,0 V32 H37 M40,0 V20.8 M60,0 V20.8 M80,0 V32 H63 M36,32 A14,14 0 1 1 64,32 A14,14 0 1 1 36,32 M50,46 V64 " + Valve(50, 64),
            At("A1", "A1", Top, 20, Stepper), At("A2", "A2", Top, 40, Stepper), At("B1", "B1", Top, 60, Stepper), At("B2", "B2", Top, 80, Stepper))
            with { SymbolText = "M", SymbolTextPosition = new Point(50, 32), Notes = GenericNote + " A1-A2 is one winding and B1-B2 the other; the pairs and their names differ between makes." },
        MotorValve("valve-actuator-modulating", "Valve actuator, modulating, with feedback",
            In("24V", "Supply"), Common("0V", "Supply"), Named("Y", "", Top, AnalogInput) with { Description = "Position command" }, Named("U", "", Top, AnalogOutput) with { Description = "Position feedback" }),
        MotorValve("valve-actuator-3point", "Valve actuator, open and close inputs",
            Named("COM", "", Top, Reference), Named("OPN", "", Top, Coil) with { Description = "Drives the valve open" }, Named("CLS", "", Top, Coil) with { Description = "Drives the valve closed" }),

        // ---- Loads ----
        Symbol("motor-1ph", "Motor or fan, 1 phase", "Loads", "M", 80, 90, "M20,0 V45 M40,0 V35 M60,0 V45 M15,60 A25,25 0 1 1 65,60 A25,25 0 1 1 15,60",
            At("L", "L", Top, 20, Mains), At("N", "N", Top, 40, Mains), At("PE", "PE", Top, 60, Earth))
            with { SymbolText = "M 1~", SymbolTextPosition = new Point(40, 60) },
        Symbol("motor-6-leads", "Motor, 3 phase, 6 leads (star-delta or part winding)", "Loads", "M", 160, 100,
            "M20,0 V72 H51.1 M40,0 V60 H50.3 M60,0 V41.6 M80,0 V34 M100,0 V41.6 M120,0 V60 H109.7 M140,0 V72 H108.9 M50,64 A30,30 0 1 1 110,64 A30,30 0 1 1 50,64",
            At("U1", "U1", Top, 20, Motor), At("V1", "V1", Top, 40, Motor), At("W1", "W1", Top, 60, Motor),
            At("W2", "W2", Top, 80, Motor), At("U2", "U2", Top, 100, Motor), At("V2", "V2", Top, 120, Motor), At("PE", "PE", Top, 140, Earth))
            with { SymbolText = "M 3~", SymbolTextPosition = new Point(80, 64) },
        Symbol("compressor-3ph", "Compressor motor, 3 phase, with thermistors", "Loads", "M", 140, 90,
            "M20,0 V45 M40,0 V35 M60,0 V45 M80,0 V60 H65 M15,60 A25,25 0 1 1 65,60 A25,25 0 1 1 15,60 M100,0 V42 M94,42 H106 V70 H94 Z M100,70 V80 H120 V0 M88,72 H92 L110,40",
            At("U", "U", Top, 20, Motor), At("V", "V", Top, 40, Motor), At("W", "W", Top, 60, Motor), At("PE", "PE", Top, 80, Earth),
            At("PTC1", "T1", Top, 100, Passive) with { Description = "Winding thermistor" }, At("PTC2", "T2", Top, 120, Passive) with { Description = "Winding thermistor" })
            with { SymbolText = "M 3~", SymbolTextPosition = new Point(40, 60) },
        Box("ec-fan", "EC fan, speed controlled", "Loads", "M",
            Named("L", "Mains", Top, Mains), Named("N", "Mains", Top, Mains), Named("PE", "Mains", Top, Earth),
            Named("+10V", "Speed", Bottom, ExtraLowVoltage), Named("0-10V", "Speed", Bottom, AnalogInput), Named("GND", "Speed", Bottom, Reference),
            Named("C", "Alarm", Bottom, Relay), Named("NC", "Alarm", Bottom, Relay)),
        Symbol("heater", "Heater (crankcase, oil, drain or panel)", "Loads", "E", 40, 60, "M20,0 V14 M20,46 V60 " + Element(20, 14),
            At("1", "1", Top, 20, Mains), At("2", "2", Bottom, 20, Mains)),
        Symbol("heater-3ph", "Heater, 3 phase (defrost)", "Loads", "E", 100, 70,
            "M20,0 V18 M40,0 V18 M60,0 V18 " + Element(20, 18, 6) + Element(40, 18, 6) + Element(60, 18, 6) + "M20,50 V60 H60 V50 M40,50 V60 M80,0 V34 M72,34 H88 M75,38 H85 M78,42 H82",
            At("L1", "L1", Top, 20, Mains), At("L2", "L2", Top, 40, Mains), At("L3", "L3", Top, 60, Mains), At("PE", "PE", Top, 80, Earth))
            with { Notes = GenericNote + " Drawn in star." },
        Symbol("horn", "Horn", "Loads", "P", 40, 60, "M20,0 V20 M20,40 V60 M14,20 H28 V40 H14 Z M14,20 L4,14 V46 L14,40",
            At("X1", "X1", Top, 20, Passive), At("X2", "X2", Bottom, 20, Passive)),
        Symbol("beacon", "Beacon", "Loads", "P", 40, 60, "M20,0 V20 M20,42 V60 M8,42 H32 M10,42 V30 A10,10 0 0 1 30,30 V42 M22,24 L17,32 H23 L18,39",
            At("X1", "X1", Top, 20, Passive), At("X2", "X2", Bottom, 20, Passive)),

        // ---- Protection ----
        Symbol("disconnect-3p", "Disconnect switch, 3 poles", "Protection", "Q", 120, 60, Disconnect(20) + Disconnect(60) + Disconnect(100) + Handle, Poles(20)),
        Symbol("disconnect-fused-3p", "Fused disconnect switch, 3 poles", "Protection", "Q", 120, 100,
            Disconnect(20) + Disconnect(60) + Disconnect(100) + Handle + Fuse(20, 60) + Fuse(60, 60) + Fuse(100, 60), Poles(20)),
        Symbol("fuse-3p", "Fuses, 3 poles", "Protection", "F", 120, 60, Fuse(20, 0) + Fuse(60, 0) + Fuse(100, 0), Poles(20)),
        Symbol("motor-breaker-3p", "Motor protection breaker, 3 poles", "Protection", "Q", 120, 100,
            Breaker(20) + Breaker(60) + Breaker(100) + Link(15, 95, 29) + Thermal(20, 60, 100) + Thermal(60, 60, 100) + Thermal(100, 60, 100), Poles(20)),
        Symbol("overload-3p", "Overload relay, 3 poles", "Protection", "F", 200, 60,
            Thermal(20, 0, 60) + Thermal(60, 0, 60) + Thermal(100, 0, 60) + Link(20, 175, 29) + Opening(140) + Closing(180),
            [.. Poles(20), At("95", "95", Top, 140, Relay), At("96", "96", Bottom, 140, Relay), At("97", "97", Top, 180, Relay), At("98", "98", Bottom, 180, Relay)]),
        Symbol("phase-monitor", "Phase monitoring relay", "Protection", "K", 140, 60,
            "M20,0 V16 M40,0 V16 M60,0 V16 M10,16 H70 V44 H10 Z " + Link(70, 106, 29) + ChangeoverContact(80),
            [At("L1", "L1", Top, 20, Mains), At("L2", "L2", Top, 40, Mains), At("L3", "L3", Top, 60, Mains), .. ChangeoverTerminals(80)])
            with { SymbolText = "3~", SymbolTextPosition = new Point(40, 30) },
        Symbol("thermistor-relay", "Thermistor motor protection relay", "Protection", "K", 160, 60,
            "M20,0 V16 M20,44 V60 M60,0 V16 M80,0 V16 M10,16 H90 V44 H10 Z " + Link(90, 126, 29) + ChangeoverContact(100),
            [At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil), At("T1", "T1", Top, 60, Passive) with { Description = "Thermistor loop" },
             At("T2", "T2", Top, 80, Passive) with { Description = "Thermistor loop" }, .. ChangeoverTerminals(100)])
            with { SymbolText = "PTC", SymbolTextPosition = new Point(50, 30) },
        Symbol("surge-protector-3p", "Surge protective device, 3 phases", "Protection", "F", 80, 60,
            "M20,0 V18 M40,0 V18 M60,0 V18 M10,18 H70 V42 H10 Z M40,42 V60",
            At("L1", "L1", Top, 20, Mains), At("L2", "L2", Top, 40, Mains), At("L3", "L3", Top, 60, Mains), At("PE", "PE", Bottom, 40, Earth))
            with { SymbolText = "SPD", SymbolTextPosition = new Point(40, 30) },

        // ---- Switching ----
        Symbol("relay-co", "Relay with changeover contact", "Switching", "K", 100, 60, "M20,0 V20 M4,20 H36 V40 H4 Z M20,40 V60 " + Link(36, 66, 29) + ChangeoverContact(40),
            [At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil), .. ChangeoverTerminals(40)]),
        TimerCoil("timer-coil-on", "Timer coil, on delay", "M4,20 L12,40 M12,20 L4,40"),
        TimerCoil("timer-coil-off", "Timer coil, off delay", "M6,20 V40 M8,20 V40 M10,20 V40"),
        TimedContact("timed-contact-on-no", "Timed contact, on delay, NO", closed: false, onDelay: true),
        TimedContact("timed-contact-on-nc", "Timed contact, on delay, NC", closed: true, onDelay: true),
        TimedContact("timed-contact-off-no", "Timed contact, off delay, NO", closed: false, onDelay: false),
        TimedContact("timed-contact-off-nc", "Timed contact, off delay, NC", closed: true, onDelay: false),
        Symbol("solid-state-relay", "Solid state relay, 1 pole", "Switching", "K", 100, 60, "M20,0 V16 M20,44 V60 M80,0 V16 M80,44 V60 M8,16 H92 V44 H8 Z",
            At("A1", "A1+", Top, 20, Coil), At("A2", "A2−", Bottom, 20, Coil), At("1", "1/L1", Top, 80, Mains), At("2", "2/T1", Bottom, 80, Mains))
            with { SymbolText = "SSR" },

        // ---- Drives and starters ----
        Box("soft-starter", "Soft starter, 3 phases", "Drives and starters", "T",
            Named("L1", "Mains", Top, Mains), Named("L2", "Mains", Top, Mains), Named("L3", "Mains", Top, Mains),
            Named("T1", "Motor", Top, Motor), Named("T2", "Motor", Top, Motor), Named("T3", "Motor", Top, Motor),
            Named("A1", "Control", Bottom, Coil), Named("A2", "Control", Bottom, Coil), Named("START", "Control", Bottom, DigitalInput), Named("COM", "Control", Bottom, Reference),
            Named("C", "Bypassed", Bottom, Relay), Named("NO", "Bypassed", Bottom, Relay), Named("FC", "Fault", Bottom, Relay) with { Label = "C" }, Named("FNC", "Fault", Bottom, Relay) with { Label = "NC" }),
        Box("variable-speed-drive", "Variable speed drive, 3 phases", "Drives and starters", "T",
            [Named("L1", "Mains", Top, Mains), Named("L2", "Mains", Top, Mains), Named("L3", "Mains", Top, Mains), Named("PE", "Mains", Top, Earth),
            Named("U", "Motor", Top, Motor), Named("V", "Motor", Top, Motor), Named("W", "Motor", Top, Motor), Named("MPE", "Motor", Top, Earth) with { Label = "PE", Description = "Motor earth" },
            Named("+24V", "Digital", Bottom, ExtraLowVoltage), Named("START", "Digital", Bottom, DigitalInput), Named("ENABLE", "Digital", Bottom, DigitalInput), Named("DCOM", "Digital", Bottom, Reference) with { Label = "COM" },
            Named("AI", "Analog", Bottom, AnalogInput) with { Description = "Speed command" }, Named("AO", "Analog", Bottom, AnalogOutput), Named("ACOM", "Analog", Bottom, Reference) with { Label = "COM" },
            .. Serial(Bottom), .. Changeover("Fault")]),
        Symbol("line-reactor-3p", "Line reactor, 3 phases", "Drives and starters", "L", 120, 60, Winding(20) + Winding(60) + Winding(100), Poles(20)),

        // ---- Supply, terminals and operating ----
        Symbol("battery", "Battery", "Supply", "G", 40, 60, "M20,0 V22 M8,22 H32 M14,27 H26 M8,33 H32 M14,38 H26 M20,38 V60",
            At("+", "+", Top, 20, Battery), At("-", "−", Bottom, 20, Battery)),
        Symbol("receptacle", "Receptacle", "Supply", "X", 80, 60, "M20,0 V28 M40,0 V18 M60,0 V28 M16,28 H64 M20,28 A20,20 0 0 0 60,28 M36,18 H44",
            At("L", "L", Top, 20, Mains), At("PE", "PE", Top, 40, Earth), At("N", "N", Top, 60, Mains)),
        Symbol("earth-bar", "Protective earth bar, 8 positions", "Terminal blocks", "X", 180, 50,
            string.Concat(Enumerable.Range(1, 8).Select(n => Text($"M{20 * n},0 V20 "))) + "M10,20 H170 V28 H10 Z M90,28 V34 M80,34 H100 M83,38 H97 M86,42 H94",
            [.. Enumerable.Range(1, 8).Select(n => At(Text($"{n}"), Text($"{n}"), Top, 20 * n, Earth))])
            with { JoinedTerminals = [[.. Enumerable.Range(1, 8).Select(n => Text($"{n}"))]] },
        Symbol("emergency-stop-nc", "Emergency stop button, NC", "Operating", "S", 60, 60, Opening(40) + "M43.4,29 H12 M12,19 A12,12 0 0 0 12,39 Z",
            At("11", "11", Top, 40, Relay), At("12", "12", Bottom, 40, Relay))
            with { Notes = GenericNote + " Nothing in this library checks a safety function." },
        Symbol("selector-2pos", "Selector switch, 2 positions", "Operating", "S", 60, 60, Closing(40) + "M35,29 H14 M9,21 H14 V37 H19",
            At("13", "13", Top, 40, Relay), At("14", "14", Bottom, 40, Relay)),
        Symbol("selector-hoa", "Selector switch, Hand-Off-Auto", "Operating", "S", 120, 60, Closing(60) + Closing(100) + "M55,29 H14 M9,21 H14 V37 H19 " + Link(58, 94, 29),
            At("13", "13", Top, 60, Relay) with { Description = "Closed in Hand" }, At("14", "14", Bottom, 60, Relay) with { Description = "Closed in Hand" },
            At("23", "23", Top, 100, Relay) with { Description = "Closed in Auto" }, At("24", "24", Bottom, 100, Relay) with { Description = "Closed in Auto" })
            with { SymbolText = "H  O  A", SymbolTextPosition = new Point(23, 9) },

        // ---- Control and network ----
        Box("operator-panel", "Operator panel", "Control and network", "P",
            [In("24V", "Supply"), Common("0V", "Supply"), Named("PE", "Supply", Top, Earth), .. Serial(Bottom), Named("Ethernet", "Port", Bottom, Communication)]),
        Box("ethernet-switch", "Ethernet switch, 5 ports", "Control and network", "A",
            [In("24V", "Supply"), Common("0V", "Supply"), Named("PE", "Supply", Top, Earth),
             .. Enumerable.Range(1, 5).Select(n => Named($"Port {n}", "Ethernet", Bottom, Communication))]),
    }.Select(d => AmericanDrawings.AddTo(d.Notes is null ? d with { Notes = GenericNote } : d)).ToArray();

    private enum Actuator { Pressure, Temperature, Level, Flow, Limit }

    // ---- Sensors ----

    /// <summary>Instrument circle with a current loop.</summary>
    private static DeviceDefinition Loop(string id, string name, string letters) =>
        Symbol(id, name, "Sensors", "B", 60, 60, "M20,0 V27.5 M40,0 V27.5 M14,40 A16,16 0 1 1 46,40 A16,16 0 1 1 14,40",
            At("+", "+", Top, 20, ExtraLowVoltage) with { Description = "Loop supply" }, At("-", "−", Top, 40, AnalogOutput) with { Description = "4-20 mA to the analog input" })
            with { SymbolText = letters, SymbolTextPosition = new Point(30, 40) };

    /// <summary>A sensor with its own supply: V+, the outputs, COM.</summary>
    private static DeviceDefinition Powered(string id, string name, string letters, params TerminalDefinition[] outputs)
    {
        TerminalDefinition[] terminals = [In("V+", ""), .. outputs, Common("COM", "")];
        return Symbol(id, name, "Sensors", "B", 20 * terminals.Length + 20, 60, Leads(terminals.Length, 20) + Text($"M10,20 H{20 * terminals.Length + 10} V54 H10 Z"),
            Spread(terminals)) with { SymbolText = letters, SymbolTextPosition = new Point(10 * terminals.Length + 10, 37) };
    }

    /// <summary>A resistive sensor with one or two wires at each end.</summary>
    private static DeviceDefinition Resistor(string id, string name, string text, int left, int right)
    {
        var x = 20.0 * left + 6; // left end of the resistor
        var symbol = Text($"M20,0 V34 H{x} M{x},28 H{x + 28} V40 H{x} Z M{x + 28},34 H{x + 14 + 20 * right} V0 ");
        symbol += Text($"M{x - 2},46 H{x + 4} L{x + 25},22 ");
        if (left > 1) symbol += "M40,0 V34 ";
        if (right > 1) symbol += Text($"M{x + 34},0 V34 ");
        var terminals = Enumerable.Range(1, left + right)
            .Select(n => At(Text($"{n}"), Text($"{n}"), Top, n <= left ? 20 * n : x + 34 + 20 * (n - left - 1), Passive)
                with { Description = left + right == 2 ? null : n <= left ? "Joined at one end of the sensor" : "Joined at the other end of the sensor" });
        return Symbol(id, name, "Sensors", "B", x + 34 + 20 * right, 70, symbol, [.. terminals])
            with { SymbolText = text, SymbolTextPosition = new Point(x + 14, 56) };
    }

    // ---- Field switches ----

    private static DeviceDefinition FieldSwitch(string id, string name, string? letters, Actuator actuator, bool closed, bool reset = false)
    {
        var limit = actuator == Actuator.Limit;
        var symbol = (closed ? Opening(40) : Closing(40))
            + (limit ? "M10,29 A4,4 0 1 1 18,29 A4,4 0 1 1 10,29 " + Link(18, closed ? 43 : 35, 29) : "M2,20 H24 V38 H2 Z " + Link(24, closed ? 43 : 35, 29))
            + (reset ? "M13,38 V48 M7,48 H19 " : "");
        var (a, b) = closed ? ("21", "22") : ("13", "14");
        return Symbol(id, name, "Field switches", limit ? "S" : "B", 60, 60, symbol, At(a, a, Top, 40, Relay), At(b, b, Bottom, 40, Relay)) with
        {
            SymbolText = letters, SymbolTextPosition = new Point(13, 29),
            AlternativeSymbols = American(AmericanSwitch(actuator, closed, reset)),
            Notes = GenericNote + (limit ? "" : " Drawn at rest, without pressure, flow or liquid, and cold."),
        };
    }

    /// <summary>Two contact circles, a blade hinged below, and the actuator on the left. The actuator pushes the blade to the right.</summary>
    private static string AmericanSwitch(Actuator actuator, bool closed, bool reset)
    {
        var blade = closed ? 42.3 : 33.2; // where the actuator meets the blade
        return "M40,0 V11 M37,14 A3,3 0 1 1 43,14 A3,3 0 1 1 37,14 M37,46 A3,3 0 1 1 43,46 A3,3 0 1 1 37,46 M40,49 V60 "
            + (closed ? "M41,43.2 L44,12 " : "M38.5,43.4 L28,17 ")
            + (actuator != Actuator.Limit ? AmericanActuator(actuator, blade) : closed ? "M42,32.3 L34,30 L42.8,24.5 " : "M34.8,34.2 L26,32.5 L32.2,27.6 ")
            + (reset ? "M14,38 V48 M8,48 H20 " : "");
    }

    private static string AmericanActuator(Actuator actuator, double blade) => actuator switch
    {
        Actuator.Pressure => Text($"M{blade},30 H18 M18,22 A8,8 0 0 0 18,38 Z "),
        Actuator.Temperature => Text($"M{blade},30 H22 V24 H15 V36 H8 V30 "),
        Actuator.Level => Text($"M{blade},30 H16 M6,30 A5,5 0 1 1 16,30 A5,5 0 1 1 6,30 "),
        _ => Text($"M{blade},30 H10 V42 L20,30 "),
    };

    /// <summary>The blade rests against the NC contact on the left.</summary>
    private static string AmericanChangeover(Actuator actuator) =>
        "M40,0 V11 M37,14 A3,3 0 1 1 43,14 A3,3 0 1 1 37,14 M60,0 V11 M57,14 A3,3 0 1 1 63,14 A3,3 0 1 1 57,14 "
        + "M47,46 A3,3 0 1 1 53,46 A3,3 0 1 1 47,46 M50,49 V60 M49.3,43.1 L42.6,11 " + AmericanActuator(actuator, 46.6);

    private static DeviceDefinition ChangeoverSwitch(string id, string name, string letters) =>
        Symbol(id, name, "Field switches", "B", 80, 60, "M2,20 H24 V38 H2 Z " + Link(24, 46, 29) + ChangeoverContact(20), ChangeoverTerminals(20))
            with { AlternativeSymbols = American(AmericanChangeover(name.StartsWith("Pressure", StringComparison.Ordinal) ? Actuator.Pressure : Actuator.Temperature)), SymbolText = letters, SymbolTextPosition = new Point(13, 29), Notes = GenericNote + " Drawn at rest, without pressure, and cold." };

    // ---- Contacts ----

    /// <summary>The changeover contact of <see cref="GenericSymbols"/>, moved right.</summary>
    /// <param name="half">Half of the distance between the NC and the NO terminal.</param>
    internal static string ChangeoverContact(double x, double half = 10, double y = 0, double end = 60)
    {
        var common = x + 20 + half;
        return Text($"M{x + 20},0 V{y + 20} H{common - 4} M{common + half},0 V{y + 20} H{common + 4} M{common - 8},{y + 16} L{common},{y + 40} V{end} ");
    }

    internal static TerminalDefinition[] ChangeoverTerminals(double x, string closed = "12", string open = "14", string common = "11", double half = 10) =>
    [
        At(closed, closed, Top, x + 20, Relay) with { Description = "Normally closed" },
        At(open, open, Top, x + 20 + 2 * half, Relay) with { Description = "Normally open" },
        At(common, common, Bottom, x + 20 + half, Relay) with { Description = "Common" },
    ];

    private static DeviceDefinition TimerCoil(string id, string name, string mark) =>
        Symbol(id, name, "Switching", "K", 40, 60, "M20,0 V20 M4,20 H36 V40 H4 Z M12,20 V40 M20,40 V60 " + mark,
            At("A1", "A1", Top, 20, Coil), At("A2", "A2", Bottom, 20, Coil));

    /// <summary>The arc is hollow toward the delayed movement. Both contacts move to the right when the timer is energized.</summary>
    private static DeviceDefinition TimedContact(string id, string name, bool closed, bool onDelay)
    {
        var (a, b) = closed ? ("15", "16") : ("17", "18");
        var symbol = (closed ? Opening(20) : Closing(20)) + (onDelay ? "M11,20 A10,10 0 0 0 11,38 M6.8,27 " : "M4,20 A10,10 0 0 1 4,38 M8.2,27 ")
            + (closed ? "H23.8 " : "H14.1 ") + (onDelay ? "M6.8,31 " : "M8.2,31 ") + (closed ? "H22.6" : "H15.9");
        return Symbol(id, name, "Switching", "K", 40, 60, symbol, At(a, a, Top, 20, Relay), At(b, b, Bottom, 20, Relay));
    }

    // ---- Power parts ----

    private const string Handle = "M4,29 H15 M4,23 V35 M22,29 H26 M29,29 H33 M36,29 H40 M43,29 H47 M50,29 H54 M62,29 H66 M69,29 H73 M76,29 H80 M83,29 H87 M90,29 H94 ";

    private static string Disconnect(double x) => Closing(x) + Text($"M{x - 5},20 H{x + 5} ");
    private static string Fuse(double x, double y) => Text($"M{x},{y} V{y + (y > 0 ? 40 : 60)} M{x - 6},{y + (y > 0 ? 6 : 16)} H{x + 6} V{y + (y > 0 ? 28 : 44)} H{x - 6} Z ");
    private static string Winding(double x) => Text($"M{x},0 V15 A5,5 0 0 1 {x},25 A5,5 0 0 1 {x},35 A5,5 0 0 1 {x},45 V60 ");
    private static string Valve(double x, double y) => Text($"M{x - 16},{y - 7} V{y + 7} L{x + 16},{y - 7} V{y + 7} Z ");

    /// <summary>Thermal release: a square bend in the conductor.</summary>
    internal static string Thermal(double x, double from, double to)
    {
        var middle = (from + to) / 2;
        return Text($"M{x},{from} V{middle - 6} H{x - 8} V{middle + 6} H{x} V{to} ");
    }

    /// <summary>Heating element, 32 high.</summary>
    private static string Element(double x, double y, double half = 8) =>
        Text($"M{x - half},{y} H{x + half} V{y + 32} H{x - half} Z M{x - half},{y + 8} H{x + half} M{x - half},{y + 16} H{x + half} M{x - half},{y + 24} H{x + half} ");

    /// <summary>A conductor with a winding beside it. The secondary leaves at the bottom.</summary>
    private static string Transformer(double x) =>
        Text($"M{x},0 V80 M{x + 40},80 V20 H{x + 9} A5,5 0 0 0 {x + 9},30 A5,5 0 0 0 {x + 9},40 A5,5 0 0 0 {x + 9},50 H{x + 20} V80 ");

    private static TerminalDefinition[] TransformerTerminals(string phase, double x) =>
    [
        At(phase + "P1", "P1", Top, x, Mains) with { Description = "Conductor, supply side" },
        At(phase + "P2", "P2", Bottom, x, Mains) with { Description = "Conductor, load side" },
        At(phase + "S2", "S2", Bottom, x + 20, Passive) with { Description = "Secondary" },
        At(phase + "S1", "S1", Bottom, x + 40, Passive) with { Description = "Secondary" },
    ];

    private static TerminalDefinition Through(string id, double x) =>
        At(id, id, id[0] == 'L' ? Top : Bottom, x, Mains) with { Description = "Conductor through the core" };

    private static DeviceDefinition MotorValve(string id, string name, params TerminalDefinition[] terminals)
    {
        var center = 10.0 * terminals.Length + 10;
        return Symbol(id, name, "Valves", "Y", 2 * center, 90,
            Leads(terminals.Length, 18) + Text($"M10,18 H{2 * center - 10} V46 H10 Z M{center},46 V68 ") + Valve(center, 68), Spread(terminals))
            with { SymbolText = "M", SymbolTextPosition = new Point(center, 32) };
    }

    // ---- Terminals ----

    private static DeviceDefinition Box(string id, string name, string category, string prefix, params TerminalDefinition[] terminals) =>
        new(id, name, category, terminals) { TagPrefix = prefix, Width = Math.Max(new DeviceDefinition(id, name, category, terminals).Size.Width, 220) };

    private static TerminalDefinition Named(string id, string group, TerminalSide side, SignalType signal) => new(id, id, group, side, signal);
    private static TerminalDefinition In(string id, string group) => Named(id, group, Top, ExtraLowVoltage) with { Description = "Supply" };
    private static TerminalDefinition Common(string id, string group) => Named(id, group, Top, Reference) with { Description = "Common" };
    private static TerminalDefinition Out(string id, string description, string group = "") => Named(id, group, Top, AnalogOutput) with { Description = description };

    private static TerminalDefinition[] Serial(TerminalSide side) =>
        [Named("RS485 A", "RS-485", side, Communication) with { Label = "A" }, Named("RS485 B", "RS-485", side, Communication) with { Label = "B" },
         Named("RS485 COM", "RS-485", side, Reference) with { Label = "COM" }];

    private static TerminalDefinition[] Changeover(string group) =>
        [.. new[] { "C", "NO", "NC" }.Select(id => Named(id, group, Bottom, Relay))];

    private static TerminalDefinition[] Spread(TerminalDefinition[] terminals) => [.. terminals.Select((t, i) => t with { Offset = 20 * (i + 1) })];
    private static string Leads(int count, double length) => string.Concat(Enumerable.Range(1, count).Select(n => Text($"M{20 * n},0 V{length} ")));
}
