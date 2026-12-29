using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Formulas;

/// <summary>What a formula has to give.</summary>
public enum FormulaResultKind { Any, Number, Text, TrueOrFalse }

/// <summary>
/// Text field for a <see cref="Formulas.Formula"/>. It suggests names and functions while the user types, shows the result at the right, and marks mistakes in the text.
/// Tab or Enter takes the chosen line of the list, Escape closes it, Ctrl+Space opens it.
/// </summary>
[TemplatePart(Name = "PART_List", Type = typeof(ListBox))]
[TemplatePart(Name = "PART_Popup", Type = typeof(Popup))]
[TemplatePart(Name = "PART_Marks", Type = typeof(FormulaMarks))]
public class UiFormulaField : UiTextField
{
    private readonly List<FormulaName> _watched = [];
    private ListBox? _list;
    private Popup? _popup;
    private FormulaMarks? _marks;
    private PopupFollower? _follower;
    private int _from, _to;       // what a line of the list replaces
    private bool _taking, _typed; // the text changes by a line of the list; the user typed and the focus is still here

    static UiFormulaField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiFormulaField), new FrameworkPropertyMetadata(typeof(UiFormulaField)));

    public UiFormulaField() => AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => _marks?.InvalidateVisual()));

    public static readonly DependencyProperty NamesProperty = DependencyProperty.Register(
        nameof(Names), typeof(IEnumerable<FormulaName>), typeof(UiFormulaField), new PropertyMetadata(null, OnNamesChanged));
    public static readonly DependencyProperty FunctionsProperty = DependencyProperty.Register(
        nameof(Functions), typeof(IEnumerable<FormulaFunction>), typeof(UiFormulaField), new PropertyMetadata(null, (d, _) => ((UiFormulaField)d).Read()));
    public static readonly DependencyProperty ResultKindProperty = DependencyProperty.Register(
        nameof(ResultKind), typeof(FormulaResultKind), typeof(UiFormulaField), new PropertyMetadata(FormulaResultKind.Any, (d, _) => ((UiFormulaField)d).Read()));
    public static readonly DependencyProperty ResultFormatProperty = DependencyProperty.Register(
        nameof(ResultFormat), typeof(string), typeof(UiFormulaField), new PropertyMetadata(null, (d, _) => ((UiFormulaField)d).Read()));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(UiFormulaField), new PropertyMetadata(null, (d, _) => ((UiFormulaField)d).Read()));
    public static readonly DependencyProperty ShowResultProperty = DependencyProperty.Register(
        nameof(ShowResult), typeof(bool), typeof(UiFormulaField), new PropertyMetadata(true, (d, _) => ((UiFormulaField)d).Read()));

    private static readonly DependencyPropertyKey FormulaKey = ReadOnly<Formula?>(nameof(Formula), null);
    public static readonly DependencyProperty FormulaProperty = FormulaKey.DependencyProperty;
    private static readonly DependencyPropertyKey ResultKey = ReadOnly<object?>(nameof(Result), null);
    public static readonly DependencyProperty ResultProperty = ResultKey.DependencyProperty;
    private static readonly DependencyPropertyKey ResultTextKey = ReadOnly<string?>(nameof(ResultText), null);
    public static readonly DependencyProperty ResultTextProperty = ResultTextKey.DependencyProperty;
    private static readonly DependencyPropertyKey MistakeKey = ReadOnly<FormulaException?>(nameof(Mistake), null);
    public static readonly DependencyProperty MistakeProperty = MistakeKey.DependencyProperty;
    private static readonly DependencyPropertyKey MistakeTextKey = ReadOnly<string?>(nameof(MistakeText), null);
    public static readonly DependencyProperty MistakeTextProperty = MistakeTextKey.DependencyProperty;
    private static readonly DependencyPropertyKey SuggestionsKey = ReadOnly<IReadOnlyList<FormulaSuggestion>>(nameof(Suggestions), []);
    public static readonly DependencyProperty SuggestionsProperty = SuggestionsKey.DependencyProperty;
    private static readonly DependencyPropertyKey HintKey = ReadOnly<string?>(nameof(Hint), null);
    public static readonly DependencyProperty HintProperty = HintKey.DependencyProperty;
    private static readonly DependencyPropertyKey IsDropDownOpenKey = DependencyProperty.RegisterReadOnly(
        nameof(IsDropDownOpen), typeof(bool), typeof(UiFormulaField), new PropertyMetadata(false, (d, e) => ((UiFormulaField)d).OnOpenChanged((bool)e.NewValue)));
    public static readonly DependencyProperty IsDropDownOpenProperty = IsDropDownOpenKey.DependencyProperty;

    private static DependencyPropertyKey ReadOnly<T>(string name, T value) => DependencyProperty.RegisterReadOnly(name, typeof(T), typeof(UiFormulaField), new PropertyMetadata(value));

    /// <summary>The names that a formula may use, with their values. A change of a value works the formula out again.</summary>
    public IEnumerable<FormulaName>? Names { get => (IEnumerable<FormulaName>?)GetValue(NamesProperty); set => SetValue(NamesProperty, value); }
    /// <summary>Functions of the app, besides the standard ones.</summary>
    public IEnumerable<FormulaFunction>? Functions { get => (IEnumerable<FormulaFunction>?)GetValue(FunctionsProperty); set => SetValue(FunctionsProperty, value); }
    /// <summary>Another kind of result is a mistake.</summary>
    public FormulaResultKind ResultKind { get => (FormulaResultKind)GetValue(ResultKindProperty); set => SetValue(ResultKindProperty, value); }
    /// <summary>For a number, such as <c>N1</c>.</summary>
    public string? ResultFormat { get => (string?)GetValue(ResultFormatProperty); set => SetValue(ResultFormatProperty, value); }
    /// <summary>Stands after a number in the result. The formula does not know it.</summary>
    public string? Unit { get => (string?)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    /// <summary>Shows the result at the right of the field.</summary>
    public bool ShowResult { get => (bool)GetValue(ShowResultProperty); set => SetValue(ShowResultProperty, value); }

    /// <summary>What the text means, or null while it has a mistake or is empty.</summary>
    public Formula? Formula => (Formula?)GetValue(FormulaProperty);
    /// <summary>A double, a string or a bool. Null with a mistake, or while a value is not known.</summary>
    public object? Result => GetValue(ResultProperty);
    /// <summary>The result as the field shows it.</summary>
    public string? ResultText => (string?)GetValue(ResultTextProperty);
    /// <summary>What is wrong, also while the user is still typing.</summary>
    public FormulaException? Mistake => (FormulaException?)GetValue(MistakeProperty);
    /// <summary>What the field says about it. It waits while the formula is only not finished yet.</summary>
    public string? MistakeText => (string?)GetValue(MistakeTextProperty);
    public IReadOnlyList<FormulaSuggestion> Suggestions => (IReadOnlyList<FormulaSuggestion>)GetValue(SuggestionsProperty);
    /// <summary>The function that the caret is in, or the chosen line, in words.</summary>
    public string? Hint => (string?)GetValue(HintProperty);
    public bool IsDropDownOpen => (bool)GetValue(IsDropDownOpenProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _popup = GetTemplateChild("PART_Popup") as Popup;
        _marks = GetTemplateChild("PART_Marks") as FormulaMarks;
        _list = GetTemplateChild("PART_List") as ListBox;
        if (_marks is not null) _marks.Field = this;
        if (_list is null) return;
        _list.SelectionChanged += (_, _) => SetHint();
        _list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(_list, source) is ListBoxItem { Content: FormulaSuggestion line }) Take(line);
        };
    }

    // What the text means

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        _typed = IsKeyboardFocused;
        Read();
        if (IsKeyboardFocused && !_taking) Suggest(false);
    }

    private void Read()
    {
        Formula? formula = null;
        FormulaException? mistake = null;
        object? result = null;
        if (!string.IsNullOrWhiteSpace(Text) && Formula.TryParse(Text, out formula, out mistake, Functions))
        {
            // Names that are not there are found also where the values are not needed.
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in Names ?? []) values.TryAdd(name.Name, name.Value);
            foreach (var use in formula.Uses)
            {
                if (values.ContainsKey(use.Name)) continue;
                mistake = FormulaException.UnknownName(use);
                break;
            }
            try
            {
                if (mistake is null) result = formula.Evaluate(name => values[name]);
                if (result is not null && !IsWanted(result)) mistake = new(UiTexts.Fill($"The result has to be {(ResultKind switch { FormulaResultKind.Number => UiTexts.Get("a number"), FormulaResultKind.Text => UiTexts.Get("a text"), _ => UiTexts.Get("true or false") })}."), 0, Text.Length);
            }
            catch (FormulaException e) { mistake = e; }
            if (mistake is not null) result = null;
        }
        SetValue(FormulaKey, mistake is null ? formula : null);
        SetValue(MistakeKey, mistake);
        SetValue(ResultKey, result);
        SetValue(ResultTextKey, !ShowResult || result is null ? null : "= " + Write(result));
        ShowMistake();
    }

    private bool IsWanted(object result) => ResultKind switch { FormulaResultKind.Number => result is double, FormulaResultKind.Text => result is string, FormulaResultKind.TrueOrFalse => result is bool, _ => true };

    private string Write(object result) => result switch
    {
        double number => number.ToString(string.IsNullOrEmpty(ResultFormat) ? "G10" : ResultFormat, CultureInfo.CurrentCulture) + (string.IsNullOrEmpty(Unit) ? "" : " " + Unit),
        bool yes => yes ? "true" : "false",
        _ => (string)result,
    };

    private void ShowMistake()
    {
        // A name that ends at the caret may still get longer.
        var waits = _typed && Mistake is { } mistake && (mistake.IsUnfinished || mistake.Start + mistake.Length == CaretIndex && WordAt(CaretIndex) is not null);
        SetValue(MistakeTextKey, waits ? null : Mistake?.Message);
        AutomationProperties.SetItemStatus(this, MistakeText ?? ResultText ?? "");
        _marks?.InvalidateVisual();
    }

    private static void OnNamesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (UiFormulaField)d;
        // Weak, so that names that outlive the window do not keep the field.
        if (e.OldValue is INotifyCollectionChanged before) CollectionChangedEventManager.RemoveHandler(before, field.OnNamesListChanged);
        if (e.NewValue is INotifyCollectionChanged after) CollectionChangedEventManager.AddHandler(after, field.OnNamesListChanged);
        field.WatchNames();
    }

    private void OnNamesListChanged(object? sender, NotifyCollectionChangedEventArgs e) => WatchNames();

    private void WatchNames()
    {
        foreach (var name in _watched) PropertyChangedEventManager.RemoveHandler(name, OnNameChanged, "");
        _watched.Clear();
        _watched.AddRange(Names ?? []);
        foreach (var name in _watched) PropertyChangedEventManager.AddHandler(name, OnNameChanged, "");
        Read();
    }

    private void OnNameChanged(object? sender, PropertyChangedEventArgs e) => Read();

    // The list

    /// <summary>The letters of a name right before a place, or null when there are none.</summary>
    private (int From, int To)? WordAt(int place)
    {
        var (from, to) = (Math.Min(place, Text.Length), Math.Min(place, Text.Length));
        // Inside of brackets the name is all that is in them.
        var open = Text.LastIndexOf('[', Math.Max(from - 1, 0));
        if (open >= 0 && open < from && Text.IndexOf(']', open) is var close && (close < 0 || close >= from) && !IsInText(open)) return (open, close < 0 ? to : close + 1);
        while (from > 0 && IsLetter(Text[from - 1])) from--;
        while (from < to && !char.IsLetter(Text[from]) && Text[from] != '_') from++;
        if (from == to || from > 0 && IsLetter(Text[from - 1]) || IsInText(from)) return null;
        while (to < Text.Length && IsLetter(Text[to])) to++;
        return (from, to);
        static bool IsLetter(char c) => char.IsLetterOrDigit(c) || c is '_' or '.';
    }

    // A text can also have the quotation marks of a word processor, see FormulaParser.
    private bool IsInText(int place) => Text.Take(place).Count(c => c is '"' or '“' or '”') % 2 == 1;

    /// <summary>Opens the list for the letters before the caret.</summary>
    /// <param name="all">Also without any letters.</param>
    internal void Suggest(bool all)
    {
        if (IsReadOnly) return;
        var word = WordAt(CaretIndex);
        (_from, _to) = word ?? (CaretIndex, CaretIndex);
        var typed = Text[_from..CaretIndex].TrimStart('[').Trim();
        IReadOnlyList<FormulaSuggestion> lines = word is null && !all || IsInText(_from) ? [] : [.. All()
            .Where(l => l.Name.Contains(typed, StringComparison.OrdinalIgnoreCase))
            .OrderBy(l => l.Name.Equals(typed, StringComparison.OrdinalIgnoreCase) ? 0 : l.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? 1 : 2)];
        // A list with only what is there already is no help.
        if (lines.Count == 1 && lines[0].Text == Text[_from.._to]) lines = [];
        SetValue(SuggestionsKey, lines);
        if (_list is not null) _list.SelectedIndex = lines.Count > 0 && (all || lines[0].Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase)) ? 0 : -1;
        SetHint();
        SetValue(IsDropDownOpenKey, lines.Count > 0 || Hint is not null);
    }

    private IEnumerable<FormulaSuggestion> All()
    {
        var functions = (Functions ?? []).Concat(FormulaFunction.Standard).DistinctBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
        return (Names ?? []).Where(n => !string.IsNullOrEmpty(n.Name) && !n.Name.Contains(']')).DistinctBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
            .Select(n => new FormulaSuggestion(n.Name, Formula.Write(n.Name), n.Description, null))
            .Concat(functions.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Select(f => new FormulaSuggestion(f.Name, f.Name, f.Description, f)));
    }

    private void SetHint()
    {
        var chosen = (_list?.SelectedItem as FormulaSuggestion)?.Function;
        var function = chosen ?? FunctionAt(CaretIndex);
        SetValue(HintKey, function is null ? null : $"{function}\n{function.Description}");
    }

    /// <summary>The function whose arguments are at a place.</summary>
    private FormulaFunction? FunctionAt(int place)
    {
        var open = new Stack<FormulaFunction?>();
        FormulaToken? before = null;
        foreach (var token in FormulaParser.Split(Text, out _))
        {
            if (token.Kind == FormulaTokenKind.End || token.End > place) break;
            if (token is { Kind: FormulaTokenKind.Sign, Text: "(" })
                open.Push(before is { Kind: FormulaTokenKind.Name } name ? (Functions ?? []).Concat(FormulaFunction.Standard).FirstOrDefault(f => f.Name.Equals(name.Text, StringComparison.OrdinalIgnoreCase)) : null);
            else if (token is { Kind: FormulaTokenKind.Sign, Text: ")" } && open.Count > 0) open.Pop();
            before = token;
        }
        return open.FirstOrDefault(f => f is not null);
    }

    private void Close() => SetValue(IsDropDownOpenKey, false);

    internal void Take(FormulaSuggestion line)
    {
        var text = line.Text;
        var hasBracket = _to < Text.Length && Text[_to] == '(';
        if (line.Function is not null && !hasBracket) text += "()";
        _taking = true;
        try
        {
            var caret = _from + text.Length;
            Select(_from, _to - _from);
            SelectedText = text; // keeps undo
            // Into the brackets, where arguments are to come.
            Select(line.Function is null ? caret : hasBracket ? caret + 1 : line.Function.Maximum > 0 ? caret - 1 : caret, 0);
        }
        finally { _taking = false; }
        SetValue(SuggestionsKey, Array.Empty<FormulaSuggestion>());
        SetHint();
        SetValue(IsDropDownOpenKey, Hint is not null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || IsReadOnly) return;
        var open = IsDropDownOpen && Suggestions.Count > 0;
        var chosen = open ? _list?.SelectedItem as FormulaSuggestion : null;
        switch (e.Key)
        {
            case Key.Space when Keyboard.Modifiers == ModifierKeys.Control: Suggest(true); break;
            case Key.F4 when !IsDropDownOpen: Suggest(true); break;
            case Key.F4: Close(); break;
            case Key.Down when open: Choose(1); break;
            case Key.Up when open: Choose(-1); break;
            case Key.PageDown when open: Choose(8); break;
            case Key.PageUp when open: Choose(-8); break;
            case Key.Escape when IsDropDownOpen: Close(); break;
            case Key.Enter or Key.Tab when chosen is not null: Take(chosen); break;
            // Not handled: Enter presses the default button, and Tab goes to the next field.
            case Key.Enter: Commit(); return;
            default: return;
        }
        e.Handled = true;
    }

    private void Choose(int lines)
    {
        if (_list is null) return;
        _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + lines, 0, Suggestions.Count - 1);
        if (_list.SelectedItem is not FormulaSuggestion line) return;
        _list.ScrollIntoView(line);
        // The focus is not in the list, so a screen reader does not read the line by itself.
        if (AutomationPeer.ListenerExists(AutomationEvents.Notification))
            UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent,
                string.IsNullOrEmpty(line.Description) ? line.Name : $"{line.Name}, {line.Description}", "UiFormulaField");
    }

    protected override void OnSelectionChanged(RoutedEventArgs e)
    {
        base.OnSelectionChanged(e);
        _marks?.InvalidateVisual();
        if (_taking || !IsDropDownOpen) return;
        // The caret left what the list is for. Typing comes here too, but then OnTextChanged opens the list again.
        if (Suggestions.Count > 0 && (CaretIndex < _from || CaretIndex > _to)) SetValue(SuggestionsKey, Array.Empty<FormulaSuggestion>());
        SetHint();
        if (Suggestions.Count == 0 && Hint is null) Close();
    }

    /// <summary>Takes the text as finished: mistakes show, and a binding gets it.</summary>
    internal void Commit()
    {
        Close();
        _typed = false;
        ShowMistake();
        UpdateSource();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Close();
        _typed = false;
        ShowMistake();
    }

    private void OnOpenChanged(bool isOpen)
    {
        _follower ??= new PopupFollower(this, () => _popup);
        _follower.IsOn = isOpen;
    }

    /// <summary>The bracket next to the caret and the one that belongs to it.</summary>
    internal (int First, int Second)? BracketsAtCaret()
    {
        if (!IsKeyboardFocused || SelectionLength > 0) return null;
        var open = new Stack<int>();
        foreach (var token in FormulaParser.Split(Text, out _))
        {
            if (token.Kind != FormulaTokenKind.Sign) continue;
            if (token.Text == "(") open.Push(token.Start);
            else if (token.Text == ")" && open.TryPop(out var first) && (Touches(first) || Touches(token.Start))) return (first, token.Start);
        }
        return null;
        bool Touches(int bracket) => CaretIndex == bracket || CaretIndex == bracket + 1;
    }
}

