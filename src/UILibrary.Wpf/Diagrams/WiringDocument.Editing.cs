using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Diagrams;

/// <summary>The line that <see cref="WiringDocument.Align"/> puts things on.</summary>
public enum DiagramAlignment { Left, Center, Right, Top, Middle, Bottom }

public enum DiagramMatchKind { Tag, WireNumber, Text }

/// <summary>Something that <see cref="WiringDocument.Find"/> found.</summary>
/// <param name="Id">Id of the device, wire or text.</param>
/// <param name="Value">The whole tag, number or text.</param>
public sealed record DiagramMatch(string Id, DiagramMatchKind Kind, string Value);

// Copying, joining elsewhere, lining up, and find and replace.
public sealed partial class WiringDocument
{
    // ---- Copy and paste ----

    /// <summary>
    /// The devices and texts with these ids and the wires between those devices, as text for <see cref="Paste"/> in this or another document.
    /// Null when there is no device or text among them.
    /// </summary>
    public string? Copy(IEnumerable<string> ids) => PartOf(ids) is { } part ? DiagramJson.Save(new WiringDocument(part) { GridSize = GridSize }) : null;

    /// <summary>
    /// Adds what <see cref="Copy"/> gave, in one undo step, and returns the new ids. A tag that is in use becomes the next free one, the same for
    /// all symbols that shared it. A wire number that is in use gets a new one too. Off-page references keep their name, so that they still join.
    /// </summary>
    /// <param name="library">Has the devices. Those already on the drawing are found without it.</param>
    /// <param name="offset">How far from the place it was copied from.</param>
    /// <exception cref="System.IO.InvalidDataException">The text is no part of a drawing, or it has a device that is not in the library.</exception>
    public IReadOnlyList<string> Paste(string text, DeviceLibrary library, Vector offset = default)
    {
        ArgumentNullException.ThrowIfNull(library);
        return Add(ReadPart(text, library), offset);
    }

    /// <summary>Copies devices and texts, with the wires between the devices, to another place on this drawing. See <see cref="Paste"/>.</summary>
    /// <returns>The new ids.</returns>
    public IReadOnlyList<string> Duplicate(IEnumerable<string> ids, Vector offset) => PartOf(ids) is { } part ? Add(part, offset) : [];

    internal DiagramState ReadPart(string text, DeviceLibrary? library) => DiagramJson.Load(text, id => library?.Find(id)
        ?? State.Devices.Find(d => d.Definition.Id == id)?.Definition ?? OffPageReferences.All.FirstOrDefault(d => d.Id == id)).State;

    internal DiagramState? PartOf(IEnumerable<string> ids)
    {
        var chosen = ids.ToHashSet();
        var devices = State.Devices.FindAll(d => chosen.Contains(d.Id));
        var texts = State.Texts.FindAll(t => chosen.Contains(t.Id));
        if (devices.IsEmpty && texts.IsEmpty) return null;
        var there = devices.Select(d => d.Id).ToHashSet();
        return new DiagramState(devices, State.Wires.FindAll(w => there.Contains(w.From.DeviceId) && there.Contains(w.To.DeviceId))) { Texts = texts };
    }

