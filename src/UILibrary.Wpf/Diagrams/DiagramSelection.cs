using System.ComponentModel;
using System.Globalization;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Shown in the empty fields of the inspector: what to type, or that the selected things differ.</summary>
public sealed record DiagramHints(string? Tag, string? Rotation, string? Number, string? Circuit, string? Voltage, string? Size, string? Color, string? Length, string? Service, string? PipeSize, string? FontSize, string? Width);

/// <summary>
/// What the inspector shows and edits. With several things of one kind selected, a property has the value that they share, and setting it changes all of them.
/// Each change made through it is one undo step.
/// </summary>
public sealed class DiagramSelection : INotifyPropertyChanged
{
    private WiringDocument _document = new();
    private HashSet<string> _ids = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Ids of the selected devices, wires and texts.</summary>
    public IReadOnlySet<string> Ids => _ids;
    public int Count => _ids.Count;
    /// <summary>The selected device, when it is the only thing selected.</summary>
    public DiagramDevice? Device => Count == 1 ? _document.Devices.FirstOrDefault(d => _ids.Contains(d.Id)) : null;
    /// <summary>The selected wire, when it is the only thing selected.</summary>
    public DiagramWire? Wire => Count == 1 ? _document.Wires.FirstOrDefault(w => _ids.Contains(w.Id)) : null;
    /// <summary>The selected text, when it is the only thing selected.</summary>
    public DiagramText? Text => Count == 1 ? _document.Texts.FirstOrDefault(t => _ids.Contains(t.Id)) : null;
    public bool IsEmpty => Count == 0;
    public bool HasDevice => Device is not null;
    public bool HasWire => Wire is { IsPipe: false };
    public bool HasPipe => Wire is { IsPipe: true };

    public bool HasText => Text is not null;

    /// <summary>All selected devices.</summary>
    public IReadOnlyList<DiagramDevice> Devices { get; private set; } = [];
    /// <summary>All selected wires and pipes.</summary>
    public IReadOnlyList<DiagramWire> Wires { get; private set; } = [];
    /// <summary>All selected texts.</summary>
    public IReadOnlyList<DiagramText> Texts { get; private set; } = [];
    public bool HasDevices => Devices.Count > 0;
    /// <summary>Whether wires are selected, and no pipe.</summary>
    public bool HasWires => Wires.Count > 0 && Wires.All(w => !w.IsPipe);
    /// <summary>Whether pipes are selected, and no wire.</summary>
    public bool HasPipes => Wires.Count > 0 && Wires.All(w => w.IsPipe);
    public bool HasTexts => Texts.Count > 0;

    public DiagramHints Hints => new(Hint(Devices, d => d.Tag), Hint(Devices, d => d.Rotation), Hint(Wires, w => w.Number), Hint(Wires, w => w.Circuit), Hint(Wires, w => w.Voltage),
        Hint(Wires, w => w.Size, "1.5 mm² or 14 AWG"), Hint(Wires, w => w.ColorOverride), Hint(Wires, w => w.Length), Hint(Wires, w => w.Service), Hint(Wires, w => w.PipeSize, UiTexts.Get("1 1/8 in or DN 25")),
        Hint(Texts, t => t.FontSize), Hint(Texts, t => t.Width, UiTexts.Get("As wide as the text")));

    private static string? Hint<TItem, T>(IReadOnlyList<TItem> items, Func<TItem, T> value, string? usual = null) => IsSame(items, value) ? usual : UiTexts.Get("Several values");
    private static bool IsSame<TItem, T>(IReadOnlyList<TItem> items, Func<TItem, T> value) => items.Skip(1).All(i => EqualityComparer<T>.Default.Equals(value(i), value(items[0])));
    // The default when nothing is selected or the values differ.
    private static T? Shared<TItem, T>(IReadOnlyList<TItem> items, Func<TItem, T> value) => items.Count > 0 && IsSame(items, value) ? value(items[0]) : default;