/// <summary>A name that formulas can use, such as a property of a device.</summary>
public class FormulaName : INotifyPropertyChanged
{
    private string _name = "";
    private string? _description;
    private object? _value;

    public FormulaName() { }
    public FormulaName(string name, object? value = null, string? description = null) => (Name, _value, _description) = (name, value, description);

    /// <summary>Any text without a closing square bracket. With spaces or signs in it, formulas have it in brackets: <c>[Cable length]</c>.</summary>
    public string Name { get => _name; set { _name = value ?? ""; Changed(nameof(Name)); } }
    /// <summary>For the list, such as "Load in A".</summary>
    public string? Description { get => _description; set { _description = value; Changed(nameof(Description)); } }
    /// <summary>A number, a text, true or false, or null while it is not known.</summary>
    public object? Value { get => _value; set { _value = value; Changed(nameof(Value)); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed(string property) => PropertyChanged?.Invoke(this, new(property));

    public override string ToString() => Name;
}

/// <summary>A line in the list of a <see cref="UiFormulaField"/>.</summary>
public sealed class FormulaSuggestion
{
    internal FormulaSuggestion(string name, string text, string? description, FormulaFunction? function) => (Name, Text, Description, Function) = (name, text, description, function);

    public string Name { get; }
    /// <summary>What goes into the formula.</summary>
    public string Text { get; }
    public string? Description { get; }
    /// <summary>Null for a name.</summary>
    public FormulaFunction? Function { get; }
    /// <summary>What the list shows.</summary>
    public string Label => Function is null ? Name : Name + "()";

