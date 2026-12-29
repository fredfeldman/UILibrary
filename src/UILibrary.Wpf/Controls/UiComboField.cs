using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

/// <summary>Drop-down field. Everything ComboBox supports works here too, including IsEditable.</summary>
public class UiComboField : ComboBox
{
    static UiComboField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiComboField), new FrameworkPropertyMetadata(typeof(UiComboField)));

    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiComboField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiComboField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiComboField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiComboField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiComboField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiComboField));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        ItemNames.Follow(this, element, item);
    }
}
