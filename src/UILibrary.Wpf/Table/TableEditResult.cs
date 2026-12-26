using System.Windows.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>What changed the cells of a <see cref="UiTable"/>.</summary>
public enum TableEditKind { Typing, Paste, Fill, Clear, AddRow, DeleteRows, MoveRows, Undo, Redo, InsertRows, DuplicateRows, Replace, Import }

/// <summary>A cell that has another value now.</summary>
public sealed record CellChange(object Row, DataGridColumn Column, object? OldValue, object? NewValue);

/// <summary>A cell that did not take its new value. Row and Column are null where the table has no cell for the text.</summary>
public sealed record RejectedCell(object? Row, DataGridColumn? Column, string Text, string Reason);

/// <summary>What an edit of a <see cref="UiTable"/> did, and what it could not do.</summary>
public sealed class TableEditResult : EventArgs
{
    internal TableEditResult(TableEditKind kind) => Kind = kind;

    public TableEditKind Kind { get; }
    /// <summary>The changed cells, without those of added rows.</summary>
    public IReadOnlyList<CellChange> Changes { get; internal set; } = [];
    public IReadOnlyList<RejectedCell> Rejected { get; internal set; } = [];
    public IReadOnlyList<object> AddedRows { get; internal set; } = [];
    public IReadOnlyList<object> RemovedRows { get; internal set; } = [];
    public IReadOnlyList<object> MovedRows { get; internal set; } = [];
    /// <summary>Headings of an import for which the table has no column.</summary>
    public IReadOnlyList<string> UnknownHeaders { get; internal set; } = [];
    /// <summary>False when nothing is different from before.</summary>
    public bool HasChanges => Changes.Count + AddedRows.Count + RemovedRows.Count + MovedRows.Count > 0;

    /// <summary>One line for the user.</summary>
    public override string ToString()
    {
        static string Count(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count:N0} {many}";
        var done = new List<string>();
        if (Changes.Count > 0) done.Add(Count(Changes.Count, "cell changed", "cells changed"));
        if (AddedRows.Count > 0) done.Add(Count(AddedRows.Count, "row added", "rows added"));
        if (RemovedRows.Count > 0) done.Add(Count(RemovedRows.Count, "row removed", "rows removed"));
        if (MovedRows.Count > 0) done.Add(Count(MovedRows.Count, "row moved", "rows moved"));
        if (done.Count == 0) done.Add("Nothing changed");
        if (Rejected.Count > 0) done.Add($"{Count(Rejected.Count, "cell", "cells")} not taken: {Rejected[0].Reason}");
        if (UnknownHeaders.Count > 0) done.Add("no column to fill for " + string.Join(", ", UnknownHeaders.Take(3)) + (UnknownHeaders.Count > 3 ? " …" : ""));
        return string.Join(", ", done);
    }
}
