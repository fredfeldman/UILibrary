namespace UILibrary.Wpf.CodeEditing;

/// <summary>A line in the list that opens while the user types.</summary>
/// <param name="Text">What goes into the text.</param>
/// <param name="Description">Shown at the right.</param>
public sealed record CodeSuggestion(string Text, string? Description = null)
{
    public override string ToString() => Text;
}

/// <summary>Asks for suggestions at the caret. Add them to <see cref="Suggestions"/>; the editor filters them by the letters typed.</summary>
public sealed class CodeSuggestingEventArgs : EventArgs
{
    internal CodeSuggestingEventArgs(int offset, string word, string before, bool isRequested) => (Offset, Word, Before, IsRequested) = (offset, word, before, isRequested);

    /// <summary>Where the word starts in the text.</summary>
    public int Offset { get; }
    /// <summary>The letters before the caret.</summary>
    public string Word { get; }
    /// <summary>The line in front of the word. It ends in a point after a name, such as <c>motor.</c></summary>
    public string Before { get; }
    /// <summary>The user pressed Ctrl+Space.</summary>
    public bool IsRequested { get; }
    /// <summary>Already has those of <see cref="UiCodeEditor.Suggestions"/>, except after a point.</summary>
    public IList<CodeSuggestion> Suggestions { get; } = [];
}
