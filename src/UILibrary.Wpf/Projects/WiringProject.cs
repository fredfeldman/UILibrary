using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Projects;

/// <summary>Where a component is.</summary>
public enum MountingPlace
{
    /// <summary>On the mounting plate.</summary>
    Plate,
    /// <summary>In the door or a wall of the enclosure.</summary>
    Door,
    /// <summary>Outside the enclosure, on the machine or in the pipes.</summary>
    Field,
}

/// <summary>A part that is bought but not drawn, such as an end clamp, a marker or the enclosure.</summary>
public sealed record Accessory(string? Manufacturer, string? PartNumber, string Description, int Quantity = 1);

/// <summary>What the user entered about a component. Null follows the device library.</summary>
public sealed record PartInfo(string? Manufacturer = null, string? PartNumber = null, string? Description = null)
{
    /// <summary>Null follows the kind of device.</summary>
    public MountingPlace? Place { get; init; }
    /// <summary>The same as <see cref="Place"/>, without telling door and field apart. False leaves a component on the door there.</summary>
    public bool? OnPlate
    {
        get => Place is { } place ? place == MountingPlace.Plate : null;
        init => Place = value switch { null => null, true => MountingPlace.Plate, false => Place == MountingPlace.Door ? Place : MountingPlace.Field };
    }
    private readonly ImmutableList<Accessory> _accessories = [];
    /// <summary>Parts that come with it, for the parts list.</summary>
    public ImmutableList<Accessory> Accessories { get => _accessories; init => _accessories = value ?? []; }
    /// <summary>In amperes: the rating or setting of a fuse or breaker, or the full-load current of a motor or heater. Only for checks against a <see cref="WiringStandard"/>.</summary>
    public double? RatedCurrent { get; init; }
    /// <summary>What it gives off inside the panel at full load, in watts, for <see cref="ProjectHeat"/>. Null follows the device library.</summary>
    public double? HeatLoss { get; init; }

    public bool Equals(PartInfo? other) => other is not null && (Manufacturer, PartNumber, Description, Place, RatedCurrent, HeatLoss) == (other.Manufacturer, other.PartNumber, other.Description, other.Place, other.RatedCurrent, other.HeatLoss)
        && Accessories.SequenceEqual(other.Accessories);
    public override int GetHashCode() => HashCode.Combine(Manufacturer, PartNumber, Description, Place, RatedCurrent, HeatLoss, Accessories.Count);
}

/// <summary>One drawing of a project.</summary>
public sealed class ProjectSheet(string id, string title, WiringDocument document)
{
    public string Id { get; } = id;
    public string Title { get; internal set; } = title;
    public WiringDocument Document { get; } = document;
}

/// <summary>
/// A panel: its sheets, the layout of its mounting plate and what the user entered about its parts. A tag that is on several sheets is
/// one component, and off-page references with one name are one potential. An app derives from it to add data of its own.
/// </summary>
public class WiringProject
{
    /// <summary>For <see cref="SetPart"/>: the panel as a whole. Its <see cref="PartInfo.Accessories"/> are parts that belong to no component, such as the enclosure.</summary>
    public const string PanelKey = "";

    private readonly ObservableCollection<ProjectSheet> _sheets = [];
    private readonly Dictionary<string, PartInfo> _parts = [];
    private readonly Dictionary<string, string> _ioComments = [];
    private readonly List<string> _details = [];
    private ProjectIndex? _index;
    private int _lastSheet;

    public WiringProject(DeviceLibrary library)
    {
        Library = library;
        Sheets = new ReadOnlyObservableCollection<ProjectSheet>(_sheets);
        Layout.Changed += (_, _) => Touch();
    }

    public DeviceLibrary Library { get; }
    public ReadOnlyObservableCollection<ProjectSheet> Sheets { get; }
    public PanelLayout Layout { get; } = new();
    public DrawingConvention Convention { get; private set; }
    public WireNumbering Numbering { get; private set; }
    public WireColorProfile Colors { get; private set; } = WireColorProfile.Plain;
    /// <summary>Standards that <see cref="ProjectChecks"/> compares the drawings with. None to begin with.</summary>
    public IReadOnlyList<WiringStandard> Standards { get; private set; } = [];
    public IReadOnlyDictionary<string, PartInfo> Parts => _parts;
    /// <summary>The maker whose parts <see cref="ProjectLists.Bom"/> puts first. Null for none.</summary>
    public string? FirstManufacturer { get; init; }

