namespace UILibrary.Wpf.Instruments;

/// <summary>A published operating envelope: which compressors, refrigerants and supply it is for, and its zones.</summary>
public sealed class CompressorEnvelope
{
    private readonly Func<IReadOnlyList<EnvelopeZone>> _zones;

    /// <param name="source">Document number and page.</param>
    /// <param name="zones">Makes new zones each time.</param>
    public CompressorEnvelope(IReadOnlyList<string> models, IReadOnlyList<string> refrigerants, string supply, string source, string note, Func<IReadOnlyList<EnvelopeZone>> zones) =>
        (Models, Refrigerants, Supply, Source, Note, _zones) = (models, refrigerants, supply, source, note, zones);

    public IReadOnlyList<string> Models { get; }
    public IReadOnlyList<string> Refrigerants { get; }
    /// <summary>The supply voltages the chart is for.</summary>
    public string Supply { get; }
    /// <summary>Document number and page.</summary>
    public string Source { get; }
    public string Note { get; }
    /// <summary>For a list to choose from.</summary>
    public string Name => $"{string.Join(", ", Models)} | {string.Join(", ", Refrigerants)} | {Supply}";

    /// <summary>New zones each time, for <see cref="UiCompressorEnvelope.ShowZones"/>.</summary>
    public IReadOnlyList<EnvelopeZone> CreateZones() => _zones();

    public override string ToString() => Name;
}
