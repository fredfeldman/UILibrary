using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using UILibrary.Data.Bacnet;
using UILibrary.Data.Modbus;

namespace UILibrary.Data;

/// <summary>Settings of a connection, as a point file stores them.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ModbusTcpSettings), "modbus-tcp")]
[JsonDerivedType(typeof(ModbusRtuSettings), "modbus-rtu")]
[JsonDerivedType(typeof(BacnetIpSettings), "bacnet-ip")]
[JsonDerivedType(typeof(SimulatedSettings), "simulated")]
public abstract record ConnectionSettings(string Name)
{
    /// <summary>Seconds from one round of reading to the next. A point can have its own.</summary>
    public double PollSeconds { get; init; } = 1;

    public abstract PointConnection CreateConnection();

    private protected TimeSpan PollInterval => PollSeconds is >= 0.05 and <= 86400 ? TimeSpan.FromSeconds(PollSeconds)
        : throw new ArgumentException($"Connection \"{Name}\": pollSeconds must be from 0.05 to 86400.");
}

public sealed record SimulatedSettings(string Name) : ConnectionSettings(Name)
{
    public override PointConnection CreateConnection() => new SimulatedConnection(Name) { PollInterval = PollInterval };
}

/// <summary>Connections and points as a JSON file, so that a site can be set up without changing the app.</summary>
public sealed record PointFile(IReadOnlyList<ConnectionSettings> Connections, IReadOnlyList<PointDefinition> Points)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, AllowOutOfOrderMetadataProperties = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip,
        // A misspelled setting must not pass unnoticed.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }, NumberHandling = JsonNumberHandling.Strict,
    };

    /// <exception cref="JsonException">The text is no point file. The message says where.</exception>
    public static PointFile Parse(string json) => JsonSerializer.Deserialize<PointFile>(json, Options) ?? throw new JsonException("The file is empty.");
    public static PointFile Load(string path) => Parse(File.ReadAllText(path));
    public void Save(string path) => File.WriteAllText(path, ToJson());
    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>A source with these connections and points. It reads nothing until <see cref="PointSource.Start"/>.</summary>
    /// <exception cref="ArgumentException">A name, an address or a setting is wrong.</exception>
    public PointSource CreateSource(SynchronizationContext? context = null)
    {
        var source = new PointSource(context);
        foreach (var connection in Connections) source.AddConnection(connection.CreateConnection());
        foreach (var point in Points) source.AddPoint(point);
        return source;
    }
}
