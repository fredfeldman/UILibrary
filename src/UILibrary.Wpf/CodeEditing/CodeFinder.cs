using System.Diagnostics;
using System.Text.RegularExpressions;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>Finds and replaces in the text of the editor.</summary>
internal sealed class CodeFinder
{
    public const int Most = 10_000;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);

    private Regex? _regex;
    private bool _isPattern;

    /// <summary>From the first to the last.</summary>
    public List<CodeArea>? Matches { get; private set; }
    /// <summary>Why there are no matches, or not all of them.</summary>
    public string? Problem { get; private set; }

    public void Clear() => (Matches, _regex, Problem) = (null, null, null);

    public void Find(CodeDocument document, string text, bool matchCase, bool wholeWord, bool isPattern)
    {
        Clear();
        if (text.Length == 0) return;
        _isPattern = isPattern;
        try
        {
            // \b does not do for whole words, because it needs a letter on one of its sides.
            var pattern = isPattern ? $"(?:{text})" : Regex.Escape(text);
            if (wholeWord) pattern = $@"(?<!\w){pattern}(?!\w)";
            _regex = new Regex(pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant | (matchCase ? RegexOptions.None : RegexOptions.IgnoreCase), Patience);
        }
        catch (ArgumentException)
        {
            Problem = UiTexts.Get("Not a pattern");
            return;
        }
        var found = new List<CodeArea>();
        var clock = Stopwatch.StartNew();
        try
        {
            foreach (var match in _regex.EnumerateMatches(Prepare(document.GetText())))
            {
                if (match.Length == 0) continue;
                if (found.Count == Most)
                {
                    Problem = UiTexts.Format("More than {0:N0}", Most);
                    break;
                }
                found.Add(new CodeArea(document.PlaceAt(match.Index), document.PlaceAt(match.Index + match.Length)));
                if (clock.Elapsed > 2 * Patience) throw new RegexMatchTimeoutException();
            }
        }
        catch (RegexMatchTimeoutException) { Problem = UiTexts.Get("Takes too long"); }
        Matches = found;
    }

    // For a pattern, $ is only right before \n. With two of them, a line that ends in \r\n has its end there too, and all places stay the same.
    private string Prepare(string text) => _isPattern ? text.Replace("\r\n", "\n\n") : text;

    /// <summary>What a match becomes. In a pattern, $1 is what its first brackets found.</summary>
    public string? Replacement(CodeDocument document, CodeArea match, string by)
    {
        if (_regex is null) return null;
        if (!_isPattern) return by;
        var (from, to) = (document.OffsetOf(match.From), document.OffsetOf(match.To));
        try
        {
            var found = _regex.Match(Prepare(document.GetText()), from);
            return found.Success && found.Index == from && found.Length == to - from ? Result(found, by) : null;
        }
        catch (RegexMatchTimeoutException) { return null; }
    }

    private static string Result(Match match, string by) => match.Result(by).Replace("\n\n", "\n");

    public int ReplaceAll(CodeDocument document, string by)
    {
        if (_regex is null || Matches is not { Count: > 0 } matches) return 0;
        List<(Place From, Place To, string Text)> changes = [];
        if (_isPattern)
        {
            try
            {
                for (var match = _regex.Match(Prepare(document.GetText())); match.Success; match = match.NextMatch())
                    if (match.Length > 0) changes.Add((document.PlaceAt(match.Index), document.PlaceAt(match.Index + match.Length), Result(match, by)));
            }
            catch (RegexMatchTimeoutException) { return 0; }
        }
        // The list has only so many of them.
        else if (matches.Count == Most)
        {
            foreach (var match in _regex.EnumerateMatches(document.GetText())) changes.Add((document.PlaceAt(match.Index), document.PlaceAt(match.Index + match.Length), by));
        }
        else changes.AddRange(matches.Select(m => (m.From, m.To, by)));
        // They would only move along with every change.
        Matches = null;
        // One step of undo. From the last to the first, so that the places before stay right.
        using (document.Group())
            for (var i = changes.Count - 1; i >= 0; i--) document.Replace(changes[i].From, changes[i].To, changes[i].Text);
        return changes.Count;
    }
}