    /// <summary>Notes on controller inputs and outputs, by <see cref="IoKey"/>.</summary>
    public IReadOnlyDictionary<string, string> IoComments => _ioComments;
    /// <summary>Keys of the components with a detail drawing. One that is deleted stays here, so that undo brings its drawing back.</summary>
    public IReadOnlyList<string> Details => _details;
    public bool IsDirty { get; private set; }

    /// <summary>Raised after any edit, also one on a sheet or in the layout.</summary>
    public event EventHandler? Changed;

    /// <summary>Components, potentials and references worked out from all sheets.</summary>
    public ProjectIndex Index => _index ??= new ProjectIndex(this);

    public int NumberOf(ProjectSheet sheet) => _sheets.IndexOf(sheet) + 1;

    /// <summary>Adds an empty sheet of the same size as the last one, or A3.</summary>
    public ProjectSheet AddSheet(string title, PaperSize? size = null)
    {
        var paper = _sheets.LastOrDefault()?.Document.Sheet;
        if (size is not null || paper is null)
            paper = new DiagramSheet(size ?? PaperSizes.Find(Convention == DrawingConvention.Iec ? "A3" : "ANSI B")!) { Margins = new(12, 10, 10, 10) };
        var document = new WiringDocument
        {
            Sheet = paper, ColorProfile = Colors, SymbolStyle = Conventions.SymbolsOf(Convention),
            Legend = new ProjectLegend { ShowSymbols = false, ShowWireColors = false },
        };
        var sheet = Attach(new ProjectSheet(NewSheetId(), title, document));
        SyncTitleBlocks();
        document.ClearHistory();
        Touch();
        return sheet;
    }

