using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>Base of the fields with a drop-down that is not a plain list. F4 and Alt+Down open it, Escape closes it.</summary>
[TemplatePart(Name = "PART_Popup", Type = typeof(Popup))]
public abstract class UiDropDownField : Control
{
    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiDropDownField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiDropDownField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiDropDownField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiDropDownField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiDropDownField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiDropDownField));
    public static readonly DependencyProperty IsDropDownOpenProperty = DependencyProperty.Register(
        nameof(IsDropDownOpen), typeof(bool), typeof(UiDropDownField),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public bool IsDropDownOpen { get => (bool)GetValue(IsDropDownOpenProperty); set => SetValue(IsDropDownOpenProperty, value); }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Popup") is Popup popup)
            popup.Opened += (_, _) => OnOpened(popup);
    }

    /// <summary>Puts the focus into the drop-down.</summary>
    private protected virtual void OnOpened(Popup popup) => (popup.Child as FrameworkElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled) return;
        if (e.Key == Key.F4 || e.Key == Key.System && e.SystemKey is Key.Down or Key.Up) Open(!IsDropDownOpen);
        else if (e.Key == Key.Escape && IsDropDownOpen) Open(false);
        else return;
        e.Handled = true;
    }

    /// <summary>Puts the focus where it belongs while the drop-down is closed.</summary>
    private protected virtual void FocusEditor() => Focus();

    private protected void Open(bool open)
    {
        SetCurrentValue(IsDropDownOpenProperty, open);
        if (!open) FocusEditor();
    }
}
