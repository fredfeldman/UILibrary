using System.Windows;
using System.Windows.Automation;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Field metadata. The Ui*Field controls expose these as ordinary properties; they can also be attached to a
/// plain TextBox, ComboBox, DatePicker or PasswordBox, e.g. <c>ui:Field.Label="Name"</c>.
/// </summary>
public static class Field
{
    public static readonly DependencyProperty LabelProperty = Register<string?>("Label", null, OnLabelChanged);
    public static readonly DependencyProperty PlaceholderProperty = Register<string?>("Placeholder", null);
    public static readonly DependencyProperty HelperTextProperty = Register<string?>("HelperText", null);
    /// <summary>Error shown under the field. Takes priority over WPF binding validation errors.</summary>
    public static readonly DependencyProperty ErrorTextProperty = Register<string?>("ErrorText", null);
    /// <summary>Marks the label as required. This is visual only; validate through the binding.</summary>
    public static readonly DependencyProperty IsRequiredProperty = Register("IsRequired", false);
    public static readonly DependencyProperty PrefixProperty = Register<string?>("Prefix", null);
    public static readonly DependencyProperty SuffixProperty = Register<string?>("Suffix", null);

    public static void SetLabel(DependencyObject d, string? value) => d.SetValue(LabelProperty, value);
    public static string? GetLabel(DependencyObject d) => (string?)d.GetValue(LabelProperty);
    public static void SetPlaceholder(DependencyObject d, string? value) => d.SetValue(PlaceholderProperty, value);
    public static string? GetPlaceholder(DependencyObject d) => (string?)d.GetValue(PlaceholderProperty);
    public static void SetHelperText(DependencyObject d, string? value) => d.SetValue(HelperTextProperty, value);
    public static string? GetHelperText(DependencyObject d) => (string?)d.GetValue(HelperTextProperty);
    public static void SetErrorText(DependencyObject d, string? value) => d.SetValue(ErrorTextProperty, value);
    public static string? GetErrorText(DependencyObject d) => (string?)d.GetValue(ErrorTextProperty);
    public static void SetIsRequired(DependencyObject d, bool value) => d.SetValue(IsRequiredProperty, value);
    public static bool GetIsRequired(DependencyObject d) => (bool)d.GetValue(IsRequiredProperty);
    public static void SetPrefix(DependencyObject d, string? value) => d.SetValue(PrefixProperty, value);
    public static string? GetPrefix(DependencyObject d) => (string?)d.GetValue(PrefixProperty);
    public static void SetSuffix(DependencyObject d, string? value) => d.SetValue(SuffixProperty, value);
    public static string? GetSuffix(DependencyObject d) => (string?)d.GetValue(SuffixProperty);

    private static DependencyProperty Register<T>(string name, T defaultValue, PropertyChangedCallback? changed = null) =>
        DependencyProperty.RegisterAttached(name, typeof(T), typeof(Field),
            new FrameworkPropertyMetadata(defaultValue, changed));

    // Screen readers announce the label unless the app chose another name.
    private static void OnLabelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var current = AutomationProperties.GetName(d);
        if (string.IsNullOrEmpty(current) || current == (string?)e.OldValue)
            d.SetCurrentValue(AutomationProperties.NameProperty, e.NewValue ?? "");
    }
}
