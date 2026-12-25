using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Automation.Text;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>Gives screen readers the text, the caret and the selection.</summary>
internal sealed class CodeViewPeer(CodeView view) : FrameworkElementAutomationPeer(view), ITextProvider, IValueProvider
{
    public CodeView View => view;

    protected override string GetClassNameCore() => nameof(Controls) + ".UiCodeEditor";
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Document;
    protected override bool IsControlElementCore() => true;
    protected override bool IsContentElementCore() => true;
    public override object? GetPattern(PatternInterface pattern) => pattern is PatternInterface.Text or PatternInterface.Value ? this : base.GetPattern(pattern);

    public IRawElementProviderSimple Me => ProviderFromPeer(this);

    public bool IsReadOnly => view.Owner.IsReadOnly;
    public string Value => view.Document.GetText();
    public void SetValue(string? value)
    {
        if (IsReadOnly || !IsEnabled()) throw new ElementNotEnabledException();
        view.Select(default, view.Document.EndPlace, false);
        view.Insert(value ?? "");
    }

    public ITextRangeProvider DocumentRange => new CodeRange(this, 0, view.Document.Length);
    public SupportedTextSelection SupportedTextSelection => SupportedTextSelection.Single;
    public ITextRangeProvider[] GetSelection() => [new CodeRange(this, view.Document.OffsetOf(view.SelectionStart), view.Document.OffsetOf(view.SelectionEnd))];
    public ITextRangeProvider[] GetVisibleRanges() => [new CodeRange(this, view.Document.OffsetOf(view.PlaceAt(default, out _)), view.Document.OffsetOf(view.PlaceAt(new Point(view.ActualWidth, view.ActualHeight), out _)))];
    public ITextRangeProvider RangeFromChild(IRawElementProviderSimple child) => throw new ArgumentException("The text has no elements in it.", nameof(child));
    public ITextRangeProvider RangeFromPoint(Point screen)
    {
        var at = view.Document.OffsetOf(view.PlaceAt(view.PointFromScreen(screen), out _));
        return new CodeRange(this, at, at);
    }
}

/// <summary>A part of the text for a screen reader, which moves through it by letters, words and lines.</summary>
internal sealed class CodeRange(CodeViewPeer peer, int start, int end) : ITextRangeProvider
{
    private int _start = start, _end = end;

    private CodeView View => peer.View;
    private CodeDocument Document => View.Document;

    // The text can have become shorter since.
    private (int Start, int End) Now()
    {
        var length = Document.Length;
        (_start, _end) = (Math.Min(_start, length), Math.Min(_end, length));
        return (_start, _end);
    }

    public ITextRangeProvider Clone() => new CodeRange(peer, _start, _end);
    public bool Compare(ITextRangeProvider range) => range is CodeRange other && Now() == other.Now();
    public int CompareEndpoints(TextPatternRangeEndpoint endpoint, ITextRangeProvider target, TextPatternRangeEndpoint targetEndpoint) => At(endpoint).CompareTo(((CodeRange)target).At(targetEndpoint));
    private int At(TextPatternRangeEndpoint endpoint) => endpoint == TextPatternRangeEndpoint.Start ? Now().Start : Now().End;

    /// <summary>Where the letter, word or line begins that this offset is in.</summary>
    private int StartOf(TextUnit unit, int offset)
    {
        var place = Document.PlaceAt(offset);
        return unit switch
        {
            TextUnit.Character => offset,
            TextUnit.Format or TextUnit.Word => place.Column >= Document[place.Line].Length ? offset : Document.OffsetOf(View.WordAt(place with { Column = place.Column }).From),
            TextUnit.Line or TextUnit.Paragraph => Document.OffsetOf(place with { Column = 0 }),
            _ => 0,
        };
    }

    private int Next(TextUnit unit, int offset)
    {
        var place = Document.PlaceAt(offset);
        var text = Document[place.Line];
        var isLast = place.Line + 1 == Document.Lines.Count;
        var nextLine = isLast ? Document.Length : Document.OffsetOf(new Place(place.Line + 1, 0));
        switch (unit)
        {
            case TextUnit.Character: return place.Column >= text.Length ? nextLine : offset + Math.Max(System.Globalization.StringInfo.GetNextTextElementLength(text.AsSpan(place.Column)), 1);
            case TextUnit.Format or TextUnit.Word:
                if (place.Column >= text.Length) return nextLine;
                var end = View.WordAt(new Place(place.Line, place.Column)).To.Column;
                if (end <= place.Column) end = place.Column + 1;
                // The blanks behind a word belong to it.
                while (end < text.Length && char.IsWhiteSpace(text[end])) end++;
                return Document.OffsetOf(place with { Column = end });
            case TextUnit.Line or TextUnit.Paragraph: return nextLine;
            default: return Document.Length;
        }
    }

