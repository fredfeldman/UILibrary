using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;

namespace UILibrary.Wpf.Docking;

/// <summary>Panes that share one place as tabs: at a side, or in a floating window.</summary>
internal sealed class DockNode
{
    /// <summary>Null for a floating window.</summary>
    public DockSide? Side { get; init; }
    public List<string> Panes { get; init; } = [];
    public string? Active { get; set; }
    /// <summary>The share of the side's length.</summary>
    public double Weight { get; set; } = 1;
    public bool IsCollapsed { get; set; }
    /// <summary>The place of a floating window.</summary>
    public Rect Bounds { get; set; }
}

/// <summary>
/// The places of all panes by id, without any controls. A pane that floats or is closed stays listed at its side too, and so
/// finds its way back. Ids without a pane are kept: the pane may come later, or with the next version of the app.
/// </summary>
internal sealed class DockLayout
{
    public const double MinSize = 60, MaxSize = 10000;
    private const int CurrentVersion = 1;

    private readonly Dictionary<DockSide, double> _sizes = [];

    /// <summary>The groups at the sides. Those of one side are in order, from the left or from the top.</summary>
    public List<DockNode> Docked { get; } = [];
    public List<DockNode> Floating { get; } = [];
    public HashSet<string> Closed { get; } = [];

    public IEnumerable<DockNode> On(DockSide side) => Docked.Where(n => n.Side == side);
    public DockNode? FindDocked(string id) => Docked.Find(n => n.Panes.Contains(id));
    public DockNode? FindFloating(string id) => Floating.Find(n => n.Panes.Contains(id));
    public bool Knows(string id) => Closed.Contains(id) || FindDocked(id) is not null || FindFloating(id) is not null;

    /// <summary>The width of a left or right side, or the height of a top or bottom side. Null before it has one.</summary>
    public double? SizeOf(DockSide side) => _sizes.TryGetValue(side, out var size) ? size : null;
    public void SetSize(DockSide side, double size) => _sizes[side] = Math.Clamp(size, MinSize, MaxSize);

    /// <summary>Makes a group of the panes at a side: next to another group, or as the last one.</summary>
    public void Dock(IReadOnlyList<string> ids, DockSide side, DockNode? beside = null, bool after = true)
    {
        if (ids.Count == 0) return;
        if (beside is not null && beside.Panes.All(ids.Contains)) beside = null;
        var node = new DockNode { Side = side, Panes = [.. ids], Active = ActiveOf(ids) };
        if (beside is not null) node.Weight = beside.Weight /= 2;
        else if (On(side).Where(n => !n.Panes.All(ids.Contains)).Select(n => n.Weight).DefaultIfEmpty().Average() is > 0 and var average) node.Weight = average;
        Take(ids, docked: true);
        Docked.Insert(beside is null ? Docked.Count : Docked.IndexOf(beside) + (after ? 1 : 0), node);
    }

    /// <summary>Puts the panes in a group as tabs, before one of its panes or as the last ones.</summary>
    public void AddTabs(IReadOnlyList<string> ids, DockNode target, string? before = null)
    {
        if (ids.Count == 0) return;
        var active = ActiveOf(ids);
        // The place of a tab that moves itself is that of the next one.
        while (before is not null && ids.Contains(before)) before = target.Panes.ElementAtOrDefault(target.Panes.IndexOf(before) + 1);
        Take(ids, docked: target.Side is not null, keep: target);
        var index = before is null ? -1 : target.Panes.IndexOf(before);
        target.Panes.InsertRange(index < 0 ? target.Panes.Count : index, ids);
        target.Active = active;
    }

    /// <summary>Puts the panes together in a window. They keep their place at the side.</summary>
    public void Float(IReadOnlyList<string> ids, Rect bounds)
    {
        if (ids.Count == 0) return;
        var node = new DockNode { Panes = [.. ids], Active = ActiveOf(ids), Bounds = bounds };
        Take(ids, docked: false);
        Floating.Add(node);
    }

    /// <summary>Takes the panes out of their windows, back to where they were at a side.</summary>
    public void DockBack(IReadOnlyList<string> ids)
    {
        Take(ids, docked: false);
        foreach (var id in ids)
            if (FindDocked(id) is { } node) (node.IsCollapsed, node.Active) = (false, id);
    }

