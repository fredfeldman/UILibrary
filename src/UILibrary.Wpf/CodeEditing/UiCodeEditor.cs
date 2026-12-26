using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.CodeEditing;

/// <summary>
/// Editor for code and other long texts: colors for a <see cref="LanguageName"/>, line numbers, folding, search and replace, marks for errors, and suggestions while typing.
/// It draws only the lines that are on the screen, so it stays quick with long texts.
/// </summary>
[TemplatePart(Name = "PART_Scroll", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_Search", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_Popup", Type = typeof(Popup))]
[TemplatePart(Name = "PART_List", Type = typeof(ListBox))]
public class UiCodeEditor : Control
{
    private readonly DispatcherTimer _finds, _hovers, _checks;
    private readonly List<Place> _back = [], _forward = []; // where the caret was before it went to a definition
    private readonly StackPanel _info = new() { MaxWidth = 480 };
    private readonly ToolTip _tip = new() { Placement = PlacementMode.Mouse };
    private ScrollViewer? _scroll;
    private TextBox? _search;
    private Popup? _popup;
    private ListBox? _list;
    private PopupFollower? _follower;
    private (string? Message, Place? Word) _pointed; // the mark and the word under the mouse
    private List<CodeArea> _marked = [], _checked = [];
    private int _version;      // of the text, to know whether a check is still about it
    private bool _checking, _checksAgain;
    private bool _changing;    // the text goes from the editor to the property, or back
    private bool _requested;   // the list was opened by key
    private Place _from;         // where the word starts that a line of the list replaces

