namespace UILibrary.Wpf.Diagrams;

/// <summary>What a device is, for code that treats kinds of devices differently. The <see cref="DeviceDefinition.Category"/> is only a heading for lists.</summary>
public enum DeviceKind
{
    Other,
    /// <summary>A variable speed drive.</summary>
    Drive,
    /// <summary>A controller, or a module for one.</summary>
    Controller,
    Compressor, Valve, TerminalBlock,
    /// <summary>A contact drawn apart from its relay, which shares the relay's tag.</summary>
    Contact,
    PressureTransmitter, Sensor, FieldSwitch, Load,
    /// <summary>A button, selector or the like, for the door.</summary>
    Operator,
    /// <summary>Carries a wire on to another sheet. It is no part, only a mark on the drawing.</summary>
    OffPageReference,
    /// <summary>A component of a piping drawing that is none of the others.</summary>
    Piping,
}

internal static class DeviceKinds
{
    /// <summary>The kind of the library's own devices, by category. A test sees to it that a renamed category does not go unnoticed.</summary>
    public static DeviceKind Of(DeviceDefinition d) => d switch
    {
        { Id: "contact-no" or "contact-nc" or "contact-co" } => DeviceKind.Contact,
        { Id: "variable-speed-drive" } => DeviceKind.Drive,
        { Id: "compressor-3ph" } => DeviceKind.Compressor,
        { Category: "Terminal blocks" } => DeviceKind.TerminalBlock,
        { Category: "Pressure transmitters" } => DeviceKind.PressureTransmitter,
        { Category: "Sensors" } => DeviceKind.Sensor,
        { Category: "Field switches" } => DeviceKind.FieldSwitch,
        { Category: "Loads" } => DeviceKind.Load,
        { Category: "Operating" } => DeviceKind.Operator,
        // "Valves", "Stepper valves", "Motor valves" and so on.
        _ when d.Category.EndsWith("valves", StringComparison.OrdinalIgnoreCase) => DeviceKind.Valve,
        _ when d.Terminals.Any(t => t.Signal == SignalType.Pipe) => DeviceKind.Piping,
        _ => DeviceKind.Other,
    };
}