    // The pane in front stays in front when a whole group moves.
    private string ActiveOf(IReadOnlyList<string> ids) =>
        (FindFloating(ids[0]) ?? FindDocked(ids[0]))?.Active is { } active && ids.Contains(active) ? active : ids[0];

    private void Take(IReadOnlyList<string> ids, bool docked, DockNode? keep = null)
    {
        foreach (var node in docked ? Docked.Concat(Floating) : Floating)
        {
            var next = node.Panes.FindIndex(p => p == node.Active);
            node.Panes.RemoveAll(ids.Contains);
            if (node.Active is { } active && !node.Panes.Contains(active)) node.Active = node.Panes.ElementAtOrDefault(Math.Min(next, node.Panes.Count - 1));
        }
        Docked.RemoveAll(n => n.Panes.Count == 0 && n != keep);
        Floating.RemoveAll(n => n.Panes.Count == 0 && n != keep);
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Save() => JsonSerializer.Serialize(new FileDto(CurrentVersion,
        Enum.GetValues<DockSide>().Where(s => On(s).Any()).ToDictionary(s => s.ToString().ToLowerInvariant(), s => (SideDto?)new SideDto(SizeOf(s),
            [.. On(s).Select(n => new GroupDto([.. n.Panes], n.Active, Math.Round(n.Weight, 4), n.IsCollapsed ? true : null))])),
        [.. Floating.Select(n => new FloatDto(n.Bounds.X, n.Bounds.Y, n.Bounds.Width, n.Bounds.Height, [.. n.Panes], n.Active))],
        [.. Closed.Order(StringComparer.Ordinal)]), Options);

    /// <exception cref="InvalidDataException">The text is not a layout.</exception>
    public static DockLayout Load(string json)
    {
        FileDto? file;
        try { file = JsonSerializer.Deserialize<FileDto>(json, Options); }
        catch (JsonException e) { throw new InvalidDataException("The text is not a docking layout: " + e.Message, e); }
        if (file is null || file.Version is null) throw new InvalidDataException("The text is not a docking layout.");
        if (file.Version != CurrentVersion) throw new InvalidDataException($"The docking layout has version {file.Version}; this library reads version {CurrentVersion}.");

        // Someone may have edited the file, so a part that makes no sense is left out rather than refused.
        var layout = new DockLayout();
        HashSet<string> docked = [], floating = [];
        static List<string> Ids(string?[]? ids, HashSet<string> seen) => [.. (ids ?? []).OfType<string>().Where(id => id != "" && seen.Add(id))];
        foreach (var (name, dto) in file.Sides ?? [])
        {
            if (dto is null || !Enum.TryParse<DockSide>(name, ignoreCase: true, out var side) || !Enum.IsDefined(side)) continue;
            if (side != DockSide.Center && dto.Size is > 0 and var size) layout.SetSize(side, size);
            foreach (var group in dto.Groups ?? [])
                if (group is not null && Ids(group.Panes, docked) is { Count: > 0 } panes)
                    layout.Docked.Add(new DockNode
                    {
                        Side = side, Panes = panes, Active = group.Active is { } a && panes.Contains(a) ? a : panes[0],
                        Weight = group.Weight is > 0 and < 1e6 and var weight ? Math.Max(weight, 0.001) : 1, IsCollapsed = group.Collapsed == true && side != DockSide.Center,
                    });
        }
        foreach (var window in file.Floating ?? [])
            if (window is not null && Ids(window.Panes, floating) is { Count: > 0 } panes)
                layout.Floating.Add(new DockNode
                {
                    Panes = panes, Active = window.Active is { } a && panes.Contains(a) ? a : panes[0],
                    Bounds = new Rect(window.X ?? 0, window.Y ?? 0, Math.Clamp(window.Width ?? 320, MinSize, MaxSize), Math.Clamp(window.Height ?? 320, MinSize, MaxSize)),
                });
        layout.Closed.UnionWith((file.Closed ?? []).OfType<string>().Where(id => id != ""));
        return layout;
    }

    private sealed record FileDto(int? Version, Dictionary<string, SideDto?>? Sides, FloatDto?[]? Floating, string?[]? Closed);
    private sealed record SideDto(double? Size, GroupDto?[]? Groups);
    private sealed record GroupDto(string?[]? Panes, string? Active, double? Weight, bool? Collapsed);
    private sealed record FloatDto(double? X, double? Y, double? Width, double? Height, string?[]? Panes, string? Active);
}