    public override string ToString() => Label;
}

/// <summary>Draws behind the text of a <see cref="UiFormulaField"/>: a line under the mistake, and the brackets at the caret. Part of its template.</summary>
public class FormulaMarks : FrameworkElement
{
    public static readonly DependencyProperty MistakeBrushProperty = Brush(nameof(MistakeBrush));
    public static readonly DependencyProperty BracketBrushProperty = Brush(nameof(BracketBrush));

    public FormulaMarks() => (IsHitTestVisible, ClipToBounds) = (false, true);

    public Brush? MistakeBrush { get => (Brush?)GetValue(MistakeBrushProperty); set => SetValue(MistakeBrushProperty, value); }
    public Brush? BracketBrush { get => (Brush?)GetValue(BracketBrushProperty); set => SetValue(BracketBrushProperty, value); }

    internal UiFormulaField? Field { get; set; }

    private static DependencyProperty Brush(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(FormulaMarks), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override void OnRender(DrawingContext context)
    {
        if (Field is not { Text.Length: > 0 } field || !field.IsAncestorOf(this)) return;
        if (field.BracketsAtCaret() is { } brackets)
            foreach (var bracket in new[] { brackets.First, brackets.Second })
                if (Place(bracket, 1) is { } place) context.DrawRoundedRectangle(BracketBrush, null, place, 2, 2);
        if (field.MistakeText is null || field.Mistake is not { } mistake) return;
        // At the end of the text there is nothing to underline but its last character.
        var (start, length) = mistake.Start >= field.Text.Length ? (field.Text.Length - 1, 1) : (mistake.Start, Math.Max(mistake.Length, 1));
        if (Place(start, length) is not { } under) return;
        var line = new StreamGeometry();
        using (var draw = line.Open())
        {
            var y = Math.Floor(Math.Min(under.Bottom, ActualHeight)) - 1.5;
            draw.BeginFigure(new Point(under.X, y), false, false);
            var points = (int)Math.Ceiling(Math.Max(under.Width, 6) / 3);
            for (var i = 1; i <= points; i++) draw.LineTo(new Point(under.X + 3 * i, y - i % 2 * 2.5), true, true);
        }
        line.Freeze();
        context.DrawGeometry(null, new Pen(MistakeBrush, 1.3), line);
    }

    private Rect? Place(int start, int length)
    {
        var (first, last) = (Field!.GetRectFromCharacterIndex(start), Field.GetRectFromCharacterIndex(Math.Min(start + length, Field.Text.Length)));
        if (first.IsEmpty || last.IsEmpty) return null;
        // Over several lines, only the first one is marked.
        if (last.Y > first.Y + 1) last = new Rect(new Point(ActualWidth, first.Y), first.Size);
        return Field.TransformToDescendant(this).TransformBounds(new Rect(first.TopLeft, new Point(Math.Max(last.X, first.X + 1), first.Bottom)));
    }
}
