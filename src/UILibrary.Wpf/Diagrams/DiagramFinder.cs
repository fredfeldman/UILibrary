using System.ComponentModel;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Finds and replaces tags, wire numbers and texts on the drawing of a <see cref="UiWiringDiagram"/>. The bar above the drawing shows it.</summary>
public sealed class DiagramFinder : INotifyPropertyChanged
{
    private readonly UiWiringDiagram _diagram;
    private string _text = "", _replacement = "";
    private bool _matchCase, _isOpen;
    private string? _message;
    private int _at = -1;

    internal DiagramFinder(UiWiringDiagram diagram) => _diagram = diagram;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>What to look for. Setting it shows the first match.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (value == _text) return;
            _text = value ?? "";
            Search();
        }
    }

    public string Replacement
    {
        get => _replacement;
        set
        {
            _replacement = value ?? "";
            Raise();
        }
    }

    public bool MatchCase
    {
        get => _matchCase;
        set
        {
            if (value == _matchCase) return;
            _matchCase = value;
            Search();
        }
    }

    /// <summary>Whether the bar shows.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (value == _isOpen) return;
            _isOpen = value;
            _message = null;
            if (value) Refresh();
            Raise();
        }
    }

    public IReadOnlyList<DiagramMatch> Matches { get; private set; } = [];
    /// <summary>The match that is selected on the drawing.</summary>
    public DiagramMatch? Current => _at >= 0 && _at < Matches.Count ? Matches[_at] : null;
    /// <summary>What the last search or replacement did, such as "2 of 5".</summary>
    public string Message => _message ?? (_text == "" ? "" : Matches.Count == 0 ? UiTexts.Get("Not found") : Current is null ? UiTexts.Fill($"{Matches.Count} found") : UiTexts.Fill($"{_at + 1} of {Matches.Count}"));

    public void FindNext() => Step(1);
    public void FindPrevious() => Step(-1);

    /// <summary>
    /// Replaces the match that is selected, and goes to the next one. A tag changes on every symbol that has it, such as the coil and contacts of a relay,
    /// and a number on every wire that has it.
    /// </summary>
    public void Replace()
    {
        if (_diagram.IsReadOnly) return;
        if (Current is not { } match)
        {
            FindNext();
            return;
        }
        var at = _at;
        var same = match.Kind == DiagramMatchKind.Text ? [match.Id] : Matches.Where(m => m.Kind == match.Kind && m.Value == match.Value).Select(m => m.Id).ToList();
        Do(same);
        // What was replaced is no longer a match, unless the new text has the old one in it.
        _at = Current is not null || Matches.Count == 0 ? _at : Math.Min(at, Matches.Count - 1);
        if (Current?.Id == match.Id && Matches.Count > 1) _at = (_at + 1) % Matches.Count;
        Show();
    }

    public void ReplaceAll()
    {
        if (_diagram.IsReadOnly || _text == "") return;
        Do(null);
        Raise();
    }

    private void Do(IReadOnlyList<string>? ids)
    {
        var before = _diagram.Document.State.Devices;
        var count = _diagram.Document.Replace(_text, _replacement, _matchCase, ids);
        var changed = _diagram.Document.State.Devices.Zip(before).Where(d => d.First.Tag != d.Second.Tag).ToList();
        // Two devices with one tag count as one, so say when that happens.
        var ids2 = changed.Select(c => c.First.Id).ToHashSet();
        var twice = before.Where(d => !ids2.Contains(d.Id) && d.Tag != "").Select(d => d.Tag).Intersect(changed.Select(c => c.First.Tag)).Order().ToList();
        Refresh();
        _message = UiTexts.Fill($"{count} replaced") + (twice.Count == 0 ? "" : UiTexts.Fill($". Already in use: {string.Join(", ", twice.Take(3))}{(twice.Count > 3 ? " …" : "")}"));
    }

    private void Step(int by)
    {
        if (Matches.Count == 0) Refresh();
        _message = null;
        if (Matches.Count > 0) _at = _at < 0 ? by > 0 ? 0 : Matches.Count - 1 : (_at + by + Matches.Count) % Matches.Count;
        Show();
    }

    private void Search()
    {
        _message = null;
        _at = -1;
        Refresh();
        if (Matches.Count > 0) _at = 0;
        Show();
    }

    private void Show()
    {
        if (Current is { } match) _diagram.GoTo(match.Id);
        Raise();
    }

    /// <summary>After an edit. The match that was selected stays, when it still is one.</summary>
    internal void Refresh()
    {
        var current = Current;
        Matches = _diagram.Document.Find(_text, _matchCase);
        _at = current is null ? -1 : Matches.ToList().FindIndex(m => m.Id == current.Id);
        _message = null;
        Raise();
    }

    // An empty name means every property.
    private void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
