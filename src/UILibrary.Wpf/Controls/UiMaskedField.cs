using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Text field that only takes what fits a mask, such as <c>000-0000</c>. Fixed characters fill in by themselves.
/// Without a mask it holds any text.
/// </summary>
/// <remarks>
/// The mask has the characters of <see cref="MaskedTextProvider"/>: 0 a digit, 9 a digit or nothing, L a letter, ? a letter or nothing,
/// A a letter or digit, &gt; and &lt; upper and lower case from there on, and \ before a character that is meant as itself.
/// </remarks>
public class UiMaskedField : TextBox
{
    private MaskedTextProvider? _mask;
    private bool _updating;

    static UiMaskedField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiMaskedField), new FrameworkPropertyMetadata(typeof(UiMaskedField)));

    public UiMaskedField()
    {
        IsUndoEnabled = false; // the text box would undo to text that does not fit the mask
        CommandManager.AddPreviewExecutedHandler(this, OnCommand);
    }

    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiMaskedField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiMaskedField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiMaskedField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiMaskedField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiMaskedField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiMaskedField));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public static readonly DependencyProperty MaskProperty = DependencyProperty.Register(
        nameof(Mask), typeof(string), typeof(UiMaskedField), new PropertyMetadata(null, OnMaskChanged));
    public static readonly DependencyProperty PromptCharProperty = DependencyProperty.Register(
        nameof(PromptChar), typeof(char), typeof(UiMaskedField), new PropertyMetadata('_', OnMaskChanged));
    public static readonly DependencyProperty IncludeLiteralsProperty = DependencyProperty.Register(
        nameof(IncludeLiterals), typeof(bool), typeof(UiMaskedField), new PropertyMetadata(false, OnMaskChanged));
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(string), typeof(UiMaskedField), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => { if (!((UiMaskedField)d)._updating) ((UiMaskedField)d).Load(); }));
    private static readonly DependencyPropertyKey IsCompleteKey = DependencyProperty.RegisterReadOnly(
        nameof(IsComplete), typeof(bool), typeof(UiMaskedField), new PropertyMetadata(false));
    public static readonly DependencyProperty IsCompleteProperty = IsCompleteKey.DependencyProperty;

    public string? Mask { get => (string?)GetValue(MaskProperty); set => SetValue(MaskProperty, value); }
    /// <summary>Shown where a character is still missing.</summary>
    public char PromptChar { get => (char)GetValue(PromptCharProperty); set => SetValue(PromptCharProperty, value); }
    /// <summary>Whether <see cref="Value"/> has the fixed characters of the mask too.</summary>
    public bool IncludeLiterals { get => (bool)GetValue(IncludeLiteralsProperty); set => SetValue(IncludeLiteralsProperty, value); }
    /// <summary>What was typed, empty when nothing was. Bind to this, not to Text. A gap before other characters is a space.</summary>
    public string? Value { get => (string?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>True when every character that the mask needs is there. Without a mask, when there is any text.</summary>
    public bool IsComplete => (bool)GetValue(IsCompleteProperty);

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (_mask is { AssignedEditPositionCount: 0 }) Show(Math.Max(0, _mask.FindEditPositionFrom(0, true)));
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (_mask is not null) Show(CaretIndex); // hides an empty mask
    }

    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if (_mask is null || e.Handled || string.IsNullOrEmpty(e.Text)) return;
        e.Handled = true;
        Type(e.Text);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_mask is null || e.Handled) return;
        switch (e.Key)
        {
            case Key.Space: Type(" "); break; // a text box takes the space before it becomes text input
            case Key.Back: Erase(forward: false); break;
            case Key.Delete when Keyboard.Modifiers == ModifierKeys.None: Erase(forward: true); break;
            default: return;
        }
        e.Handled = true;
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        // Text from elsewhere: a drop, a screen reader, code. It is fitted into the mask.
        if (_updating) return;
        var (text, caret) = (Text, CaretIndex);
        if (_mask is not null) { _mask.Clear(); Insert(text, 0, true); }
        Show(caret, _mask is null ? text : null);
    }

    /// <summary>Types text at the caret, over the selection.</summary>
    internal void Type(string text)
    {
        if (IsReadOnly || _mask is null) return;
        var start = SelectionStart;
        Clear(start, SelectionLength);
        var end = Insert(text, start, true);
        var next = end == start ? start : _mask.FindEditPositionFrom(end, true);
        Show(next < 0 ? end : next);
    }

    /// <summary>Clears the selection, or else one character. The characters behind it stay where they are.</summary>
    internal void Erase(bool forward)
    {
        if (IsReadOnly || _mask is null) return;
        var caret = SelectionStart;
        if (SelectionLength > 0) Clear(caret, SelectionLength);
        else
        {
            var position = forward ? _mask.FindEditPositionFrom(caret, true) : caret == 0 ? -1 : _mask.FindEditPositionFrom(caret - 1, false);
            if (position < 0) return;
            Clear(position, 1);
            caret = forward ? position + 1 : position;
        }
        Show(caret);
    }

    private void OnCommand(object sender, ExecutedRoutedEventArgs e)
    {
        if (_mask is null) return;
        if (e.Command == ApplicationCommands.Paste)
        {
            e.Handled = true;
            string text;
            try { text = Clipboard.GetText(); }
            catch (System.Runtime.InteropServices.ExternalException) { return; } // another program has the clipboard open
            Type(text);
        }
        else if (e.Command == ApplicationCommands.Cut)
        {
            e.Handled = true;
            if (SelectionLength == 0) return;
            Copy();
            Erase(forward: true);
        }
    }

    private void Clear(int start, int length)
    {
        for (var i = start; i < Math.Min(start + length, _mask!.Length); i++)
            if (_mask.IsEditPosition(i)) _mask.Replace(' ', i);
    }

    /// <summary>Puts in what fits from a position on, and returns the position after it.</summary>
    private int Insert(string text, int position, bool hasLiterals)
    {
        foreach (var c in text)
        {
            if (position >= _mask!.Length) break;
            if (hasLiterals && !_mask.IsEditPosition(position) && _mask[position] == c) { position++; continue; }
            var next = _mask.FindEditPositionFrom(position, true);
            if (next >= 0 && (c == ' ' || c == PromptChar)) { Clear(next, 1); position = next + 1; }
            else if (next >= 0 && _mask.VerifyChar(c, next, out _) && _mask.Replace(c, next)) position = next + 1;
            else if (hasLiterals)
            {
                // A fixed character further on ends this part early: "10." in an IP address.
                for (var i = position; i < _mask.Length; i++)
                    if (!_mask.IsEditPosition(i) && _mask[i] == c) { position = i + 1; break; }
            }
        }
        return position;
    }

    private static void OnMaskChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (UiMaskedField)d;
        field._mask = string.IsNullOrEmpty(field.Mask) ? null
            : new MaskedTextProvider(field.Mask, CultureInfo.CurrentCulture, true, field.PromptChar, '\0', false) { ResetOnSpace = true, ResetOnPrompt = true };
        field.Load();
    }

    private void Load()
    {
        _mask?.Clear();
        if (_mask is not null) Insert(Value ?? "", 0, IncludeLiterals);
        Show(CaretIndex, _mask is null ? Value ?? "" : null, keepValue: true);
    }

    /// <summary>Shows what the mask has now. A value that came from outside is not written back.</summary>
    private void Show(int caret, string? plain = null, bool keepValue = false)
    {
        var empty = _mask is { AssignedEditPositionCount: 0 };
        _updating = true;
        try
        {
            SetCurrentValue(TextProperty, _mask is null ? plain ?? Text : empty && !IsKeyboardFocused ? "" : _mask.ToDisplayString());
            if (!keepValue) SetCurrentValue(ValueProperty, _mask is null ? Text : empty ? "" : _mask.ToString(false, IncludeLiterals));
            SetValue(IsCompleteKey, _mask?.MaskCompleted ?? Text.Length > 0);
        }
        finally { _updating = false; }
        CaretIndex = Math.Min(caret, Text.Length);
    }
}
