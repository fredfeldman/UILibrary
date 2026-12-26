namespace UILibrary.Data;

/// <summary>Describes a point: what it is called, which connection has it, and where it is there.</summary>
/// <param name="Name">Unique name, such as "Suction pressure". Components refer to it.</param>
/// <param name="Connection">Name of the connection that reads it.</param>
/// <param name="Address">Where the value is, in the words of that connection: "holding 100 float32" for Modbus, "analog-input 3" for BACnet.</param>
public sealed record PointDefinition(string Name, string Connection, string Address)
{
    public string? Description { get; init; }
    public string? Unit { get; init; }
    /// <summary>.NET number format of the value. "'On';'On';'Off'" writes words for a state.</summary>
    public string Format { get; init; } = "0.##";
    /// <summary>Names of the numbers that a device sends for its states, such as 3 for "Defrost". A number that is not in it shows as a number.</summary>
    public IReadOnlyDictionary<int, string>? States { get; init; }
    /// <summary>The value is what the device sends, times this, plus <see cref="Offset"/>.</summary>
    public double Scale { get; init; } = 1;
    public double Offset { get; init; }
    /// <summary>
    /// Seconds from one reading to the next, for a value that has to be read more or less often than the others. Null takes that of the connection.
    /// Without a signal, and after a write, it is read at the pace of the connection.
    /// </summary>
    public double? PollSeconds { get; init; }
    /// <summary>Tag of the device on a drawing that the value belongs to, such as "-B1".</summary>
    public string? Device { get; init; }
    /// <summary>Whether <see cref="PointSource.WriteAsync"/> may change it. Off unless set, so that nothing is written by mistake.</summary>
    public bool Writable { get; init; }
}