    private int Previous(TextUnit unit, int offset)
    {
        if (offset == 0) return 0;
        if (unit is TextUnit.Page or TextUnit.Document) return 0;
        var place = Document.PlaceAt(offset);
        if (unit is TextUnit.Line or TextUnit.Paragraph) return Document.OffsetOf(new Place(place.Column > 0 ? place.Line : place.Line - 1, 0));
        if (place.Column == 0) return Document.OffsetOf(new Place(place.Line - 1, Document[place.Line - 1].Length));
        // The last start before here
        var at = Document.OffsetOf(place with { Column = 0 });
        for (var next = at; next < offset; next = Next(unit, next)) at = next;
        return at;
    }

    private int Step(TextUnit unit, int offset, int count, out int moved)
    {
        moved = 0;
        while (moved != count)
        {
            var next = count > 0 ? Next(unit, offset) : Previous(unit, offset);
            if (next == offset) break;
            offset = next;
            moved += Math.Sign(count);
        }
        return offset;
    }

    public void ExpandToEnclosingUnit(TextUnit unit)
    {
        var (from, _) = Now();
        _start = StartOf(unit, from);
        _end = Next(unit, _start);
    }

    public int Move(TextUnit unit, int count)
    {
        var (from, to) = Now();
        var place = Step(unit, from == to ? from : StartOf(unit, from), count, out var moved);
        // The end of the text has no letter behind it to stand on.
        if (from != to && moved > 0 && place == Document.Length && unit is not (TextUnit.Page or TextUnit.Document))
        {
            place = Previous(unit, place);
            moved--;
        }
        if (moved == 0 && count != 0) return 0;
        _start = place;
        _end = from == to ? place : Next(unit, place);
        return moved;
    }

    public int MoveEndpointByUnit(TextPatternRangeEndpoint endpoint, TextUnit unit, int count)
    {
        var (from, to) = Now();
        var place = Step(unit, endpoint == TextPatternRangeEndpoint.Start ? from : to, count, out var moved);
        Set(endpoint, place);
        return moved;
    }

    public void MoveEndpointByRange(TextPatternRangeEndpoint endpoint, ITextRangeProvider target, TextPatternRangeEndpoint targetEndpoint) => Set(endpoint, ((CodeRange)target).At(targetEndpoint));

    // An end that goes past the other one takes it along.
    private void Set(TextPatternRangeEndpoint endpoint, int place) =>
        (_start, _end) = endpoint == TextPatternRangeEndpoint.Start ? (place, Math.Max(_end, place)) : (Math.Min(_start, place), place);

    public string GetText(int maxLength)
    {
        var (from, to) = Now();
        if (maxLength >= 0) to = Math.Min(to, from + maxLength);
        return Document.GetText()[from..to];
    }

    public ITextRangeProvider? FindText(string text, bool backward, bool ignoreCase)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var (inside, compare) = (GetText(-1), ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        var at = backward ? inside.LastIndexOf(text, compare) : inside.IndexOf(text, compare);
        return at < 0 ? null : new CodeRange(peer, _start + at, _start + at + text.Length);
    }

    public object GetAttributeValue(int attribute) => attribute == TextPatternIdentifiers.IsReadOnlyAttribute.Id ? peer.IsReadOnly
        : attribute == TextPatternIdentifiers.FontNameAttribute.Id ? View.Owner.FontFamily.Source
        : attribute == TextPatternIdentifiers.FontSizeAttribute.Id ? View.Owner.FontSize * 72 / 96
        : AutomationElementIdentifiers.NotSupported;
    public ITextRangeProvider? FindAttribute(int attribute, object value, bool backward) => null;

    public double[] GetBoundingRectangles()
    {
        var (from, to) = Now();
        if (PresentationSource.FromVisual(View) is null) return [];
        var (first, last) = (Document.PlaceAt(from), Document.PlaceAt(to));
        var found = new List<double>();
        foreach (var place in View.RectsOf(first, last))
        {
            var (corner, end) = (View.PointToScreen(place.TopLeft), View.PointToScreen(place.BottomRight));
            found.AddRange([corner.X, corner.Y, end.X - corner.X, end.Y - corner.Y]);
        }
        return [.. found];
    }

    public IRawElementProviderSimple GetEnclosingElement() => peer.Me;
    public IRawElementProviderSimple[] GetChildren() => [];

    public void Select() => View.Select(Document.PlaceAt(Now().Start), Document.PlaceAt(Now().End));
    public void ScrollIntoView(bool alignToTop) => View.Show(Document.PlaceAt(Now().Start));
    public void AddToSelection() => throw new InvalidOperationException("Only one part can be selected.");
    public void RemoveFromSelection() => throw new InvalidOperationException("Only one part can be selected.");
}
