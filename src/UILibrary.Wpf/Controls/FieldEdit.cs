using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>Text that is typed in a field but not taken yet, for forms that are saved with a key.</summary>
internal static class FieldEdit
{
    /// <summary>Takes what is being typed inside the element, as when the focus leaves.</summary>
    public static void Commit(UIElement inside)
    {
        if (!inside.IsKeyboardFocusWithin || Keyboard.FocusedElement is not TextBox text) return;
        switch (text)
        {
            case UiNumericField number: number.Commit(); return;
            case UiSuggestField suggest: suggest.Commit(); break;
            case Formulas.UiFormulaField formula: formula.Commit(); break;
        }
        switch (text.TemplatedParent)
        {
            case UiColorField color: color.Commit(); return;
            case UiTimeField time: time.Commit(); return;
            case DatePicker date: date.SetCurrentValue(DatePicker.TextProperty, text.Text); return;
            case ComboBox combo: combo.GetBindingExpression(ComboBox.TextProperty)?.UpdateSource(); return;
        }
        text.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    /// <summary>True while the text is not what the source has.</summary>
    public static bool IsPending(TextBox text) =>
        text is UiNumericField number ? number.IsTyping : text.GetBindingExpression(TextBox.TextProperty) is not { } binding || binding.IsDirty;

    /// <summary>Puts the text back to what the source has. False when it was that already.</summary>
    public static bool Revert(UIElement inside)
    {
        if (!inside.IsKeyboardFocusWithin || Keyboard.FocusedElement is not TextBox text) return false;
        if (text is UiNumericField number)
        {
            if (!number.IsTyping) return false;
            number.Revert();
        }
        else if (text.GetBindingExpression(TextBox.TextProperty) is { IsDirty: true } binding) binding.UpdateTarget();
        else return false;
        text.SelectAll();
        return true;
    }
}
