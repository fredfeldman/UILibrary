using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

/// <summary>Date field with a themed calendar drop-down.</summary>
public class UiDateField : DatePicker
{
    static UiDateField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDateField), new FrameworkPropertyMetadata(typeof(UiDateField)));

    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiDateField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiDateField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiDateField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiDateField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiDateField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiDateField));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
}