    /// <summary>Adds a sheet with its drawing, such as one from a file.</summary>
    public ProjectSheet Attach(ProjectSheet sheet)
    {
        if (_sheets.Any(s => s.Id == sheet.Id)) throw new ArgumentException($"The project already has a sheet with the id {sheet.Id}.", nameof(sheet));
        var document = sheet.Document;
        document.OtherTags = () => _sheets.Where(s => s != sheet).SelectMany(s => s.Document.Devices).Select(d => d.Tag);
        document.OtherWireNumbers = () => _sheets.Where(s => s != sheet).SelectMany(s => s.Document.Wires).Select(w => w.Number);
        document.NewWireNumber = used => Numbering == WireNumbering.BySheet && _sheets.Contains(sheet) ? NextOnSheet(sheet, used) : null;
        // What was entered for a deleted device stays, so that undo brings it back.
        document.KeepsDataOf = id => KeepsData($"{sheet.Id}/{id}");
        document.TagFormat = (definition, number) => Conventions.TagOf(Convention, definition, number);
        document.Changed += OnSheetEdited;
        _sheets.Add(sheet);
        if (sheet.Id.StartsWith('s') && int.TryParse(sheet.Id.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= WiringDocument.MaxDevice) _lastSheet = Math.Max(_lastSheet, n);
        return sheet;
    }

    public void RenameSheet(ProjectSheet sheet, string title)
    {
        if (title.Trim() is not { Length: > 0 } name || name == sheet.Title) return;
        sheet.Title = name;
        SyncTitleBlocks();
        Touch();
    }

    public void MoveSheet(ProjectSheet sheet, int by)
    {
        var from = _sheets.IndexOf(sheet);
        var to = Math.Clamp(from + by, 0, _sheets.Count - 1);
        if (from < 0 || from == to) return;
        _sheets.Move(from, to);
        SyncTitleBlocks();
        Touch();
    }

    /// <summary>Removes a sheet with everything on it. This cannot be undone. A project keeps at least one sheet.</summary>
    public void RemoveSheet(ProjectSheet sheet)
    {
        if (_sheets.Count < 2 || !_sheets.Remove(sheet)) return;
        sheet.Document.Changed -= OnSheetEdited;
        SyncTitleBlocks();
        Touch();
    }

    /// <summary>Chooses the symbols on all sheets, and how new devices are tagged. The drawings get no undo step for it.</summary>
    public void SetConvention(DrawingConvention convention)
    {
        if (convention == Convention) return;
        Convention = convention;
        foreach (var sheet in _sheets) sheet.Document.ReplaceSymbolStyle(Conventions.SymbolsOf(convention));
        Touch();
    }

    public void SetNumbering(WireNumbering numbering)
    {
        if (numbering == Numbering) return;
        Numbering = numbering;
        Touch();
    }

    /// <summary>Gives the wires on all sheets their colors. The drawings get no undo step for it.</summary>
    public void SetColors(WireColorProfile colors)
    {
        Colors = colors;
        foreach (var sheet in _sheets) sheet.Document.ReplaceColorProfile(colors);
        Touch();
    }

    /// <summary>Chooses the standards to check against. The wire colors stay: use <see cref="SetColors"/> with <see cref="WiringStandard.Colors"/> to take over those of a standard.</summary>
    public void SetStandards(IEnumerable<WiringStandard> standards)
    {
        var chosen = standards.DistinctBy(s => s.Id).ToList();
        if (chosen.SequenceEqual(Standards)) return;
        Standards = chosen;
        Touch();
    }

    /// <summary>Keeps what the user entered about a component.</summary>
    /// <param name="componentKey">Its <see cref="Component.Key"/>, or <see cref="PanelKey"/>.</param>
    /// <param name="part">Replaces what was there. An empty one removes it.</param>
    public void SetPart(string componentKey, PartInfo part)
    {
        if (_parts.GetValueOrDefault(componentKey) == part) return;
        if (part == new PartInfo()) _parts.Remove(componentKey);
        else _parts[componentKey] = part;
        Touch();
    }

    /// <summary>Gives components a drawing with all their connections.</summary>
    public void AddDetails(IEnumerable<Component> components)
    {
        var added = components.Where(c => ComponentDetail.CanHave(c) && !Index.Details.Contains(c)).Select(c => c.Key).ToList();
        if (added.Count == 0) return;
        _details.AddRange(added);
        Touch();
    }

    public void RemoveDetail(Component component)
    {
        if (_details.RemoveAll(k => Index.FindComponent(k) == component) > 0) Touch();
    }

    public static string IoKey(string componentKey, string terminal) => $"{componentKey}:{terminal}";

    public void SetIoComment(string key, string comment)
    {
        if (_ioComments.GetValueOrDefault(key, "") == comment.Trim()) return;
        if (comment.Trim() == "") _ioComments.Remove(key);
        else _ioComments[key] = comment.Trim();
        Touch();
    }

    /// <summary>Gives every potential one number across all sheets. Protective earth becomes PE. One undo step per sheet.</summary>
    /// <param name="keepChosen">Leaves numbers with <see cref="DiagramWire.KeepsNumber"/>. The other wires of such a potential take its number, and no other potential gets it.</param>
    public void RenumberWires(bool keepChosen = true)
    {
        bool IsKept(DiagramWire w) => keepChosen && w.KeepsNumber && w.Number != "";
        var taken = _sheets.SelectMany(s => s.Document.Wires).Where(IsKept).Select(w => w.Number).ToHashSet();
        var numbers = new Dictionary<(string Sheet, string Wire), string>();
        var nets = Index.Nets.Where(n => n.Wires.Count > 0).ToList();
        var bySheet = nets.Where(n => !n.IsEarth).GroupBy(n => n.Wires[0].SheetNumber).ToDictionary(g => g.Key, g => g.Count());
        // A fixed width keeps sheet 1, wire 101 apart from sheet 11, wire 01.
        var width = Math.Max(2, bySheet.Values.DefaultIfEmpty().Max().ToString(CultureInfo.InvariantCulture).Length);
        var next = new Dictionary<int, int>();
        foreach (var net in nets)
        {
            var group = Numbering == WireNumbering.BySheet ? net.Wires[0].SheetNumber : 0;
            string number;
            if (net.Wires.FirstOrDefault(w => IsKept(w.Wire)) is { } chosen) number = chosen.Wire.Number;
            else if (net.IsEarth) number = "PE";
            else
                do
                {
                    var n = next[group] = next.GetValueOrDefault(group) + 1;
                    number = group == 0 ? n.ToString(CultureInfo.InvariantCulture) : group.ToString(CultureInfo.InvariantCulture) + n.ToString("D" + width, CultureInfo.InvariantCulture);
                }
                while (taken.Contains(number));
            foreach (var wire in net.Wires) numbers[(wire.Sheet.Id, wire.Wire.Id)] = number;
        }
        foreach (var sheet in _sheets)
            sheet.Document.UpdateWires(w => numbers.TryGetValue((sheet.Id, w.Id), out var number) && !IsKept(w) ? w with { Number = number, KeepsNumber = false } : w);
    }

    // The number after the highest one of the sheet, as RenumberWires makes them.
    private string NextOnSheet(ProjectSheet sheet, IReadOnlySet<string> used)
    {
        static string PrefixOf(int sheet) => sheet.ToString(CultureInfo.InvariantCulture);
        static bool IsDigits(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);
        // How many digits come after the number of the sheet, in most of the numbers.
        var width = _sheets.SelectMany((s, i) => s.Document.Wires.Where(w => IsDigits(w.Number) && w.Number.StartsWith(PrefixOf(i + 1), StringComparison.Ordinal)).Select(w => w.Number.Length - PrefixOf(i + 1).Length))
            .Where(n => n >= 2).GroupBy(n => n).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault(2);
        var prefix = PrefixOf(NumberOf(sheet));
        var n = used.Where(u => u.Length == prefix.Length + width && IsDigits(u) && u.StartsWith(prefix, StringComparison.Ordinal))
            .Select(u => int.TryParse(u.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var last) ? last : 0).DefaultIfEmpty().Max();
        string number;
        do number = prefix + (++n).ToString("D" + width, CultureInfo.InvariantCulture);
        while (used.Contains(number));
        return number;
    }

    /// <summary>Gives every device a new tag in reading order. Symbols that shared a tag still do; off-page references keep their names.</summary>
    public void RetagDevices()
    {
        var tags = new Dictionary<string, Dictionary<string, string>>();
        var kept = Index.Components.Where(c => c.Tag != "" && KeepsTag(c)).ToHashSet();
        var used = new HashSet<string>(Index.Links.Select(l => l.Key).Concat(kept.Select(c => c.Tag)), StringComparer.OrdinalIgnoreCase);
        foreach (var component in Index.Components.Where(c => !kept.Contains(c)))
        {
            var n = 1;
            string tag;
            while (!used.Add(tag = Conventions.TagOf(Convention, component.Definition, n))) n++;
            foreach (var place in component.Places)
            {
                if (!tags.TryGetValue(place.Sheet.Id, out var onSheet)) tags[place.Sheet.Id] = onSheet = [];
                onSheet[place.Device.Id] = tag;
            }
        }
        foreach (var sheet in _sheets)
            if (tags.TryGetValue(sheet.Id, out var changes)) sheet.Document.SetTags(changes);
    }

    /// <summary>Puts a reference with the same name on another sheet, near the top left, and returns it.</summary>
    public DiagramDevice ContinueOn(ProjectSheet target, DiagramDevice link)
    {
        if (link.Definition.Kind != DeviceKind.OffPageReference) throw new ArgumentException("Only an off-page reference can continue on another sheet.", nameof(link));
        var frame = target.Document.Sheet?.Frame ?? new System.Windows.Rect(0, 0, 1600, 1100);
        var spot = new System.Windows.Rect(frame.X + 100, frame.Y + 30, 40, 40);
        while (target.Document.Devices.Any(d => System.Windows.Rect.Inflate(d.Bounds, 40, 10).IntersectsWith(spot)))
        {
            spot.X += 20;
            if (spot.Right > frame.Right - 20) (spot.X, spot.Y) = (frame.X + 100, spot.Y + 60);
        }
        return target.Document.AddDevice(OffPageReferences.Up, spot.TopLeft, link.Tag);
    }

    /// <summary>
    /// Moves devices with the wires between them, and texts, to another sheet. A wire to a device that stays is cut in two, joined by a
    /// new off-page reference on both sheets. References that only the moved devices use go along, and a pair of references
    /// that meets on one sheet becomes a wire again. Modules that share an expansion chain always move together, because their
    /// connector cannot go through a reference. This cannot be undone, so it also clears the undo steps of both sheets.
    /// </summary>
    /// <returns>The moved devices, on their new sheet.</returns>
    public IReadOnlyList<DiagramDevice> MoveDevices(ProjectSheet source, IEnumerable<string> ids, ProjectSheet target)
    {
        if (source == target) throw new ArgumentException("The devices are on that sheet already.", nameof(target));
        var before = source.Document.State;
        var asked = ids.ToHashSet();
        var texts = before.Texts.Where(t => asked.Contains(t.Id)).ToList();
        var chosen = before.Devices.Select(d => d.Id).Intersect(asked).ToHashSet();
        bool IsBus(DiagramWire w) => before.FindTerminal(w.From)!.Signal == SignalType.ExpansionBus;
        while (before.Wires.Find(w => IsBus(w) && chosen.Contains(w.From.DeviceId) != chosen.Contains(w.To.DeviceId)) is { } chain)
            chosen.UnionWith([chain.From.DeviceId, chain.To.DeviceId]);
        if (chosen.Count + texts.Count == 0) return [];
        var links = before.Devices.Where(d => d.Definition.Kind == DeviceKind.OffPageReference && !chosen.Contains(d.Id) && before.Wires.Exists(w => w.Touches(d.Id))
            && before.Wires.Where(w => w.Touches(d.Id)).All(w => chosen.Contains(w.From.DeviceId) || chosen.Contains(w.To.DeviceId))).Select(d => d.Id).ToList();
        chosen.UnionWith(links);
        var devices = before.Devices.Where(d => chosen.Contains(d.Id)).ToList();

        var (shifts, fits) = devices.Count == 0 ? ([], true) : PlacesFor(target.Document, devices, before.Wires.Where(w => IsBus(w) || links.Contains(w.From.DeviceId) || links.Contains(w.To.DeviceId)));
        var within = fits ? target.Document.Sheet?.Frame : null;

        var (snapSource, snapTarget) = (source.Document.SnapToGrid, target.Document.SnapToGrid);
        source.Document.SnapToGrid = target.Document.SnapToGrid = false; // everything keeps its exact place
        var moved = new Dictionary<string, DiagramDevice>();
        try
        {
            source.Document.Delete([.. chosen, .. texts.Select(t => t.Id)]);
            foreach (var text in texts)
            {
                // A comment stays beside the device it was nearest to.
                var near = devices.MinBy(d => (d.Bounds.TopLeft + (System.Windows.Vector)d.Size / 2 - text.Position).Length);
                var there = text.Position + (near is null ? default : shifts[near.Id]);
                target.Document.UpdateText(target.Document.AddText(text.Text, there).Id, _ => text with { Position = there });
            }
            foreach (var device in devices)
                moved[device.Id] = Put(target.Document, device.Definition, device.Position + shifts[device.Id], device.Tag, device.Rotation);
            foreach (var wire in before.Wires)
            {
                var (from, to) = (chosen.Contains(wire.From.DeviceId), chosen.Contains(wire.To.DeviceId));
                if (!from && !to) continue;
                TerminalRef There(TerminalRef end) => end with { DeviceId = moved[end.DeviceId].Id };
                if (from && to) Draw(target.Document, There(wire.From), There(wire.To), wire with { Path = wire.Path is { } path && shifts[wire.From.DeviceId] is var shift && shift == shifts[wire.To.DeviceId] ? new WirePath(path.Points.Select(p => p + shift)) : null });
                else
                {
                    var (stays, goes) = from ? (wire.To, There(wire.From)) : (wire.From, There(wire.To));
                    var half = wire with { Length = wire.Length / 2, Path = null };
                    var here = PutReference(source.Document, stays, null, source.Document.Sheet?.Frame);
                    Draw(source.Document, stays, new(here.Id, OffPageReferences.Terminal), half);
                    var there = PutReference(target.Document, goes, here.Tag, within);
                    Draw(target.Document, new(there.Id, OffPageReferences.Terminal), goes, half);
                }
            }
            JoinReferences(target.Document);
        }
        finally { (source.Document.SnapToGrid, target.Document.SnapToGrid) = (snapSource, snapTarget); }

        // What was entered for a component follows it.
        var keys = moved.ToDictionary(m => $"{source.Id}/{m.Key}", m => $"{target.Id}/{m.Value.Id}");
        foreach (var (old, key) in keys)
            if (_parts.Remove(old, out var part)) _parts[key] = part;
        foreach (var comment in _ioComments.Keys.ToList())
            if (comment.LastIndexOf(':') is > 0 and var end && keys.TryGetValue(comment[..end], out var key) && _ioComments.Remove(comment, out var text))
                _ioComments[key + comment[end..]] = text;
        for (var i = 0; i < _details.Count; i++) _details[i] = keys.GetValueOrDefault(_details[i], _details[i]);
        Layout.Rekey(keys);
        OnComponentsMoved(keys);
        source.Document.ClearHistory();
        target.Document.ClearHistory();
        Touch();
        return [.. moved.Values.Select(d => target.Document.State.FindDevice(d.Id)).OfType<DiagramDevice>()];
    }

    // Free room for a group as it is. When there is none, each part of it that stands alone gets a place of its own; "together"
    // has the wires whose ends may not be parted. What finds no place goes below everything else, off the sheet.
    private static (Dictionary<string, System.Windows.Vector> Shifts, bool Fits) PlacesFor(WiringDocument document, IReadOnlyList<DiagramDevice> group, IEnumerable<DiagramWire> together)
    {
        var frame = document.Sheet?.Frame ?? new System.Windows.Rect(0, 0, 1600, 1100);
        var others = document.Devices.Select(d => d.Bounds).ToList();
        if (FindPlace(frame, others, group) is { } shift) return (group.ToDictionary(d => d.Id, _ => shift), true);

        var parts = group.Select(d => new List<DiagramDevice> { d }).ToList();
        foreach (var wire in together)
        {
            var ends = parts.Where(p => p.Exists(d => wire.Touches(d.Id))).ToList();
            if (ends.Count < 2) continue;
            parts.Remove(ends[1]);
            ends[0].AddRange(ends[1]);
        }
        var (shifts, fits) = (new Dictionary<string, System.Windows.Vector>(), true);
        foreach (var part in parts.OrderByDescending(p => p.Sum(d => d.Size.Width * d.Size.Height)))
        {
            var place = FindPlace(frame, others, part);
            if (place is null)
            {
                fits = false;
                var area = part.Select(d => d.Bounds).Aggregate(System.Windows.Rect.Union);
                place = Whole(new System.Windows.Point(frame.X + 120, others.Select(o => o.Bottom).Append(frame.Bottom).Max() + 160) - area.TopLeft);
            }
            foreach (var device in part)
            {
                shifts[device.Id] = place.Value;
                others.Add(System.Windows.Rect.Offset(device.Bounds, place.Value));
            }
        }
        return (shifts, fits);
    }

    // Near where the group was if there is something on the sheet already, else from the top left; with much room around it for
    // wires and references if there is any.
    private static System.Windows.Vector? FindPlace(System.Windows.Rect frame, List<System.Windows.Rect> devices, IReadOnlyList<DiagramDevice> group)
    {
        // The title block is in the corner.
        var others = devices.Select(d => System.Windows.Rect.Inflate(d, 40, 20)).Append(new(frame.Right - 250, frame.Bottom - 190, 250, 190)).ToList();
        foreach (var room in new[] { 300, 160, 80, 40, 20 })
        {
            var rects = group.Select(d => d.Definition.Kind == DeviceKind.OffPageReference ? System.Windows.Rect.Inflate(d.Bounds, 50, 5) : System.Windows.Rect.Inflate(d.Bounds, room, room)).ToList();
            var need = rects.Aggregate(System.Windows.Rect.Union);
            if (need.Width > frame.Width || need.Height > frame.Height) continue;
            var shifts = from y in Steps(frame.Y, frame.Bottom - need.Height) from x in Steps(frame.X, frame.Right - need.Width) select Whole(new System.Windows.Point(x, y) - need.TopLeft);
            if (devices.Count > 0) shifts = shifts.OrderBy(v => v.LengthSquared);
            foreach (var shift in shifts)
                if (!rects.Exists(d => others.Exists(System.Windows.Rect.Offset(d, shift).IntersectsWith))) return shift;
        }
        return null;

        static IEnumerable<double> Steps(double from, double to) { for (var at = Math.Ceiling(from / 20) * 20; at <= to; at += 20) yield return at; }
    }

    private static System.Windows.Vector Whole(System.Windows.Vector v) => new(Math.Round(v.X / 10) * 10, Math.Round(v.Y / 10) * 10);

    // References that only stood for each other, and are all on one sheet now, give way to plain wires.
    private void JoinReferences(WiringDocument document)
    {
        var everywhere = _sheets.SelectMany(s => s.Document.Devices).Where(d => d.Definition.Kind == DeviceKind.OffPageReference).ToLookup(d => d.Tag, StringComparer.OrdinalIgnoreCase);
        foreach (var links in document.Devices.Where(d => d.Definition.Kind == DeviceKind.OffPageReference).GroupBy(d => d.Tag, StringComparer.OrdinalIgnoreCase).Select(g => g.ToList())
            .Where(g => g.Count > 1 && g.Count == everywhere[g[0].Tag].Count()).ToList())
        {
            var wires = links.ConvertAll(d => document.Wires.Where(w => w.Touches(d.Id)).ToList());
            if (wires.Exists(w => w.Count != 1) || wires.Select(w => w[0].Id).Distinct().Count() < links.Count) continue;
            var ends = links.Zip(wires, (d, w) => (Wire: w[0], End: w[0].From.DeviceId == d.Id ? w[0].To : w[0].From)).DistinctBy(e => e.End).ToList();
            // The first one feeds the others; it is the same potential in any order.
            if (ends.Skip(1).Any(e => document.WhyNotConnect(ends[0].End, e.End) is not null)) continue;
            document.Delete(links.ConvertAll(d => d.Id));
            foreach (var (wire, end) in ends.Skip(1)) Draw(document, ends[0].End, end, wire with { Length = ends[0].Wire.Length + wire.Length, Path = null });
        }
    }

    /// <summary>Wires two terminals. When they are on different sheets, a new off-page reference on each joins them.</summary>
    public void Join(ProjectSheet sheet, TerminalRef from, ProjectSheet other, TerminalRef to, Func<DiagramWire, DiagramWire> change)
    {
        void Wire(WiringDocument document, TerminalRef a, TerminalRef b) => document.UpdateWire(document.Connect(a, b).Id, change);
        if (sheet == other)
        {
            if (sheet.Document.WhyNotConnect(from, to) is null) Wire(sheet.Document, from, to);
            return;
        }
        string? name = null;
        foreach (var (document, end) in new[] { (other.Document, to), (sheet.Document, from) })
        {
            var snap = document.SnapToGrid;
            document.SnapToGrid = false; // in line with the terminal
            try
            {
                var link = PutReference(document, end, name, document.Sheet?.Frame);
                name = link.Tag;
                Wire(document, end, new(link.Id, OffPageReferences.Terminal));
            }
            finally { document.SnapToGrid = snap; }
        }
    }

    private static void Draw(WiringDocument document, TerminalRef from, TerminalRef to, DiagramWire like)
    {
        var wire = document.Connect(from, to);
        document.UpdateWire(wire.Id, _ => like);
    }

    private static DiagramDevice Put(WiringDocument document, DeviceDefinition definition, System.Windows.Point position, string? tag, int rotation)
    {
        var device = document.AddDevice(definition, position, tag);
        if (rotation == 0) return device;
        document.Rotate([device.Id], rotation);
        document.MoveDevices([device.Id], position - document.State.FindDevice(device.Id)!.Position);
        return document.State.FindDevice(device.Id)!;
    }

    // In line with the terminal, as near to it as there is room for the symbol and its name. When that would leave the
    // sheet, in the nearest free place on it.
    private DiagramDevice PutReference(WiringDocument document, TerminalRef end, string? tag, System.Windows.Rect? within)
    {
        var device = document.State.FindDevice(end.DeviceId)!;
        var terminal = device.Definition.FindTerminal(end.TerminalId)!;
        var (at, side) = (device.PositionOf(terminal), device.SideOf(terminal));
        var (away, rotation) = side switch
        {
            TerminalSide.Top => (new System.Windows.Vector(0, -1), 0), TerminalSide.Bottom => (new System.Windows.Vector(0, 1), 0),
            TerminalSide.Left => (new System.Windows.Vector(-1, 0), 90), _ => (new System.Windows.Vector(1, 0), 270),
        };
        bool IsFree(System.Windows.Point middle)
        {
            // The name is beside an upright symbol, and above a turned one.
            var room = rotation == 0 ? new System.Windows.Rect(middle.X - 90, middle.Y - 24, 112, 48) : new System.Windows.Rect(middle.X - 24, middle.Y - 44, 90, 68);
            return within?.Contains(room) != false && !document.Devices.Any(d => d.Bounds.IntersectsWith(room));
        }
        var first = at + away * 80;
        var line = Enumerable.Range(0, 40).Select(n => first + away * 60 * n);
        var around = Enumerable.Range(-40, 81).SelectMany(x => Enumerable.Range(-40, 81).Select(y => first + new System.Windows.Vector(x * 20, y * 20)))
            .OrderBy(p => (p - first).LengthSquared);
        var middle = line.Concat(around).Where(IsFree).DefaultIfEmpty(first).First();
        return Put(document, (side == TerminalSide.Top ? OffPageReferences.Up : OffPageReferences.Down), middle - new System.Windows.Vector(20, 20), tag, rotation);
    }

    /// <summary>Whether <see cref="RetagDevices"/> leaves the tag of a component, such as when another drawing refers to it.</summary>
    public virtual bool KeepsTag(Component component) => false;

    /// <summary>Findings about data of a derived project. <see cref="ProjectChecks"/> adds them to its own.</summary>
    protected internal virtual IEnumerable<ProjectIssue> Check(ProjectIndex index) => [];

    /// <summary>For data that a derived project keeps by <see cref="Component.Key"/>: the old keys with the new ones, after devices went to another sheet.</summary>
    protected virtual void OnComponentsMoved(IReadOnlyDictionary<string, string> keys) { }

    /// <summary>Call it after saving or loading.</summary>
    public void MarkSaved() => IsDirty = false;

    /// <summary>Takes what a file holds about the whole project. Attach the sheets after this.</summary>
    public void Restore(DrawingConvention convention, WireNumbering numbering, WireColorProfile colors,
        IEnumerable<KeyValuePair<string, PartInfo>> parts, IEnumerable<KeyValuePair<string, string>> comments, IEnumerable<string> details)
    {
        _details.AddRange(details);
        (Convention, Numbering, Colors) = (convention, numbering, colors);
        foreach (var (key, part) in parts) _parts[key] = part;
        foreach (var (key, comment) in comments) _ioComments[key] = comment;
    }

    private void OnSheetEdited(object? sender, EventArgs e) => Touch();

    /// <summary>Call it after every edit of data in a derived project.</summary>
    protected void Touch()
    {
        _index = null;
        IsDirty = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private string NewSheetId()
    {
        // Never one that a removed sheet had, because what was entered for its components may still be there.
        string id;
        do id = "s" + ++_lastSheet;
        while (_sheets.Any(s => s.Id == id) || KeepsData(id));
        return id;
    }

    /// <summary>Whether there is anything for a component, by its key, or for one on a sheet, by the sheet's id.</summary>
    private bool KeepsData(string id)
    {
        bool IsOf(string key) => key.StartsWith(id, StringComparison.Ordinal) && (key.Length == id.Length || key[id.Length] is '/' or ':');
        return _parts.Keys.Any(IsOf) || _ioComments.Keys.Any(IsOf) || _details.Exists(IsOf) || Layout.State.Items.Exists(i => IsOf(i.Key));
    }

    /// <summary>What the title block of a sheet says, on drawings and printed pages.</summary>
    /// <param name="sheet">Number and title of the sheet.</param>
    public virtual ImmutableList<LegendDetail> TitleBlock(string sheet) => [new("Sheet", sheet)];

    // The legend serves as the title block. A sheet whose legend the user turned off stays without one.
    /// <summary>Call it when what <see cref="TitleBlock"/> returns has changed. The drawings get no undo step for it.</summary>
    protected void SyncTitleBlocks()
    {
        foreach (var sheet in _sheets) sheet.Document.ReplaceLegendDetails(TitleBlock($"{NumberOf(sheet)}  {sheet.Title}"));
    }
}