    internal IReadOnlyList<string> Add(DiagramState part, Vector offset)
    {
        if (SnapToGrid) offset = new(Snap(offset.X), Snap(offset.Y));
        part = part.Move(part.Devices.Select(d => d.Id).Concat(part.Texts.Select(t => t.Id)).ToHashSet(), offset, p => p);

        static bool IsReference(DiagramDevice d) => d.Definition.Kind == DeviceKind.OffPageReference;
        var inUse = State.Devices.Select(d => d.Tag).Concat(OtherTags?.Invoke() ?? []).ToHashSet();
        var used = inUse.Concat(part.Devices.Select(d => d.Tag)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tags = new Dictionary<string, string>();
        foreach (var device in part.Devices.Where(d => d.Tag != "" && !IsReference(d) && inUse.Contains(d.Tag)))
        {
            if (tags.ContainsKey(device.Tag)) continue;
            var free = FreeTag(device.Definition, used);
            used.Add(tags[device.Tag] = free == "" ? device.Tag : free);
        }

        // What goes on at a reference that is there already is the same potential, and keeps its number.
        var there = inUse.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var joined = part.Devices.Where(d => IsReference(d) && there.Contains(d.Tag)).Select(d => d.Id).ToHashSet();
        var kept = part.Wires.Where(w => joined.Contains(w.From.DeviceId) || joined.Contains(w.To.DeviceId)).Select(w => w.Number).ToHashSet();
        var numbersInUse = NumbersInUse();
        var given = numbersInUse.Concat(part.Wires.Select(w => w.Number)).ToHashSet();
        var numbers = new Dictionary<string, string>();
        foreach (var number in part.Wires.Select(w => w.Number).Distinct().Where(n => n != "" && numbersInUse.Contains(n) && !kept.Contains(n)))
            given.Add(numbers[number] = NextNumber(given));

        var ids = part.Devices.ToDictionary(d => d.Id, _ => NewDeviceId());
        TerminalRef End(TerminalRef end) => end with { DeviceId = ids[end.DeviceId] };
        var devices = part.Devices.ConvertAll(d => d with { Id = ids[d.Id], Tag = IsReference(d) ? d.Tag : tags.GetValueOrDefault(d.Tag, d.Tag) });
        var taken = State.Wires.Select(w => w.Id).ToHashSet();
        string Take(string prefix)
        {
            var id = NewId(prefix, taken);
            taken.Add(id);
            return id;
        }
        var wires = part.Wires.ConvertAll(w => w with { Id = Take("w"), From = End(w.From), To = End(w.To), Number = numbers.GetValueOrDefault(w.Number, w.Number), KeepsNumber = w.KeepsNumber && !numbers.ContainsKey(w.Number) });
        taken.UnionWith(State.Devices.Select(d => d.Id).Concat(ids.Values).Concat(State.Texts.Select(t => t.Id)));
        var texts = part.Texts.ConvertAll(t => t with { Id = Take("t") });
        Commit(State with { Devices = State.Devices.AddRange(devices), Wires = State.Wires.AddRange(wires), Texts = State.Texts.AddRange(texts) });
        return [.. devices.Select(d => d.Id), .. wires.Select(w => w.Id), .. texts.Select(t => t.Id)];
    }

    // ---- Wires ----

    /// <summary>Null when <see cref="Reconnect"/> can give the wire these ends, otherwise the reason it cannot.</summary>
    public string? WhyNotReconnect(string wireId, TerminalRef from, TerminalRef to)
    {
        var wire = WireOf(wireId);
        if (State.FindTerminal(from) is not { } a || State.FindTerminal(to) is not { } b) return UiTexts.Get("There is no such terminal.");
        if (wire.IsPipe != (a.Signal == SignalType.Pipe) || wire.IsPipe != (b.Signal == SignalType.Pipe)) return UiTexts.Get("A pipe port only joins another pipe port.");
        if (State.FindTerminal(wire.From)!.Signal == SignalType.ExpansionBus != (a.Signal == SignalType.ExpansionBus)) return UiTexts.Get("The expansion connector only joins another expansion connector.");
        return WhyNotJoin(State with { Wires = State.Wires.Remove(wire) }, from, to);
    }

    /// <summary>Gives a wire or pipe other ends. It keeps its number, size, color and the rest, and finds a new way.</summary>
    /// <exception cref="InvalidOperationException">The terminals cannot be joined; see <see cref="WhyNotReconnect"/>.</exception>
    public void Reconnect(string wireId, TerminalRef from, TerminalRef to)
    {
        var wire = WireOf(wireId);
        if ((from, to) == (wire.From, wire.To)) return;
        if (WhyNotReconnect(wireId, from, to) is { } reason) throw new InvalidOperationException(reason);
        Commit(State with { Wires = State.Wires.Replace(wire, wire with { From = from, To = to, Path = null }) });
    }

    /// <summary>
    /// Cuts a wire or pipe and joins the ends to two terminals, such as those of a fuse. Both halves keep the size, color and circuit. When the
    /// terminals are not joined inside the device, the wires beyond it are another potential and get the next free number.
    /// </summary>
    /// <param name="from">The terminal for the half that begins at the wire's From end.</param>
    /// <exception cref="InvalidOperationException">The wire cannot end at these terminals.</exception>
    public void InsertInWire(string wireId, TerminalRef from, TerminalRef to)
    {
        var wire = WireOf(wireId);
        var rest = State with { Wires = State.Wires.Remove(wire) };
        var place = State.Wires.IndexOf(wire);
        if (from == to) throw new InvalidOperationException("A wire needs two different terminals.");
        if (WhyNotJoin(rest, wire.From, from) is { } reason) throw new InvalidOperationException(reason);
        // Of neither half is the length known.
        var half = rest with { Wires = rest.Wires.Insert(place, wire with { To = from, Path = null, Length = null }) };
        if (WhyNotJoin(half, to, wire.To) is { } other) throw new InvalidOperationException(other);
        var second = wire with { Id = NewId("w", State.Wires.Select(w => w.Id)), From = to, Path = null, Length = null };
        var next = half with { Wires = half.Wires.Insert(place + 1, second) };
        if (!wire.IsPipe && wire.Number != "" && next.FindPotentials().FirstOrDefault(p => p.Terminals.Contains(to)) is { } beyond && !beyond.Terminals.Contains(from))
        {
            var (number, changed) = (NextNumber(), beyond.Wires.Where(w => w.Number == wire.Number).Select(w => w.Id).ToHashSet());
            next = next with { Wires = next.Wires.ConvertAll(w => changed.Contains(w.Id) ? w with { Number = number, KeepsNumber = false } : w) };
        }
        Commit(next);
    }

    private DiagramWire WireOf(string id) => State.Wires.Find(w => w.Id == id) ?? throw new ArgumentException($"There is no wire '{id}'.", nameof(id));

    // ---- Lining up ----

    /// <summary>Puts devices and texts on one line. Left, right, top and bottom are the outermost of them. With fewer than two there is nothing to do.</summary>
    public void Align(IEnumerable<string> ids, DiagramAlignment alignment)
    {
        if (!Enum.IsDefined(alignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
        var items = BoundsOf(ids);
        if (items.Count < 2) return;
        var all = items.Values.Aggregate(Rect.Union);
        double Middle(double at) => SnapToGrid ? Snap(at) : at;
        Commit(Placed(items.ToDictionary(i => i.Key, i => alignment switch
        {
            DiagramAlignment.Left => new Point(all.Left, i.Value.Y),
            DiagramAlignment.Right => new(all.Right - i.Value.Width, i.Value.Y),
            DiagramAlignment.Center => new(Middle(all.X + (all.Width - i.Value.Width) / 2), i.Value.Y),
            DiagramAlignment.Top => new(i.Value.X, all.Top),
            DiagramAlignment.Bottom => new(i.Value.X, all.Bottom - i.Value.Height),
            _ => new Point(i.Value.X, Middle(all.Y + (all.Height - i.Value.Height) / 2)),
        })));
    }

    /// <summary>Makes the gaps between devices and texts equal. The first and the last stay. With fewer than three there is nothing to do.</summary>
    /// <param name="direction">Horizontal for a row, vertical for a column.</param>
    public void Distribute(IEnumerable<string> ids, Orientation direction)
    {
        var row = direction == Orientation.Horizontal;
        double Start(Rect r) => row ? r.X : r.Y;
        double Length(Rect r) => row ? r.Width : r.Height;
        var items = BoundsOf(ids).OrderBy(i => Start(i.Value)).ToList();
        if (items.Count < 3) return;
        var gap = (Start(items[^1].Value) - Start(items[0].Value) - items.SkipLast(1).Sum(i => Length(i.Value))) / (items.Count - 1);
        var at = Start(items[0].Value);
        var places = new Dictionary<string, Point>();
        foreach (var (id, bounds) in items.SkipLast(1))
        {
            // The place is rounded and not the gap, so that nothing adds up.
            var to = places.Count == 0 || !SnapToGrid ? at : Snap(at);
            places[id] = row ? new(to, bounds.Y) : new(bounds.X, to);
            at += Length(bounds) + gap;
        }
        Commit(Placed(places));
    }

    private Dictionary<string, Rect> BoundsOf(IEnumerable<string> ids)
    {
        var chosen = ids.ToHashSet();
        return State.Devices.Select(d => (d.Id, d.Bounds)).Concat(State.Texts.Select(t => (t.Id, t.Bounds))).Where(i => chosen.Contains(i.Id)).ToDictionary(i => i.Id, i => i.Bounds);
    }

    private DiagramState Placed(Dictionary<string, Point> places) => State with
    {
        Devices = State.Devices.ConvertAll(d => places.TryGetValue(d.Id, out var at) && at != d.Position ? d with { Position = at } : d),
        Texts = State.Texts.ConvertAll(t => places.TryGetValue(t.Id, out var at) && at != t.Position ? t with { Position = at } : t),
    };

    // ---- Find and replace ----

    /// <summary>The tags, wire and line numbers, and texts that contain a text.</summary>
    public IReadOnlyList<DiagramMatch> Find(string text, bool matchCase = false)
    {
        if (string.IsNullOrEmpty(text)) return [];
        return [.. State.Devices.Select(d => new DiagramMatch(d.Id, DiagramMatchKind.Tag, d.Tag))
            .Concat(State.Wires.Select(w => new DiagramMatch(w.Id, DiagramMatchKind.WireNumber, w.Number)))
            .Concat(State.Texts.Select(t => new DiagramMatch(t.Id, DiagramMatchKind.Text, t.Text)))
            .Where(m => m.Value.Contains(text, How(matchCase)))];
    }

    /// <summary>Replaces a text in tags, wire and line numbers, and texts, in one undo step. A text block that would end up empty or too long stays as it is.</summary>
    /// <param name="ids">Only in these devices, wires and texts. Null is everywhere on the drawing.</param>
    /// <returns>How many tags, numbers and texts changed.</returns>
    public int Replace(string text, string replacement, bool matchCase = false, IEnumerable<string>? ids = null)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var chosen = ids?.ToHashSet();
        var changes = Find(text, matchCase).Where(m => chosen?.Contains(m.Id) != false)
            .Select(m => (Match: m, To: m.Value.Replace(text, replacement, How(matchCase)))).Select(c => c.Match.Kind == DiagramMatchKind.Text ? c : c with { To = c.To.Trim() })
            .Where(c => c.To != c.Match.Value && (c.Match.Kind != DiagramMatchKind.Text || c.To.Trim().Length is > 0 && c.To.Length <= DiagramText.MaxLength))
            .ToDictionary(c => c.Match.Id, c => c.To);
        Commit(State with
        {
            Devices = State.Devices.ConvertAll(d => changes.TryGetValue(d.Id, out var to) ? d with { Tag = to } : d),
            Wires = State.Wires.ConvertAll(w => changes.TryGetValue(w.Id, out var to) ? w with { Number = to, KeepsNumber = to != "" && !w.IsPipe } : w),
            Texts = State.Texts.ConvertAll(t => changes.TryGetValue(t.Id, out var to) ? Checked(t with { Text = to }) : t),
        });
        return changes.Count;
    }

    private static StringComparison How(bool matchCase) => matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
}
