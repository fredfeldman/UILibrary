using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Saves diagrams as JSON. Devices are stored by the id of their definition, so loading needs a library that has them.</summary>
public static class DiagramJson
{
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Save(WiringDocument document) => JsonSerializer.Serialize(new FileDto(CurrentVersion, document.GridSize,
        [.. document.Devices.Select(d => new DeviceDto(d.Id, d.Definition.Id, d.Tag, d.Position.X, d.Position.Y, d.Rotation == 0 ? null : d.Rotation))],
        [.. document.Wires.Select(w => new WireDto(w.Id, new EndDto(w.From.DeviceId, w.From.TerminalId),
            new EndDto(w.To.DeviceId, w.To.TerminalId), w.Number,
            w.Circuit, w.Voltage, w.Size?.ToString(), w.ColorOverride, w.Length, w.Path?.Points.Select(p => new[] { p.X, p.Y }).ToArray(), w.Service, w.PipeSize, w.KeepsNumber ? true : null))],
        document.SymbolStyle, new ProfileDto(document.ColorProfile.Name, document.ColorProfile.Fallback, document.ColorProfile.IsExample,
            document.ColorProfile.Colors.ToDictionary()),
        document.Sheet is { } s ? new SheetDto(new PaperDto(s.Size.Name, s.Size.Width, s.Size.Height, s.Size.Unit), s.Orientation, s.Margins) : null,
        document.Watermark is { } m ? new WatermarkDto(
            m.Text is { } t ? new MarkTextDto(t.Text, t.IsOn, t.Opacity, t.Angle, t.Size, t.Color) : null,
            m.Logo is { } o ? new MarkLogoDto(o.Image.Data.ToArray(), o.IsOn, o.Opacity, o.Angle, o.Size) : null, m.Layout) : null,
        document.Legend is { } l ? new LegendDto([.. l.Details], l.ShowDetails, l.ShowSymbols, l.ShowWireColors, l.Corner) : null,
        document.Texts.Count == 0 ? null : [.. document.Texts.Select(t => new TextDto(t.Id, t.Text, t.Position.X, t.Position.Y, t.FontSize, t.Width, t.IsBold, t.HasFrame))], document.LastDevice), Options);

    /// <exception cref="InvalidDataException">The text is not a diagram, or refers to a device or terminal the library does not have.</exception>
    public static WiringDocument Load(string json, DeviceLibrary library) => Load(json, library.Find);