    static UiCodeEditor()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiCodeEditor), new FrameworkPropertyMetadata(typeof(UiCodeEditor)));
        KeyboardNavigation.IsTabStopProperty.OverrideMetadata(typeof(UiCodeEditor), new FrameworkPropertyMetadata(false));
        Command(ApplicationCommands.Find, e => e.OpenSearch(false));
        Command(ApplicationCommands.Replace, e => e.OpenSearch(true), e => !e.IsReadOnly);
        Command(FindNextCommand, e => e.FindNext());
        Command(FindPreviousCommand, e => e.FindPrevious());
        Command(ReplaceCommand, e => e.ReplaceNext(), e => !e.IsReadOnly);
        Command(ReplaceAllCommand, e => e.ReplaceAll(), e => !e.IsReadOnly);
        Command(CloseSearchCommand, e => e.CloseSearch());
        Command(NextMarkCommand, e => e.GoToMark(true));
        Command(PreviousMarkCommand, e => e.GoToMark(false));
        Command(GoToPairCommand, e => e.View.GoToPair());
        Command(ShowInfoCommand, e => e.ShowInfo());
        Command(GoToDefinitionCommand, e => e.GoToDefinition(), e => e.DefinitionRequested is not null);
        Command(GoBackCommand, e => e.GoBack(), e => e._back.Count > 0);
        Command(GoForwardCommand, e => e.GoForward(), e => e._forward.Count > 0);
        Command(FormatCodeCommand, e => e.FormatCode(), e => !e.IsReadOnly);
        Command(ToggleCommentCommand, e => e.ToggleComment(), e => !e.IsReadOnly && e.View.Scanner.Language?.LineComment is not null);
        TextCommand(ApplicationCommands.Undo, v => v.Undo(), e => e.CanUndo);
        TextCommand(ApplicationCommands.Redo, v => v.Redo(), e => e.CanRedo);
        TextCommand(ApplicationCommands.Cut, v => v.Cut(), e => !e.IsReadOnly);
        TextCommand(ApplicationCommands.Copy, v => v.Copy(), _ => true);
        TextCommand(ApplicationCommands.Paste, v => v.Paste(), e => !e.IsReadOnly);
        TextCommand(ApplicationCommands.Delete, v => v.Press(Key.Delete, ModifierKeys.None), e => !e.IsReadOnly);
        TextCommand(ApplicationCommands.SelectAll, v => v.Select(default, v.Document.EndPlace, false), _ => true);
        void Input(ICommand command, Key key, ModifierKeys modifiers = ModifierKeys.None) => CommandManager.RegisterClassInputBinding(typeof(UiCodeEditor), new KeyBinding(command, key, modifiers));
        Input(FindNextCommand, Key.F3);
        Input(FindPreviousCommand, Key.F3, ModifierKeys.Shift);
        Input(NextMarkCommand, Key.F8);
        Input(PreviousMarkCommand, Key.F8, ModifierKeys.Shift);
        Input(ToggleCommentCommand, Key.Oem2, ModifierKeys.Control);
        Input(ToggleCommentCommand, Key.Divide, ModifierKeys.Control);
        Input(GoToPairCommand, Key.Oem6, ModifierKeys.Control);
        Input(ShowInfoCommand, Key.I, ModifierKeys.Control);
        Input(GoToDefinitionCommand, Key.F12);
        Input(GoBackCommand, Key.Left, ModifierKeys.Alt);
        Input(GoForwardCommand, Key.Right, ModifierKeys.Alt);
        Input(FormatCodeCommand, Key.F, ModifierKeys.Alt | ModifierKeys.Shift);
    }

    /// <summary>For the text. The fields of the search have commands of the same names.</summary>
    private static void TextCommand(ICommand command, Action<CodeView> run, Func<UiCodeEditor, bool> can) => CommandManager.RegisterClassCommandBinding(typeof(UiCodeEditor),
        new CommandBinding(command, (s, _) => run(((UiCodeEditor)s).View), (s, e) =>
        {
            if (e.OriginalSource is TextBox) return;
            e.CanExecute = can((UiCodeEditor)s);
            e.Handled = true;
        }));

    private static void Command(ICommand command, Action<UiCodeEditor> run, Func<UiCodeEditor, bool>? can = null) => CommandManager.RegisterClassCommandBinding(typeof(UiCodeEditor),
        new CommandBinding(command, (s, _) => run((UiCodeEditor)s), (s, e) => { e.CanExecute = can?.Invoke((UiCodeEditor)s) ?? true; e.Handled = true; }));

    public UiCodeEditor()
    {
        Finder = new CodeFinder();
        View = new CodeView(this);
        View.PreviewKeyDown += OnEditorKey;
        View.LostKeyboardFocus += (_, _) => CloseList();
        Unloaded += (_, _) => { HideTip(); CloseList(); };
        _finds = Later(150, () => FindAll(false));
        _hovers = Later(400, ShowPointed);
        _checks = Later(600, RunChecks);
        _tip.Content = _info;
        // The view draws with the brushes of the theme. These properties hear when it changes.
        SetResourceReference(PaperProperty, "Ui.Brush.Field");
        SetResourceReference(InkProperty, "Ui.Brush.Code.Keyword");
        SetBinding(EditorNameProperty, new Binding { Source = this, Path = new PropertyPath(AutomationProperties.NameProperty) });
        SetCurrentValue(ContextMenuProperty, Menu());
    }

    // Not in the style, which all threads of the app share.
    private static ContextMenu Menu()
    {
        static MenuItem Line(ICommand command) => new() { Command = command };
        static MenuItem Own(ICommand command, string text, string keys) => new() { Command = command, Header = text, InputGestureText = keys };
        return new ContextMenu
        {
            Items =
            {
                Line(ApplicationCommands.Undo), Line(ApplicationCommands.Redo), new Separator(),
                Line(ApplicationCommands.Cut), Line(ApplicationCommands.Copy), Line(ApplicationCommands.Paste), Line(ApplicationCommands.SelectAll), new Separator(),
                Line(ApplicationCommands.Find), Line(ApplicationCommands.Replace), Own(ToggleCommentCommand, UiTexts.Get("Comment"), "Ctrl+/"),
                Own(FormatCodeCommand, UiTexts.Get("Format"), UiTexts.Get("Alt+Shift+F")), Own(GoToDefinitionCommand, UiTexts.Get("Go to definition"), "F12"),
            },
        };
    }

    private DispatcherTimer Later(int milliseconds, Action run)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); run(); };
        timer.Stop();
        return timer;
    }

    public static RoutedCommand FindNextCommand { get; } = new(nameof(FindNext), typeof(UiCodeEditor));
    public static RoutedCommand FindPreviousCommand { get; } = new(nameof(FindPrevious), typeof(UiCodeEditor));
    public static RoutedCommand ReplaceCommand { get; } = new(nameof(ReplaceNext), typeof(UiCodeEditor));
    public static RoutedCommand ReplaceAllCommand { get; } = new(nameof(ReplaceAll), typeof(UiCodeEditor));
    public static RoutedCommand CloseSearchCommand { get; } = new(nameof(CloseSearch), typeof(UiCodeEditor));
    public static RoutedCommand NextMarkCommand { get; } = new("NextMark", typeof(UiCodeEditor));
    public static RoutedCommand PreviousMarkCommand { get; } = new("PreviousMark", typeof(UiCodeEditor));
    public static RoutedCommand ToggleCommentCommand { get; } = new(nameof(ToggleComment), typeof(UiCodeEditor));
    /// <summary>Goes from a bracket or the start of a block to the other end, and back.</summary>
    public static RoutedCommand GoToPairCommand { get; } = new("GoToPair", typeof(UiCodeEditor));
    /// <summary>Shows what the mouse would show at the caret.</summary>
    public static RoutedCommand ShowInfoCommand { get; } = new(nameof(ShowInfo), typeof(UiCodeEditor));
    public static RoutedCommand GoToDefinitionCommand { get; } = new(nameof(GoToDefinition), typeof(UiCodeEditor));
    public static RoutedCommand GoBackCommand { get; } = new(nameof(GoBack), typeof(UiCodeEditor));
    public static RoutedCommand GoForwardCommand { get; } = new(nameof(GoForward), typeof(UiCodeEditor));
    public static RoutedCommand FormatCodeCommand { get; } = new(nameof(FormatCode), typeof(UiCodeEditor));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(UiCodeEditor),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiCodeEditor)d).OnTextChanged(), (_, value) => value ?? "", true, UpdateSourceTrigger.LostFocus));
    public static readonly DependencyProperty LanguageNameProperty = Register<string?>(nameof(LanguageName), null, e => e.SetLanguage());
    public static readonly DependencyProperty TitleProperty = Register<string?>(nameof(Title), null, _ => { });
    public static readonly DependencyProperty IsReadOnlyProperty = Register(nameof(IsReadOnly), false, e => e.CloseList());
    public static readonly DependencyProperty IsModifiedProperty = DependencyProperty.Register(nameof(IsModified), typeof(bool), typeof(UiCodeEditor),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => { if (!((UiCodeEditor)d)._changing) ((UiCodeEditor)d).Document.IsModified = (bool)e.NewValue; }));
    public static readonly DependencyProperty ShowLineNumbersProperty = Register(nameof(ShowLineNumbers), true, e => e.View.Restyle());
    public static readonly DependencyProperty ShowFoldingProperty = Register(nameof(ShowFolding), true, e => e.View.RefreshFolds());
    public static readonly DependencyProperty WrapLinesProperty = Register(nameof(WrapLines), false, e => e.View.Restyle());
    public static readonly DependencyProperty IndentSizeProperty = DependencyProperty.Register(nameof(IndentSize), typeof(int), typeof(UiCodeEditor),
        new PropertyMetadata(4, (d, _) => ((UiCodeEditor)d).View.Restyle()), value => (int)value is >= 1 and <= 16);
    public static readonly DependencyProperty UsesTabsProperty = Register(nameof(UsesTabs), false, _ => { });
    public static readonly DependencyProperty ShowBlanksProperty = Register(nameof(ShowBlanks), false, e => e.View.InvalidateVisual());
    public static readonly DependencyProperty AutoIndentProperty = Register(nameof(AutoIndent), true, _ => { });
    public static readonly DependencyProperty ShowPairsProperty = Register(nameof(ShowPairs), true, e => { e.View.ForgetPair(); e.View.InvalidateVisual(); });
    public static readonly DependencyProperty ChecksProperty = Register<IEnumerable<ICodeCheck>?>(nameof(Checks), null, e => e.CheckSoon());
    public static readonly DependencyProperty MarksProperty = DependencyProperty.Register(nameof(Marks), typeof(IEnumerable<CodeMark>), typeof(UiCodeEditor), new PropertyMetadata(null, OnMarksChanged));
    public static readonly DependencyProperty SuggestionsProperty = Register<IEnumerable<CodeSuggestion>?>(nameof(Suggestions), null, _ => { });

    public static readonly DependencyProperty IsSearchOpenProperty = Register(nameof(IsSearchOpen), false, e => e.OnSearchOpened());
    public static readonly DependencyProperty IsReplaceOpenProperty = Register(nameof(IsReplaceOpen), false, _ => { });
    public static readonly DependencyProperty SearchTextProperty = Register(nameof(SearchText), "", e => e.FindSoon());
    public static readonly DependencyProperty ReplaceTextProperty = Register(nameof(ReplaceText), "", _ => { });
    public static readonly DependencyProperty MatchCaseProperty = Register(nameof(MatchCase), false, e => e.FindSoon());
    public static readonly DependencyProperty WholeWordProperty = Register(nameof(WholeWord), false, e => e.FindSoon());
    public static readonly DependencyProperty UsePatternProperty = Register(nameof(UsePattern), false, e => e.FindSoon());

    private static readonly DependencyPropertyKey SearchStatusKey = ReadOnly(nameof(SearchStatus), "");
    public static readonly DependencyProperty SearchStatusProperty = SearchStatusKey.DependencyProperty;
    private static readonly DependencyPropertyKey LineKey = ReadOnly(nameof(Line), 1);
    public static readonly DependencyProperty LineProperty = LineKey.DependencyProperty;
    private static readonly DependencyPropertyKey ColumnKey = ReadOnly(nameof(Column), 1);
    public static readonly DependencyProperty ColumnProperty = ColumnKey.DependencyProperty;
    private static readonly DependencyPropertyKey ProblemsKey = ReadOnly<IReadOnlyList<CodeMark>>(nameof(Problems), []);
    public static readonly DependencyProperty ProblemsProperty = ProblemsKey.DependencyProperty;
    private static readonly DependencyPropertyKey ListedKey = ReadOnly<IReadOnlyList<CodeSuggestion>>("Listed", []);
    internal static readonly DependencyProperty ListedProperty = ListedKey.DependencyProperty;

    private static readonly DependencyProperty PaperProperty = Register<Brush?>("Paper", null, e => e.View?.Restyle());
    private static readonly DependencyProperty InkProperty = Register<Brush?>("Ink", null, e => e.View?.Restyle());
    private static readonly DependencyProperty EditorNameProperty = Register("EditorName", "", e => AutomationProperties.SetName(e.View, (string)e.GetValue(EditorNameProperty!)));

    private static DependencyProperty Register<T>(string name, T value, Action<UiCodeEditor> changed) => DependencyProperty.Register(name, typeof(T), typeof(UiCodeEditor),
        new FrameworkPropertyMetadata(value, (d, _) => changed((UiCodeEditor)d)));
    private static DependencyPropertyKey ReadOnly<T>(string name, T value) => DependencyProperty.RegisterReadOnly(name, typeof(T), typeof(UiCodeEditor), new PropertyMetadata(value));

    /// <summary>All of the text. Setting it starts over: the caret goes to the start, and there is nothing to undo.</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    /// <summary>The name of one of <see cref="CodeLanguage.All"/>, or the ending of a file, such as <c>.cs</c>. Any other name gives plain text.</summary>
    public string? LanguageName { get => (string?)GetValue(LanguageNameProperty); set => SetValue(LanguageNameProperty, value); }
    /// <summary>Heading in print, such as the name of the file.</summary>
    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    /// <summary>The text is not as it was when it was set. Set it to false after saving.</summary>
    public bool IsModified { get => (bool)GetValue(IsModifiedProperty); set => SetValue(IsModifiedProperty, value); }
    public bool ShowLineNumbers { get => (bool)GetValue(ShowLineNumbersProperty); set => SetValue(ShowLineNumbersProperty, value); }
    /// <summary>Lets the user close blocks, in languages where the editor knows them.</summary>
    public bool ShowFolding { get => (bool)GetValue(ShowFoldingProperty); set => SetValue(ShowFoldingProperty, value); }
    public bool WrapLines { get => (bool)GetValue(WrapLinesProperty); set => SetValue(WrapLinesProperty, value); }
    /// <summary>From 1 to 16.</summary>
    public int IndentSize { get => (int)GetValue(IndentSizeProperty); set => SetValue(IndentSizeProperty, value); }
    /// <summary>The Tab key writes a tab instead of blanks.</summary>
    public bool UsesTabs { get => (bool)GetValue(UsesTabsProperty); set => SetValue(UsesTabsProperty, value); }
    /// <summary>Shows blanks and tabs as signs.</summary>
    public bool ShowBlanks { get => (bool)GetValue(ShowBlanksProperty); set => SetValue(ShowBlanksProperty, value); }
    /// <summary>A new line after the start of a block stands further in, and the end of a block goes to where the block starts. Without it, a new line stands like the one above it.</summary>
    public bool AutoIndent { get => (bool)GetValue(AutoIndentProperty); set => SetValue(AutoIndentProperty, value); }
    /// <summary>Marks the bracket at the caret and the one that belongs to it, and the same for the words of a block.</summary>
    public bool ShowPairs { get => (bool)GetValue(ShowPairsProperty); set => SetValue(ShowPairsProperty, value); }
    /// <summary>Run a moment after each change, and mark what they find. See <see cref="CodeSyntaxCheck"/> and <see cref="CodeFormatCheck"/>.</summary>
    public IEnumerable<ICodeCheck>? Checks { get => (IEnumerable<ICodeCheck>?)GetValue(ChecksProperty); set => SetValue(ChecksProperty, value); }
    /// <summary>What the <see cref="Checks"/> found last, from the first line to the last.</summary>
    public IReadOnlyList<CodeMark> Problems => (IReadOnlyList<CodeMark>)GetValue(ProblemsProperty);
    /// <summary>Places with a wavy line and a message, such as errors.</summary>
    public IEnumerable<CodeMark>? Marks { get => (IEnumerable<CodeMark>?)GetValue(MarksProperty); set => SetValue(MarksProperty, value); }
    /// <summary>What the list offers everywhere. For what depends on the place, handle <see cref="Suggesting"/>.</summary>
    public IEnumerable<CodeSuggestion>? Suggestions { get => (IEnumerable<CodeSuggestion>?)GetValue(SuggestionsProperty); set => SetValue(SuggestionsProperty, value); }

    public bool IsSearchOpen { get => (bool)GetValue(IsSearchOpenProperty); set => SetValue(IsSearchOpenProperty, value); }
    public bool IsReplaceOpen { get => (bool)GetValue(IsReplaceOpenProperty); set => SetValue(IsReplaceOpenProperty, value); }
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    /// <summary>With <see cref="UsePattern"/>, <c>$1</c> is what the first brackets of the pattern found.</summary>
    public string ReplaceText { get => (string)GetValue(ReplaceTextProperty); set => SetValue(ReplaceTextProperty, value); }
    public bool MatchCase { get => (bool)GetValue(MatchCaseProperty); set => SetValue(MatchCaseProperty, value); }
    public bool WholeWord { get => (bool)GetValue(WholeWordProperty); set => SetValue(WholeWordProperty, value); }
    /// <summary>The search text is a regular expression.</summary>
    public bool UsePattern { get => (bool)GetValue(UsePatternProperty); set => SetValue(UsePatternProperty, value); }
    /// <summary>Such as "3 of 17".</summary>
    public string SearchStatus => (string)GetValue(SearchStatusProperty);

    /// <summary>Where the caret is, from 1.</summary>
    public int Line => (int)GetValue(LineProperty);
    public int Column => (int)GetValue(ColumnProperty);

    /// <summary>Where the caret is, counted in letters from the start of the text. The end of a line counts as one or two.</summary>
    public int CaretOffset { get => Document.OffsetOf(View.Caret); set => View.Select(Document.PlaceAt(value), false); }
    public int SelectionStart => Document.OffsetOf(View.SelectionStart);
    /// <summary>With a block of columns selected, from its first to its last corner.</summary>
    public int SelectionLength => Document.OffsetOf(View.SelectionEnd) - SelectionStart;
    /// <summary>Setting it puts the text in the place of the selection, or at the caret. This also works in an editor that is read-only for the user.</summary>
    public string SelectedText
    {
        get => View.SelectedText;
        set => View.Insert(value ?? "");
    }
    public int LineCount => Document.Lines.Count;
    public bool CanUndo => !IsReadOnly && Document.CanUndo;
    public bool CanRedo => !IsReadOnly && Document.CanRedo;

    /// <summary>Selects a part of the text and shows it.</summary>
    /// <param name="start">Counted in letters from the start of the text.</param>
    public void Select(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Select(Document.PlaceAt(start), Document.PlaceAt(start + length));
    }

    public void SelectAll() => View.Select(default, Document.EndPlace, false);
    public void Undo() => View.Undo();
    public void Redo() => View.Redo();
    public void Cut() => View.Cut();
    public void Copy() => View.Copy();
    public void Paste() => View.Paste();

    /// <summary>The list is about to open.</summary>
    public event EventHandler<CodeSuggestingEventArgs>? Suggesting;
    /// <summary>The mouse rests on a word, or the user pressed Ctrl+I. Set <see cref="CodeInfoEventArgs.Info"/> to say something about it.</summary>
    public event EventHandler<CodeInfoEventArgs>? InfoRequested;
    /// <summary>The user wants to see where a word comes from: F12, or a click with Ctrl. Without a handler the editor does not offer it.</summary>
    public event EventHandler<CodeDefinitionEventArgs>? DefinitionRequested;

    internal CodeFinder Finder { get; }
    internal CodeView View { get; }
    internal CodeDocument Document => View.Document;
    internal List<CodeArea> Found { get; private set; } = [];
    internal List<CodeArea>? Matches => Finder.Matches;
    internal IReadOnlyList<CodeSuggestion> Listed => (IReadOnlyList<CodeSuggestion>)GetValue(ListedProperty);
    internal bool IsListOpen => _popup?.IsOpen == true;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_scroll is not null) _scroll.Content = null;
        _scroll = GetTemplateChild("PART_Scroll") as ScrollViewer;
        if (_scroll is not null) _scroll.Content = View;
        _search = GetTemplateChild("PART_Search") as TextBox;
        _popup = GetTemplateChild("PART_Popup") as Popup;
        _list = GetTemplateChild("PART_List") as ListBox;
        if (_popup is not null) _popup.PlacementTarget = View;
        foreach (var name in new[] { "PART_Search", "PART_Replace" })
            if (GetTemplateChild(name) is TextBox box) box.PreviewKeyDown += OnSearchKey;
        if (_list is not null)
            // Before the line can take the focus out of the text, which would close the list.
            _list.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (e.OriginalSource is not DependencyObject source || ItemsControl.ContainerFromElement(_list, source) is not ListBoxItem { Content: CodeSuggestion line }) return;
                e.Handled = true;
                Take(line);
            };
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (e.NewFocus == this) View.Focus();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        // The base class sets some before the view is there.
        if (View is not null && (e.Property == FontFamilyProperty || e.Property == FontSizeProperty || e.Property == FontStyleProperty || e.Property == FontWeightProperty || e.Property == FontStretchProperty
            || e.Property == ForegroundProperty || e.Property == TextOptions.TextFormattingModeProperty)) View.Restyle();
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        // The commands of the menu look for the element with the focus.
        if (e.OriginalSource is not TextBox) View.Focus();
        foreach (var line in ContextMenu?.Items.OfType<MenuItem>() ?? [])
            if (line.Command == GoToDefinitionCommand) line.Visibility = DefinitionRequested is null ? Visibility.Collapsed : Visibility.Visible;
        base.OnContextMenuOpening(e);
    }

    // The text

    private void OnTextChanged()
    {
        if (_changing) return;
        _changing = true;
        try
        {
            Document.SetText(Text);
            SetCurrentValue(IsModifiedProperty, false);
        }
        finally { _changing = false; }
        CloseList();
        _version++;
        _back.Clear();
        _forward.Clear();
        SetProblems([]);
        Mark();
        AfterChange();
        OnCaretMoved();
    }

    internal void OnChanged(CodeChange change)
    {
        _version++;
        foreach (var mark in Found) mark.Move(change);
        foreach (var list in new[] { _back, _forward }) for (var i = 0; i < list.Count; i++) list[i] = change.Move(list[i], false);
        foreach (var match in Matches ?? []) match.Move(change);
    }

    /// <summary>The user or the app has changed the text.</summary>
    internal void OnSettled()
    {
        _changing = true;
        var text = Document.GetText();
        try
        {
            SetCurrentValue(TextProperty, text);
            SetCurrentValue(IsModifiedProperty, Document.IsModified);
        }
        finally { _changing = false; }
        // What the text is bound to can have made another text of it.
        if (Text != text)
        {
            OnTextChanged();
            return;
        }
        HideTip();
        AfterChange();
        OnCaretMoved();
        if (AutomationPeer.ListenerExists(AutomationEvents.TextPatternOnTextChanged)) UIElementAutomationPeer.CreatePeerForElement(View)?.RaiseAutomationEvent(AutomationEvents.TextPatternOnTextChanged);
    }

    private void AfterChange()
    {
        CheckSoon();
        if (IsSearchOpen) Restart(_finds);
        else Finder.Clear();
    }

    private static void Restart(DispatcherTimer timer)
    {
        timer.Stop();
        timer.Start();
    }

    /// <summary>Goes to a place in the text and shows it.</summary>
    /// <param name="line">From 1. A number after the last line is the last line.</param>
    public void GoTo(int line, int column = 1)
    {
        line = Math.Clamp(line, 1, LineCount);
        View.Select(new Place(line - 1, Math.Max(column - 1, 0)), false);
    }

    private void Select(Place from, Place to) => View.Select(from, to);

    /// <summary>Makes the selected lines comments, or code again when all of them are comments. Only in a language with comments for one line.</summary>
    public void ToggleComment()
    {
        if (IsReadOnly || View.Scanner.Language?.LineComment is not { } sign) return;
        var lines = View.SelectedLines().Select(l => (Line: l, Text: Document[l])).Where(l => !string.IsNullOrWhiteSpace(l.Text)).Select(l => (l.Line, l.Text, Indent: l.Text.Length - l.Text.TrimStart().Length)).ToList();
        if (lines.Count == 0) return;
        var isComment = lines.All(l => l.Text.AsSpan(l.Indent).StartsWith(sign));
        var indent = lines.Min(l => l.Indent);
        using (Document.Group())
            foreach (var (line, text, own) in lines)
            {
                var start = new Place(line, isComment ? own : indent);
                var blank = isComment && text.Length > own + sign.Length && text[own + sign.Length] == ' ' ? 1 : 0;
                Document.Replace(start, isComment ? start with { Column = own + sign.Length + blank } : start, isComment ? "" : sign + " ");
            }
    }

    // The look

    internal Brush Brush(string key) => TryFindResource("Ui.Brush." + key) as Brush ?? Brushes.Gray;

    private void SetLanguage()
    {
        View.SetLanguage(CodeLanguage.Find(LanguageName));
        CheckSoon();
    }

    internal bool IsInWord(char c) => char.IsLetterOrDigit(c) || c == '_' || View.Scanner.Language?.WordSigns.Contains(c) == true;

    /// <summary>Closes all blocks, or opens them.</summary>
    public void FoldAll(bool isFolded) => View.FoldAll(isFolded);

    // Marks

    private static void OnMarksChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var editor = (UiCodeEditor)d;
        // Weak, so that a list that outlives the window does not keep the editor.
        if (e.OldValue is INotifyCollectionChanged before) CollectionChangedEventManager.RemoveHandler(before, editor.OnMarkListChanged);
        if (e.NewValue is INotifyCollectionChanged after) CollectionChangedEventManager.AddHandler(after, editor.OnMarkListChanged);
        editor.Mark();
    }

    private void OnMarkListChanged(object? sender, NotifyCollectionChangedEventArgs e) => Mark(true);

    /// <param name="keeps">A mark that was there already stays where it has moved to.</param>
    private void Mark(bool keeps = false)
    {
        var before = new Dictionary<CodeMark, CodeArea>(ReferenceEqualityComparer.Instance);
        if (keeps) foreach (var area in _marked) before.TryAdd(area.Mark!, area);
        _marked = Place(Marks ?? [], before);
        ShowMarks();
    }

    private void ShowMarks()
    {
        Found = [.. _marked, .. _checked];
        View.InvalidateVisual();
    }

    private List<CodeArea> Place(IEnumerable<CodeMark> marks, Dictionary<CodeMark, CodeArea>? before = null)
    {
        var places = new List<CodeArea>();
        foreach (var mark in marks)
        {
            if (before?.TryGetValue(mark, out var known) == true)
            {
                places.Add(known);
                continue;
            }
            var line = Math.Clamp(mark.Line - 1, 0, LineCount - 1);
            var text = Document[line];
            var start = Math.Clamp(mark.Column - 1, 0, text.Length);
            var to = new Place(line, start);
            if (mark.Length > 0) to = Document.PlaceAt(Document.OffsetOf(to) + Math.Min(mark.Length, Document.Length));
            else
            {
                var end = start;
                while (end < text.Length && IsInWord(text[end])) end++;
                to = new Place(line, end);
            }
            if (to == new Place(line, start)) to = new Place(line, Math.Min(start + 1, text.Length));
            if (to.Line == line && to.Column == start) start = 0; // at the end of a line, all of it
            places.Add(new CodeArea(new Place(line, start), to, mark));
        }
        return places;
    }

    // Checks

    private void CheckSoon()
    {
        if (Checks is not null) Restart(_checks);
        else
        {
            _checks.Stop();
            if (Problems.Count > 0) SetProblems([]);
        }
    }

    private CodeSource Source() => new(Text, View.Scanner.Language, IndentSize, UsesTabs) { CaretLine = View.IsKeyboardFocused ? View.Caret.Line : -1 };

    private static List<CodeMark> Run(IEnumerable<ICodeCheck> checks, CodeSource source) => [.. checks.SelectMany(c => c.Check(source)).OrderBy(m => m.Line).ThenBy(m => m.Column)];

    private async void RunChecks()
    {
        if (_checking)
        {
            _checksAgain = true;
            return;
        }
        if (Checks?.ToList() is not { } checks) return;
        var (version, source) = (_version, Source());
        _checking = true;
        try
        {
            var found = await Task.Run(() => Run(checks, source));
            // For a text that has changed, the next check is on its way.
            if (version == _version && Checks is not null) SetProblems(found);
        }
        finally { _checking = false; }
        if (!_checksAgain) return;
        _checksAgain = false;
        CheckSoon();
    }

    /// <summary>Runs the <see cref="Checks"/> now, such as before the text is saved, and gives what they found.</summary>
    public IReadOnlyList<CodeMark> Check()
    {
        _checks.Stop();
        SetProblems(Run(Checks ?? [], Source()));
        return Problems;
    }

    private void SetProblems(List<CodeMark> found)
    {
        if (found.Count == 0 && Problems.Count == 0) return;
        _checked = Place(found);
        SetValue(ProblemsKey, found);
        ShowMarks();
    }

    /// <summary>
    /// Puts indents, line ends and more right, in one step of undo. It goes by the <see cref="CodeFormatCheck"/> in <see cref="Checks"/>, or by a new one. False when there was nothing to do.
    /// </summary>
    public bool FormatCode()
    {
        if (IsReadOnly) return false;
        var wanted = (Checks?.OfType<CodeFormatCheck>().FirstOrDefault() ?? new CodeFormatCheck()).Arrange(Source());
        var version = _version;
        using (Document.Group())
            for (var i = wanted.Length - 1; i >= 0; i--)
            {
                var now = Document[i];
                if (wanted[i] is not { } then)
                {
                    Document.Replace(new Place(i, 0), new Place(i + 1, 0), "");
                    continue;
                }
                if (now == then) continue;
                // Only what is different, so that the caret stays at its word.
                var start = now.AsSpan().CommonPrefixLength(then);
                var end = 0;
                while (end < Math.Min(now.Length, then.Length) - start && now[^(end + 1)] == then[^(end + 1)]) end++;
                Document.Replace(new Place(i, start), new Place(i, now.Length - end), then[start..^end]);
            }
        return _version != version;
    }

    /// <summary>Goes to the next place in <see cref="Marks"/>, and from the last to the first.</summary>
    public void GoToMark(bool forward)
    {
        if (Found.Count == 0) return;
        var all = Found.OrderBy(m => m.From).ToList();
        var at = View.SelectionStart;
        var mark = forward ? all.Find(m => m.From > at) ?? all[0] : all.FindLast(m => m.From < at) ?? all[^1];
        Select(mark.From, mark.To);
        Announce(mark.Mark!.Message);
    }

    internal string? MessageAt(int offset) => MessageAt(Document.PlaceAt(offset));
    private string? MessageAt(Place place) => string.Join("\n", Found.Where(m => m.From <= place && (place < m.To || m.From == m.To && place == m.To)).Select(m => m.Mark!.Message)) is { Length: > 0 } text ? text : null;

    /// <summary>The mouse is over a letter, or over none.</summary>
    internal void OnPointed(Place? place)
    {
        (string? Message, Place? Word) now = place is { } at ? (MessageAt(at), InfoRequested is null ? null : WordAt(at)?.From) : default;
        if (now == _pointed) return;
        HideTip();
        _pointed = now;
        if (now != default) Restart(_hovers);
    }

    /// <summary>The word with a letter, but not in a comment or text.</summary>
    private (Place From, Place To)? WordAt(Place letter)
    {
        var text = Document[letter.Line];
        if (letter.Column >= text.Length || !IsInWord(text[letter.Column]) || IsInComment(letter with { Column = letter.Column + 1 })) return null;
        return View.WordAt(letter);
    }

    /// <summary>The word that the caret is in, or right behind.</summary>
    private (Place From, Place To)? WordAtCaret() => WordAt(View.Caret) ?? (View.Caret.Column > 0 ? WordAt(View.Caret with { Column = View.Caret.Column - 1 }) : null);

    private void ShowPointed()
    {
        _tip.Placement = PlacementMode.Mouse;
        ShowTip(_pointed.Message, _pointed.Word is { } word ? WordAt(word) : null);
    }

    /// <summary>Shows the message of a mark and what the app knows of the word at the caret.</summary>
    public void ShowInfo()
    {
        HideTip();
        if (View.RectOf(View.Caret) is not { IsEmpty: false } place) return;
        (_tip.Placement, _tip.PlacementRectangle) = (PlacementMode.Bottom, place);
        if (ShowTip(MessageAt(View.Caret), WordAtCaret()) is { } text) Announce(text);
    }

    private string? ShowTip(string? message, (Place From, Place To)? word)
    {
        object? info = null;
        if (word is var (from, to) && InfoRequested is { } ask)
        {
            var e = new CodeInfoEventArgs(Document.OffsetOf(from), Document.GetText(from, to), Document[from.Line][..from.Column]);
            ask(this, e);
            info = e.Info is "" ? null : e.Info;
        }
        _info.Children.Clear();
        foreach (var part in new[] { message, info })
            if (part is not null) _info.Children.Add(part as UIElement ?? (part is string text ? new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } : new ContentPresenter { Content = part }));
        if (_info.Children.Count == 0) return null;
        (_tip.PlacementTarget, _tip.IsOpen) = (View, true);
        return string.Join("\n", new[] { message, info as string }.Where(t => t is not null));
    }

    internal ToolTip Tip => _tip;

    private void HideTip()
    {
        _hovers.Stop();
        (_pointed, _tip.IsOpen) = (default, false);
    }

    // Definitions

    internal bool CanGoToDefinition(Place letter) => DefinitionRequested is not null && WordAt(letter) is not null;

    /// <summary>Asks the app where the word at the caret comes from, and goes there. False when the app does not know.</summary>
    public bool GoToDefinition()
    {
        if (DefinitionRequested is not { } ask || WordAtCaret() is not var (from, to)) return false;
        var (start, version) = (View.Caret, _version);
        var e = new CodeDefinitionEventArgs(Document.OffsetOf(from), Document.GetText(from, to), Document[from.Line][..from.Column]);
        ask(this, e);
        // The app can also have opened another text.
        if (e.Line < 1 || e.Line > LineCount) return e.Handled;
        if (version == _version)
        {
            _back.Add(start);
            _forward.Clear();
        }
        var place = new Place(e.Line - 1, Math.Clamp(e.Column - 1, 0, Document[e.Line - 1].Length));
        if (WordAt(place) is var (first, last) && first == place) Select(first, last);
        else View.Select(place, false);
        CommandManager.InvalidateRequerySuggested();
        return true;
    }

    /// <summary>Goes back to where the caret was before it went to a definition.</summary>
    public void GoBack() => Travel(_back, _forward);
    public void GoForward() => Travel(_forward, _back);

    private void Travel(List<Place> from, List<Place> to)
    {
        if (from.Count == 0) return;
        to.Add(View.Caret);
        View.Select(from[^1], false);
        from.RemoveAt(from.Count - 1);
        CommandManager.InvalidateRequerySuggested();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        // The buttons at the side of the mouse, as in a browser
        if (e.Handled || e.ChangedButton is not (MouseButton.XButton1 or MouseButton.XButton2) || _back.Count + _forward.Count == 0) return;
        if (e.ChangedButton == MouseButton.XButton1) GoBack();
        else GoForward();
        e.Handled = true;
    }

    private void Announce(string text)
    {
        if (AutomationPeer.ListenerExists(AutomationEvents.Notification))
            UIElementAutomationPeer.CreatePeerForElement(View)?.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, text, "UiCodeEditor");
    }

    // Search

    /// <summary>Opens the search with the selected text, if that is within one line.</summary>
    public void OpenSearch(bool replace = false)
    {
        if (View.HasSelection && SelectedText is var text && !text.Contains('\n')) SetCurrentValue(SearchTextProperty, UsePattern ? System.Text.RegularExpressions.Regex.Escape(text) : text);
        SetCurrentValue(IsReplaceOpenProperty, replace && !IsReadOnly);
        SetCurrentValue(IsSearchOpenProperty, true);
        FindAll(false);
        UpdateLayout();
        _search?.Focus();
        _search?.SelectAll();
    }

    public void CloseSearch()
    {
        SetCurrentValue(IsSearchOpenProperty, false);
        View.Focus();
    }

    private void OnSearchOpened()
    {
        if (IsSearchOpen) FindAll(false);
        else
        {
            _finds.Stop();
            Finder.Clear();
            View.InvalidateVisual();
        }
    }

    private void FindSoon()
    {
        if (IsSearchOpen) Restart(_finds);
    }

    private void FindAll(bool isNow)
    {
        var typed = _finds.IsEnabled || !isNow && _search?.IsKeyboardFocused == true;
        _finds.Stop();
        Finder.Find(Document, SearchText, MatchCase, WholeWord, UsePattern);
        // While the user types the text to search for, the view goes to the first place from the caret on.
        if (typed && Matches is { Count: > 0 } matches) Select(FirstFrom(matches, View.SelectionStart) ?? matches[0]);
        UpdateStatus();
        View.InvalidateVisual();
    }

    private void Select(CodeArea match) => Select(match.From, match.To);
    private static CodeArea? FirstFrom(List<CodeArea> matches, Place place) => matches.Find(m => m.From >= place);
    private bool IsSelected(CodeArea? match) => match is not null && match.From == View.SelectionStart && match.To == View.SelectionEnd;

    private void UpdateStatus()
    {
        var matches = Matches ?? [];
        var index = matches.FindIndex(m => m.From >= View.SelectionStart);
        SetValue(SearchStatusKey, SearchText.Length == 0 ? "" : matches.Count == 0 ? Finder.Problem ?? UiTexts.Get("Not found")
            : (index >= 0 && IsSelected(matches[index]) ? UiTexts.Format("{0:N0} of {1:N0}", index + 1, matches.Count) : UiTexts.Format("{0:N0} found", matches.Count)) + (Finder.Problem is null ? "" : $" ({Finder.Problem.ToLowerInvariant()})"));
    }

    /// <summary>Goes to the next place that has the text, and from the last to the first.</summary>
    public void FindNext() => Step(m => m.Find(a => a.From > View.SelectionStart || a.From == View.SelectionStart && !View.HasSelection) ?? m[0]);
    public void FindPrevious() => Step(m => m.FindLast(a => a.From < View.SelectionStart) ?? m[^1]);

    private void Step(Func<List<CodeArea>, CodeArea> choose)
    {
        if (SearchText.Length == 0)
        {
            OpenSearch();
            return;
        }
        // What was typed or changed right before counts too.
        if (_finds.IsEnabled || Matches is null)
        {
            _finds.Stop();
            FindAll(true);
        }
        if (Matches is { Count: > 0 } matches) Select(choose(matches));
        UpdateStatus();
    }

    /// <summary>Replaces the place that is selected, and goes to the next one. When none is selected it only goes there.</summary>
    public void ReplaceNext()
    {
        if (IsReadOnly || SearchText.Length == 0) return;
        _finds.Stop();
        FindAll(true);
        var here = FirstFrom(Matches ?? [], View.SelectionStart);
        if (here is not null && IsSelected(here) && Finder.Replacement(Document, here, ReplaceText) is { } text)
        {
            View.Select(Document.Replace(here.From, here.To, text), false);
            _finds.Stop();
            FindAll(true);
        }
        FindNext();
    }

    /// <summary>Replaces all places in one step of undo, and says how many there were.</summary>
    public int ReplaceAll()
    {
        if (IsReadOnly || SearchText.Length == 0) return 0;
        FindAll(true);
        var count = Finder.ReplaceAll(Document, ReplaceText);
        _finds.Stop();
        FindAll(true);
        SetValue(SearchStatusKey, UiTexts.Format("{0:N0} replaced", count));
        return count;
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when sender != _search: ReplaceNext(); break;
            case Key.Enter when Keyboard.Modifiers == ModifierKeys.Shift: FindPrevious(); break;
            case Key.Enter: FindNext(); break;
            case Key.Escape: CloseSearch(); break;
            default: return;
        }
        e.Handled = true;
    }

    // Suggestions

    /// <summary>The user has typed something into the text.</summary>
    internal void OnTyped(string text)
    {
        if (text.Length == 1 && (IsInWord(text[0]) || text == ".")) Suggest(false);
    }

    /// <summary>Opens the list for the letters before the caret.</summary>
    internal void Suggest(bool isRequested)
    {
        if (IsReadOnly) return;
        var (caret, line) = (View.Caret, Document[View.Caret.Line]);
        var start = caret.Column;
        while (start > 0 && IsInWord(line[start - 1])) start--;
        _from = caret with { Column = start };
        var word = line[start..caret.Column];
        var args = new CodeSuggestingEventArgs(Document.OffsetOf(_from), word, line[..start], isRequested);
        var isMember = args.Before.EndsWith('.');
        // A number is not the start of a word, and neither is what stands in a text or a comment.
        if (!isRequested && (word.Length == 0 && !isMember || word.Length > 0 && char.IsAsciiDigit(word[0]) || IsInComment(caret)))
        {
            CloseList();
            return;
        }
        if (!isMember) foreach (var one in Suggestions ?? []) args.Suggestions.Add(one);
        Suggesting?.Invoke(this, args);
        IReadOnlyList<CodeSuggestion> lines = [.. args.Suggestions.DistinctBy(s => s.Text).Where(s => s.Text.Contains(word, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Text.Equals(word, StringComparison.OrdinalIgnoreCase) ? 0 : s.Text.StartsWith(word, StringComparison.OrdinalIgnoreCase) ? 1 : 2)];
        // A list with only what is there already is no help.
        if (lines.Count == 0 || lines.Count == 1 && lines[0].Text == word)
        {
            CloseList();
            return;
        }
        _requested = isRequested;
        SetValue(ListedKey, lines);
        if (_list is null || _popup is null) return;
        _list.SelectedIndex = isRequested || lines[0].Text.StartsWith(word, StringComparison.OrdinalIgnoreCase) ? 0 : -1;
        if (_list.SelectedItem is not null) _list.ScrollIntoView(_list.SelectedItem);
        PlaceList(true);
        _popup.IsOpen = true;
        (_follower ??= new PopupFollower(this, () => _popup)).IsOn = true;
    }

    private bool IsInComment(Place place)
    {
        View.Scanner.ReadTo(place.Line);
        return Document.Lines[place.Line].Tokens.Any(t => t.Start < place.Column && t.End >= place.Column && t.Kind is CodeKind.Comment or CodeKind.String);
    }

    private void PlaceList(bool isOpening = false)
    {
        if (_popup is null || !isOpening && !_popup.IsOpen) return;
        if (View.RectOf(_from) is { IsEmpty: false } place) _popup.PlacementRectangle = place;
    }

    internal void OnScrolled()
    {
        HideTip();
        PlaceList();
    }

    private void CloseList()
    {
        if (_popup is null || !_popup.IsOpen) return;
        _popup.IsOpen = false;
        if (_follower is not null) _follower.IsOn = false;
    }

    internal void OnCaretMoved()
    {
        SetValue(LineKey, View.Caret.Line + 1);
        SetValue(ColumnKey, View.Caret.Column + 1);
        if (_tip.IsOpen) HideTip();
        if (_search?.IsKeyboardFocused != true && IsSearchOpen) UpdateStatus();
        if (AutomationPeer.ListenerExists(AutomationEvents.TextPatternOnTextSelectionChanged)) UIElementAutomationPeer.CreatePeerForElement(View)?.RaiseAutomationEvent(AutomationEvents.TextPatternOnTextSelectionChanged);
        if (!IsListOpen) return;
        var caret = View.Caret;
        if (caret.Line != _from.Line || caret < _from || View.HasSelection || Document.GetText(_from, caret).Any(c => !IsInWord(c))) CloseList();
        // Not in the middle of a change
        else Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (IsListOpen) Suggest(_requested); });
    }

    internal void Take(CodeSuggestion line)
    {
        CloseList();
        var (caret, text) = (View.Caret, Document[View.Caret.Line]);
        var end = caret.Column;
        while (end < text.Length && IsInWord(text[end])) end++;
        View.Select(Document.Replace(_from, caret with { Column = end }, line.Text), false);
        View.PlaceEnd(null);
    }

    private void OnEditorKey(object sender, KeyEventArgs e)
    {
        var chosen = IsListOpen ? _list?.SelectedItem as CodeSuggestion : null;
        switch (e.Key)
        {
            case Key.Space when Keyboard.Modifiers == ModifierKeys.Control: Suggest(true); break;
            case Key.Down when IsListOpen: Choose(1); break;
            case Key.Up when IsListOpen: Choose(-1); break;
            case Key.PageDown when IsListOpen: Choose(8); break;
            case Key.PageUp when IsListOpen: Choose(-8); break;
            case Key.Escape when IsListOpen: CloseList(); break;
            case Key.Escape when _tip.IsOpen: HideTip(); break;
            case Key.Escape when IsSearchOpen: CloseSearch(); break;
            case Key.Enter or Key.Tab when chosen is not null: Take(chosen); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Choose(int lines)
    {
        if (_list is null) return;
        _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + lines, 0, Listed.Count - 1);
        if (_list.SelectedItem is not CodeSuggestion line) return;
        _list.ScrollIntoView(line);
        // The focus is not in the list, so a screen reader does not read the line by itself.
        Announce(string.IsNullOrEmpty(line.Description) ? line.Text : $"{line.Text}, {line.Description}");
    }
}