    public string Title => Count == 1 ? Device?.Definition.Name ?? (HasPipe ? UiTexts.Get("Pipe") : HasWire ? UiTexts.Get("Wire") : UiTexts.Get("Text")) : Count == 0 ? UiTexts.Get("Nothing selected")
        : string.Join(", ", new[] { Many(Devices.Count, UiTexts.Get("1 device"), UiTexts.Get("{0} devices")), Many(Wires.Count(w => !w.IsPipe), UiTexts.Get("1 wire"), UiTexts.Get("{0} wires")),
            Many(Wires.Count(w => w.IsPipe), UiTexts.Get("1 pipe"), UiTexts.Get("{0} pipes")), Many(Texts.Count, UiTexts.Get("1 text"), UiTexts.Get("{0} texts")) }.Where(t => t != ""));

    private static string Many(int count, string one, string many) => count == 0 ? "" : count == 1 ? one : many.Replace("{0}", count.ToString(CultureInfo.CurrentCulture), StringComparison.Ordinal);
    public string? PartText => Device is { Definition: var d } && $"{d.Manufacturer} {d.PartNumber}".Trim() is { Length: > 0 } part ? part : null;
    public string? Notes => Device?.Definition.Notes;
    public string? Source => Device?.Definition.Source is { } source ? (Device.Definition.Terminals.Any(t => t.Signal == SignalType.Pipe) ? UiTexts.Get("Data from ") : UiTexts.Get("Terminals from ")) + source : null;
    public string? EndsText => Wire is { } wire ? $"{_document.State.NameOf(wire.From)}  →  {_document.State.NameOf(wire.To)}" : null;

    public string Tag
    {
        get => Shared(Devices, d => d.Tag) ?? "";
        set => _document.SetTags(Devices.ToDictionary(d => d.Id, _ => value.Trim()));
    }

    /// <summary>The choices for <see cref="Rotation"/>.</summary>
    public static IReadOnlyList<int> Rotations { get; } = [0, 90, 180, 270];

    /// <summary>In degrees clockwise.</summary>
    public int? Rotation
    {
        get => Shared(Devices, d => (int?)d.Rotation);
        set
        {
            if (value is not { } to) return;
            var turns = Devices.GroupBy(d => to - d.Rotation, d => d.Id).ToList();
            _document.AsOneStep(() => { foreach (var turn in turns) _document.Rotate(turn, turn.Key); });
        }
    }

    /// <summary>Whether part of a selected wire was moved by hand.</summary>
    public bool HasPath => Wires.Any(w => w.Path is not null);

    public string WireNumber
    {
        get => Shared(Wires, w => w.Number) ?? "";
        set => Update(w => value.Trim() is var number && number == w.Number ? w : w with { Number = number, KeepsNumber = number != "" && !w.IsPipe });
    }

    /// <summary>Whether renumbering a project leaves the number of the selected wires. Typing a number turns it on.</summary>
    public bool KeepsWireNumber
    {
        get => Wires.Count > 0 && Wires.All(w => w.KeepsNumber);
        set => Update(w => w with { KeepsNumber = value && w.Number != "" && !w.IsPipe });
    }

    public CircuitType? Circuit
    {
        get => Shared(Wires, w => (CircuitType?)w.Circuit);
        set { if (value is { } circuit) Update(w => w with { Circuit = circuit }); }
    }

    public PipeService? Service
    {
        get => Shared(Wires, w => w.Service);
        set { if (value is { } service) Update(w => w with { Service = service }); }
    }

    /// <summary>Free text such as "1 1/8 in". Empty means not known.</summary>
    public string PipeSize
    {
        get => Shared(Wires, w => w.PipeSize) ?? "";
        set => Update(w => w with { PipeSize = string.IsNullOrWhiteSpace(value) ? null : value.Trim() });
    }

