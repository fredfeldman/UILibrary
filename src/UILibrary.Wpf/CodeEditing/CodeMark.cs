using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>A place in the text with something to say about it, such as an error of a compiler.</summary>
/// <param name="Line">From 1.</param>
/// <param name="Column">From 1.</param>
/// <param name="Length">How many characters. Zero takes the word at the place, or the line.</param>
public sealed record CodeMark(int Line, int Column, int Length, string Message, Tone Tone = Tone.Danger)
{
    public override string ToString() => Message;
}

/// <summary>A part of the text that moves along when the text before it changes: a mark, or a place that the search found.</summary>
internal sealed class CodeArea(Place from, Place to, CodeMark? mark = null)
{
    public Place From { get; private set; } = from;
    public Place To { get; private set; } = to;
    public CodeMark? Mark => mark;

    public void Move(CodeChange change)
    {
        if (To < change.From) return;
        From = change.Move(From, true);
        To = Place.Max(change.Move(To, false), From);
    }
}