    internal static WiringDocument Load(string json, Func<string, DeviceDefinition?> find)
    {
        FileDto? file;
        try { file = JsonSerializer.Deserialize<FileDto>(json, Options); }
        catch (JsonException e) { throw new InvalidDataException("The file is not a wiring diagram: " + e.Message, e); }
        if (file?.Devices is null || file.Wires is null) throw new InvalidDataException("The file is not a wiring diagram.");
        if (file.Version != CurrentVersion)
            throw new InvalidDataException($"The diagram has version {file.Version}; this library reads version {CurrentVersion}.");
        if (!(file.GridSize > 0)) throw new InvalidDataException("The grid size must be positive.");

        if (file.Devices.Any(d => d?.Id is null || d.Type is null) || file.Wires.Any(w => w?.Id is null || w.From is null || w.To is null))
            throw new InvalidDataException("A device or wire in the file is incomplete.");
        if (file.Texts?.Any(t => t?.Id is null || t.Text is null) == true) throw new InvalidDataException("A text in the file is incomplete.");
        if (file.Devices.FirstOrDefault(d => !DiagramDevice.IsRotation(d.Rotation ?? 0)) is { } turned)
            throw new InvalidDataException($"Device '{turned.Id}' is turned by {turned.Rotation} degrees; only 0, 90, 180 and 270 are possible.");
        var missing = file.Devices.Select(d => d.Type).Where(t => find(t) is null).Distinct().ToList();
        if (missing.Count > 0) throw new InvalidDataException("The library has no device: " + string.Join(", ", missing) + ".");
        if (file.Devices.Select(d => d.Id).Concat(file.Wires.Select(w => w.Id)).Concat(file.Texts?.Select(t => t.Id) ?? []).GroupBy(id => id).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new InvalidDataException($"The id '{twice.Key}' is used twice.");

        WireColorProfile profile;
        try
        {
            profile = file.ColorProfile is not { } p ? WireColorProfile.Plain
                : new WireColorProfile(p.Name ?? "", p.Colors ?? [], p.Fallback ?? "BK", p.IsExample);
        }
        catch (ArgumentException e) { throw new InvalidDataException("Color profile: " + e.Message, e); }

        var state = new DiagramState(
            [.. file.Devices.Select(d => new DiagramDevice(d.Id, find(d.Type)!, new Point(d.X, d.Y), d.Tag ?? "") { Rotation = d.Rotation ?? 0 })],
            [.. file.Wires.Select(w => new DiagramWire(w.Id, new(w.From.Device, w.From.Terminal), new(w.To.Device, w.To.Terminal))
            {
                Number = w.Number ?? "", KeepsNumber = w.KeepsNumber == true, Circuit = w.Circuit, Voltage = w.Voltage, Size = ReadSize(w), ColorOverride = w.Color, Length = w.Length, Path = ReadPath(w), Service = w.Service, PipeSize = w.PipeSize,
            })]) { ColorProfile = profile, SymbolStyle = file.SymbolStyle, Sheet = ReadSheet(file.Sheet),
            Watermark = ReadWatermark(file.Watermark), Legend = ReadLegend(file.Legend),
            Texts = [.. (file.Texts ?? []).Select(ReadText)] };
        foreach (var wire in state.Wires)
        {
            foreach (var end in new[] { wire.From, wire.To })
                if (state.FindTerminal(end) is null)
                    throw new InvalidDataException($"Wire '{wire.Id}' ends at {end.DeviceId}:{end.TerminalId}, which does not exist.");
            if (new[] { wire.From, wire.To }.Any(end => state.FindTerminal(end)!.Signal == SignalType.Pipe != wire.IsPipe))
                throw new InvalidDataException($"Wire '{wire.Id}': pipes join pipe ports, and wires join terminals.");
            if (WiringDocument.WhyInvalid(wire) is { } reason) throw new InvalidDataException($"Wire '{wire.Id}': {reason}");
        }
        return new WiringDocument(state, file.LastDevice is > 0 and <= WiringDocument.MaxDevice and var last ? last : 0) { GridSize = file.GridSize };
    }

    private static DiagramText ReadText(TextDto dto)
    {
        var text = new DiagramText(dto.Id, dto.Text, new Point(dto.X, dto.Y)) { FontSize = dto.FontSize, Width = dto.Width, IsBold = dto.IsBold, HasFrame = dto.HasFrame };
        return text.WhyInvalid() is { } reason ? throw new InvalidDataException($"Text '{dto.Id}': {reason}") : text;
    }

    private static DiagramSheet? ReadSheet(SheetDto? dto)
    {
        if (dto is null) return null;
        if (dto.Size is not { Name: { } name } size) throw new InvalidDataException("The sheet in the file is incomplete.");
        var sheet = new DiagramSheet(new PaperSize(name, size.Width, size.Height, size.Unit), dto.Orientation) { Margins = dto.Margins };
        return sheet.WhyInvalid() is { } reason ? throw new InvalidDataException("Sheet: " + reason) : sheet;
    }

    private static DiagramWatermark? ReadWatermark(WatermarkDto? dto)
    {
        if (dto is null) return null;
        var watermark = new DiagramWatermark
        {
            Text = dto.Text is { } text ? new WatermarkText(text.Text ?? "")
                { IsOn = text.IsOn, Opacity = text.Opacity, Angle = text.Angle, Size = text.Size, Color = text.Color } : null,
            Logo = dto.Logo is { } logo ? new WatermarkLogo(WatermarkImage.FromBytes(logo.Image))
                { IsOn = logo.IsOn, Opacity = logo.Opacity, Angle = logo.Angle, Size = logo.Size } : null,
            Layout = dto.Layout,
        };
        return watermark.WhyInvalid() is { } reason ? throw new InvalidDataException("Watermark: " + reason) : watermark;
    }

    private static ProjectLegend? ReadLegend(LegendDto? dto)
    {
        if (dto is null) return null;
        var legend = new ProjectLegend
        {
            Details = [.. dto.Details ?? []], ShowDetails = dto.ShowDetails, ShowSymbols = dto.ShowSymbols,
            ShowWireColors = dto.ShowWireColors, Corner = dto.Corner,
        };
        return legend.WhyInvalid() is { } reason ? throw new InvalidDataException("Legend: " + reason) : legend;
    }

    private static WirePath? ReadPath(WireDto wire) => wire.Path is not { } points ? null
        : points.All(p => p is { Length: 2 }) ? new WirePath(points.Select(p => new Point(p[0], p[1])))
        : throw new InvalidDataException($"Wire '{wire.Id}' has a path with an incomplete point.");

    private static WireSize? ReadSize(WireDto wire)
    {
        try { return wire.Size is null ? null : WireSize.Parse(wire.Size); }
        catch (FormatException e) { throw new InvalidDataException($"Wire '{wire.Id}' has the unknown size '{wire.Size}'.", e); }
    }

    private sealed record FileDto(int Version, double GridSize, DeviceDto[] Devices, WireDto[] Wires,
        SymbolStyle SymbolStyle, ProfileDto? ColorProfile, SheetDto? Sheet, WatermarkDto? Watermark, LegendDto? Legend, TextDto[]? Texts = null, int? LastDevice = null);
    private sealed record TextDto(string Id, string Text, double X, double Y, double FontSize = 12, double? Width = null, bool IsBold = false, bool HasFrame = false);
    private sealed record WatermarkDto(MarkTextDto? Text, MarkLogoDto? Logo, WatermarkLayout Layout);
    private sealed record MarkTextDto(string? Text, bool IsOn, double Opacity, double? Angle, double? Size, string? Color);
    private sealed record MarkLogoDto(byte[]? Image, bool IsOn, double Opacity, double? Angle, double? Size);
    private sealed record LegendDto(LegendDetail[]? Details, bool ShowDetails, bool ShowSymbols, bool ShowWireColors, SheetCorner Corner);
    private sealed record SheetDto(PaperDto? Size, SheetOrientation Orientation, SheetMargins Margins);
    private sealed record PaperDto(string? Name, double Width, double Height, PaperUnit Unit);
    private sealed record ProfileDto(string? Name, string? Fallback, bool IsExample, Dictionary<CircuitType, string>? Colors);
    private sealed record DeviceDto(string Id, string Type, string? Tag, double X, double Y, int? Rotation = null);
    private sealed record WireDto(string Id, EndDto From, EndDto To, string? Number,
        CircuitType Circuit, double? Voltage, string? Size, string? Color, double? Length, double[][]? Path = null, PipeService? Service = null, string? PipeSize = null, bool? KeepsNumber = null);
    private sealed record EndDto(string Device, string Terminal);
}