    public decimal? Voltage
    {
        get => (decimal?)Shared(Wires, w => w.Voltage);
        set => Update(w => w with { Voltage = (double?)value });
    }

    /// <summary>Text such as "1.5 mm²" or "14 AWG". Empty means not known.</summary>
    /// <exception cref="FormatException">The text is not a wire size.</exception>
    public string Size
    {
        get => Shared(Wires, w => w.Size)?.ToString(CultureInfo.CurrentCulture) ?? "";
        set
        {
            WireSize? size = string.IsNullOrWhiteSpace(value) ? null : WireSize.Parse(value, CultureInfo.CurrentCulture);
            Update(w => w with { Size = size });
        }
    }

    /// <summary>The wire's own color code, or "" when it follows the profile.</summary>
    public string? ColorOverride
    {
        get => Shared(Wires, w => w.ColorOverride ?? "");
        set { if (value is not null) Update(w => w with { ColorOverride = value == "" ? null : value }); }
    }

    /// <summary>The resulting color, and the profile when that decides it.</summary>
    public string? ColorText => Shared(Wires, TextOfColor);

    private string TextOfColor(DiagramWire wire) => wire.ColorOverride is not null ? wire.IsPipe ? UiTexts.Get("Color set for this pipe") : UiTexts.Get("Color set for this wire")
        : wire.Service is { } service ? UiTexts.Fill($"{PipeServices.Of(service).Color} for its service (not from a standard)")
        : UiTexts.Fill($"{_document.State.ColorOf(wire)} from profile: {_document.ColorProfile.Name}{(_document.ColorProfile.IsExample ? UiTexts.Get(" (example, not from a standard)") : "")}");

    public decimal? WireLength
    {
        get => (decimal?)Shared(Wires, w => w.Length);
        set => Update(w => w with { Length = (double?)value });
    }

    /// <exception cref="ArgumentException">The text is empty or too long.</exception>
    public string TextContent
    {
        get => Text?.Text ?? "";
        set { if (Text is { } text) _document.UpdateText(text.Id, t => t with { Text = value }); }
    }

    public decimal? TextFontSize
    {
        get => (decimal?)Shared(Texts, t => (double?)t.FontSize);
        set { if (value is { } size) Update(t => t with { FontSize = (double)size }); }
    }

    /// <summary>Null when the text is as wide as its longest line.</summary>
    public decimal? TextWidth
    {
        get => (decimal?)Shared(Texts, t => t.Width);
        set => Update(t => t with { Width = (double?)value });
    }

    public bool IsTextBold
    {
        get => HasTexts && Texts.All(t => t.IsBold);
        set => Update(t => t with { IsBold = value });
    }

    public bool HasTextFrame
    {
        get => HasTexts && Texts.All(t => t.HasFrame);
        set => Update(t => t with { HasFrame = value });
    }

    internal void Set(WiringDocument document, IEnumerable<string> ids)
    {
        _document = document;
        var known = document.Devices.Select(d => d.Id).Concat(document.Wires.Select(w => w.Id)).Concat(document.Texts.Select(t => t.Id)).ToHashSet();
        _ids = ids.Where(known.Contains).ToHashSet();
        Devices = document.State.Devices.FindAll(d => _ids.Contains(d.Id));
        Wires = document.State.Wires.FindAll(w => _ids.Contains(w.Id));
        Texts = document.State.Texts.FindAll(t => _ids.Contains(t.Id));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private void Update(Func<DiagramText, DiagramText> change)
    {
        var texts = Texts;
        _document.AsOneStep(() => { foreach (var text in texts) _document.UpdateText(text.Id, change); });
    }

    private void Update(Func<DiagramWire, DiagramWire> change)
    {
        // Wires and pipes have different properties, so nothing is changed when both are selected.
        if (!HasWires && !HasPipes) return;
        var chosen = Wires.Select(w => w.Id).ToHashSet();
        _document.UpdateWires(w => chosen.Contains(w.Id) ? change(w) : w);
    }
}
