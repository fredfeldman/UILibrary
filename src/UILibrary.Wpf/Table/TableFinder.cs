using System.ComponentModel;
using System.Windows.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>A cell that a <see cref="TableFinder"/> found.</summary>
public sealed record TableMatch(object Row, DataGridColumn Column);

/// <summary>Finds and replaces texts in the rows and columns that a <see cref="UiTable"/> shows. The bar above the table shows it.</summary>
public sealed class TableFinder : INotifyPropertyChanged
{
    private readonly UiTable _table;
    private string _text = "", _replacement = "";
    private bool _matchCase, _wholeCell, _isOpen;
    private string? _message;
    private int _at = -1;

    internal TableFinder(UiTable table) => _table = table;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>What to look for, in the texts as the cells show them. Setting it goes to the first match.</summary>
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

    /// <summary>Finds only cells that have nothing but the text.</summary>
    public bool WholeCell
    {
        get => _wholeCell;
        set
        {
            if (value == _wholeCell) return;
            _wholeCell = value;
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
            if (value) Refresh();
            Raise();
        }
    }

    /// <summary>Row by row, in the order of the columns.</summary>
    public IReadOnlyList<TableMatch> Matches { get; private set; } = [];
    /// <summary>The match that is selected in the table.</summary>
    public TableMatch? Current => _at >= 0 && _at < Matches.Count ? Matches[_at] : null;
    /// <summary>Whether the table lets the user replace: it needs AllowBlockEdit, which has undo.</summary>
    public bool CanReplace => _table.AllowBlockEdit && !_table.IsReadOnly;
    /// <summary>What the last search or replacement did, such as "2 of 5".</summary>
    public string Message => _message ?? (_text == "" ? "" : Matches.Count == 0 ? UiTexts.Get("Not found") : Current is null ? UiTexts.Fill($"{Matches.Count:N0} found") : UiTexts.Fill($"{_at + 1:N0} of {Matches.Count:N0}"));

    public void FindNext() => Step(1);
    public void FindPrevious() => Step(-1);

    /// <summary>Replaces the text in the selected match, and goes to the next one.</summary>
    public void Replace()
    {
        if (!CanReplace) return;
        if (Current is not { } match)
        {
            FindNext();
            return;
        }
        var at = _at;
        var result = _table.ReplaceIn([match]);
        Refresh();
        // What was replaced is no longer a match, unless the new text has the old one in it.
        var stayed = Matches.Count > 0 && Matches.ElementAtOrDefault(at) is { } same && ReferenceEquals(same.Row, match.Row) && same.Column == match.Column;
        _at = Matches.Count == 0 ? -1 : (stayed ? at + 1 : at) % Matches.Count;
        _message = result.HasChanges ? null : Tell(result, 1);
        Show();
    }

    /// <summary>Replaces the text in every match, as one step of undo.</summary>
    public TableEditResult ReplaceAll()
    {
        if (!CanReplace || _text == "") return new TableEditResult(TableEditKind.Replace);
        Refresh();
        var tried = Matches.Count;
        var result = _table.ReplaceIn(Matches);
        Refresh();
        _at = -1;
        _message = Tell(result, tried);
        Raise();
        return result;
    }

    private static string Tell(TableEditResult result, int tried)
    {
        var text = UiTexts.Fill($"{result.Changes.Count:N0} replaced");
        if (result.Rejected.Count > 0) return UiTexts.Fill($"{text}, {result.Rejected.Count:N0} not taken: {result.Rejected[0].Reason}");
        return tried == result.Changes.Count ? text : UiTexts.Fill($"{text}, {tried - result.Changes.Count:N0} cannot be changed");
    }

    private void Step(int by)
    {
        Refresh();
        if (Matches.Count > 0) _at = _at < 0 ? by > 0 ? 0 : Matches.Count - 1 : (_at + by + Matches.Count) % Matches.Count;
        Show();
    }

    private void Search()
    {
        _at = -1;
        Refresh();
        if (Matches.Count > 0) _at = 0;
        Show();
    }

    private void Show()
    {
        if (Current is { } match) _table.ShowCell(match.Row, match.Column);
        Raise();
    }

    /// <summary>The match that was selected stays, when it still is one.</summary>
    private void Refresh()
    {
        var current = Current;
        var matches = _table.FindCells(_text, _matchCase, _wholeCell);
        Matches = matches;
        _at = current is null ? -1 : matches.FindIndex(m => ReferenceEquals(m.Row, current.Row) && m.Column == current.Column);
        _message = null;
    }

    /// <summary>After an edit or another filter. What the bar says about a replacement stays.</summary>
    internal void OnTableChanged()
    {
        if (!_isOpen || _text == "") return;
        var message = _message;
        Refresh();
        _message = message;
        Raise();
    }

    // An empty name means every property.
    private void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
