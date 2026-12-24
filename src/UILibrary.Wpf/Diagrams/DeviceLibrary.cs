using System.Collections.ObjectModel;

namespace UILibrary.Wpf.Diagrams;

/// <summary>The device kinds a diagram can use. <see cref="CreateDefault"/> has the generic symbols, the refrigeration panel symbols, contactors, overload relays, motor breakers, control relays, time relays, power supplies, fuse holders, terminal blocks, circuit breakers and surge protectors of named makes, and the off-page references. <see cref="Add"/> puts in your own.</summary>
public sealed class DeviceLibrary
{
    private readonly ObservableCollection<DeviceDefinition> _definitions = [];

    public DeviceLibrary() => Definitions = new ReadOnlyObservableCollection<DeviceDefinition>(_definitions);

    /// <summary>Raises change events, so an open device list shows additions at once.</summary>
    public ReadOnlyObservableCollection<DeviceDefinition> Definitions { get; }

    public static DeviceLibrary CreateDefault()
    {
        var library = new DeviceLibrary();
        foreach (var definition in GenericSymbols.All.Concat(RefrigerationSymbols.All).Concat(Contactors.All).Concat(MotorProtection.All).Concat(ControlRelays.All).Concat(TimeRelays.All).Concat(PowerSupplies.All).Concat(FuseHolders.All).Concat(TerminalBlocks.All).Concat(CircuitBreakers.All).Concat(SurgeProtectors.All).Concat(OffPageReferences.All)) library.Add(definition);
        return library;
    }

    /// <summary>
    /// The components for piping drawings, apart from the wiring devices so that neither list gets in the way of the other. A drawing
    /// that needs both can <see cref="Add"/> the one to the other: no id is in both.
    /// </summary>
    public static DeviceLibrary CreatePiping()
    {
        var library = new DeviceLibrary();
        foreach (var definition in PipingSymbols.All) library.Add(definition);
        return library;
    }

    /// <summary>Adds a definition. Ids are unique, because saved diagrams refer to them.</summary>
    public void Add(DeviceDefinition definition)
    {
        if (Find(definition.Id) is not null) throw new ArgumentException($"The library already has a device '{definition.Id}'.");
        if (definition.Terminals.GroupBy(t => t.Id).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new ArgumentException($"Device '{definition.Id}' has two terminals '{twice.Key}'.");
        _definitions.Add(definition);
    }

    public DeviceDefinition? Find(string id) => _definitions.FirstOrDefault(d => d.Id == id);
}
