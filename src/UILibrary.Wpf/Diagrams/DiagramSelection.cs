using System.ComponentModel;
using System.Globalization;

namespace UILibrary.Wpf.Diagrams;

/// <summary>What the inspector shows and edits. Each change made through it is one undo step.</summary>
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

    public string Title => Device?.Definition.Name ?? (Wire is { } line ? line.IsPipe ? "Pipe" : "Wire" : HasText ? "Text" : Count > 1 ? $"{Count} selected" : "Nothing selected");
    public string? PartText => Device is { Definition: var d } && $"{d.Manufacturer} {d.PartNumber}".Trim() is { Length: > 0 } part ? part : null;
    public string? Notes => Device?.Definition.Notes;
    public string? Source => Device?.Definition.Source is { } source ? (Device.Definition.Terminals.Any(t => t.Signal == SignalType.Pipe) ? "Data from " : "Terminals from ") + source : null;
    public string? EndsText => Wire is { } wire ? $"{_document.State.NameOf(wire.From)}  →  {_document.State.NameOf(wire.To)}" : null;

    public string Tag
    {
        get => Device?.Tag ?? "";
        set { if (Device is { } device) _document.SetTag(device.Id, value.Trim()); }
    }

    /// <summary>The choices for <see cref="Rotation"/>.</summary>
    public static IReadOnlyList<int> Rotations { get; } = [0, 90, 180, 270];

    /// <summary>Of the selected device, in degrees clockwise.</summary>
    public int? Rotation
    {
        get => Device?.Rotation;
        set { if (value is { } to && Device is { } device) _document.Rotate([device.Id], to - device.Rotation); }
    }

    /// <summary>Whether part of the selected wire was moved by hand.</summary>
    public bool HasPath => Wire?.Path is not null;

    public string WireNumber
    {
        get => Wire?.Number ?? "";
        set => Update(w => w with { Number = value.Trim() });
    }

    public CircuitType? Circuit
    {
        get => Wire?.Circuit;
        set { if (value is { } circuit) Update(w => w with { Circuit = circuit }); }
    }

    public PipeService? Service
    {
        get => Wire?.Service;
        set { if (value is { } service) Update(w => w with { Service = service }); }
    }

    /// <summary>Free text such as "1 1/8 in". Empty means not known.</summary>
    public string PipeSize
    {
        get => Wire?.PipeSize ?? "";
        set => Update(w => w with { PipeSize = string.IsNullOrWhiteSpace(value) ? null : value.Trim() });
    }

    public decimal? Voltage
    {
        get => (decimal?)Wire?.Voltage;
        set => Update(w => w with { Voltage = (double?)value });
    }

    /// <summary>Text such as "1.5 mm²" or "14 AWG". Empty means not known.</summary>
    /// <exception cref="FormatException">The text is not a wire size.</exception>
    public string Size
    {
        get => Wire?.Size?.ToString(CultureInfo.CurrentCulture) ?? "";
        set
        {
            WireSize? size = string.IsNullOrWhiteSpace(value) ? null : WireSize.Parse(value, CultureInfo.CurrentCulture);
            Update(w => w with { Size = size });
        }
    }

    /// <summary>The wire's own color code, or "" when it follows the profile.</summary>
    public string? ColorOverride
    {
        get => Wire is { } wire ? wire.ColorOverride ?? "" : null;
        set { if (value is not null) Update(w => w with { ColorOverride = value == "" ? null : value }); }
    }

    /// <summary>The resulting color, and the profile when that decides it.</summary>
    public string? ColorText => Wire is not { } wire ? null : wire.ColorOverride is not null ? wire.IsPipe ? "Color set for this pipe" : "Color set for this wire"
        : wire.Service is { } service ? $"{PipeServices.Of(service).Color} for its service (not from a standard)"
        : $"{_document.State.ColorOf(wire)} from profile: {_document.ColorProfile.Name}{(_document.ColorProfile.IsExample ? " (example, not from a standard)" : "")}";

    public decimal? WireLength
    {
        get => (decimal?)Wire?.Length;
        set => Update(w => w with { Length = (double?)value });
    }

    /// <exception cref="ArgumentException">The text is empty or too long.</exception>
    public string TextContent
    {
        get => Text?.Text ?? "";
        set => Update(t => t with { Text = value });
    }

    public decimal? TextFontSize
    {
        get => (decimal?)Text?.FontSize;
        set { if (value is { } size) Update(t => t with { FontSize = (double)size }); }
    }

    /// <summary>Null when the text is as wide as its longest line.</summary>
    public decimal? TextWidth
    {
        get => (decimal?)Text?.Width;
        set => Update(t => t with { Width = (double?)value });
    }

    public bool IsTextBold
    {
        get => Text is { IsBold: true };
        set => Update(t => t with { IsBold = value });
    }

    public bool HasTextFrame
    {
        get => Text is { HasFrame: true };
        set => Update(t => t with { HasFrame = value });
    }

    internal void Set(WiringDocument document, IEnumerable<string> ids)
    {
        _document = document;
        var known = document.Devices.Select(d => d.Id).Concat(document.Wires.Select(w => w.Id)).Concat(document.Texts.Select(t => t.Id)).ToHashSet();
        _ids = ids.Where(known.Contains).ToHashSet();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private void Update(Func<DiagramText, DiagramText> change)
    {
        if (Text is { } text) _document.UpdateText(text.Id, change);
    }

    private void Update(Func<DiagramWire, DiagramWire> change)
    {
        if (Wire is { } wire) _document.UpdateWire(wire.Id, change);
    }
}
