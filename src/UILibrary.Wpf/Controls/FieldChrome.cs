using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// The shared look of every field: label, box, icon, prefix/suffix, placeholder, helper text and error.
/// Used inside control templates; set <see cref="Owner"/> to the templated control.
/// </summary>
[TemplatePart(Name = "PART_Box", Type = typeof(FrameworkElement))]
public class FieldChrome : ContentControl
{
    static FieldChrome()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(FieldChrome), new FrameworkPropertyMetadata(typeof(FieldChrome)));
        FocusableProperty.OverrideMetadata(typeof(FieldChrome), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty OwnerProperty = DependencyProperty.Register(
        nameof(Owner), typeof(Control), typeof(FieldChrome), new PropertyMetadata(null, OnOwnerChanged));
    public static readonly DependencyProperty IsEmptyProperty = DependencyProperty.Register(
        nameof(IsEmpty), typeof(bool), typeof(FieldChrome), new PropertyMetadata(false));
    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions), typeof(object), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty CounterProperty = DependencyProperty.Register(
        nameof(Counter), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));

    /// <summary>A mistake that the field itself found. An error from the app goes before it.</summary>
    public static readonly DependencyProperty OwnErrorProperty = Source(nameof(OwnError), typeof(string));

    // Copies of the owner's Field metadata, kept in sync by bindings made in code. A template binding such as
    // "Owner.(ui:Field.Label)" would only resolve in apps that map the same XML prefix.
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty PrefixProperty = DependencyProperty.Register(
        nameof(Prefix), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty SuffixProperty = DependencyProperty.Register(
        nameof(Suffix), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty IsRequiredProperty = DependencyProperty.Register(
        nameof(IsRequired), typeof(bool), typeof(FieldChrome), new PropertyMetadata(false));

    private static readonly DependencyPropertyKey BoxKey = DependencyProperty.RegisterReadOnly(
        nameof(Box), typeof(FrameworkElement), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty BoxProperty = BoxKey.DependencyProperty;
    private static readonly DependencyPropertyKey MessageKey = DependencyProperty.RegisterReadOnly(
        nameof(Message), typeof(string), typeof(FieldChrome), new PropertyMetadata(null));
    public static readonly DependencyProperty MessageProperty = MessageKey.DependencyProperty;
    private static readonly DependencyPropertyKey HasErrorKey = DependencyProperty.RegisterReadOnly(
        nameof(HasError), typeof(bool), typeof(FieldChrome), new PropertyMetadata(false));
    public static readonly DependencyProperty HasErrorProperty = HasErrorKey.DependencyProperty;

    private static readonly DependencyProperty HelperSourceProperty = Source("HelperSource", typeof(string));
    private static readonly DependencyProperty ErrorSourceProperty = Source("ErrorSource", typeof(string));
    private static readonly DependencyProperty ValidationSourceProperty = Source("ValidationSource", typeof(object));
    private static readonly DependencyProperty HasValidationSourceProperty = Source("HasValidationSource", typeof(bool));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Prefix { get => (string?)GetValue(PrefixProperty); set => SetValue(PrefixProperty, value); }
    public string? Suffix { get => (string?)GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public Control? Owner { get => (Control?)GetValue(OwnerProperty); set => SetValue(OwnerProperty, value); }
    /// <summary>True while the editor has no value, which shows the placeholder.</summary>
    public bool IsEmpty { get => (bool)GetValue(IsEmptyProperty); set => SetValue(IsEmptyProperty, value); }
    /// <summary>Buttons shown at the right edge of the box.</summary>
    public object? Actions { get => GetValue(ActionsProperty); set => SetValue(ActionsProperty, value); }
    public string? Counter { get => (string?)GetValue(CounterProperty); set => SetValue(CounterProperty, value); }
    public string? OwnError { get => (string?)GetValue(OwnErrorProperty); set => SetValue(OwnErrorProperty, value); }
    /// <summary>The bordered box, for popups to align to.</summary>
    public FrameworkElement? Box => (FrameworkElement?)GetValue(BoxProperty);
    /// <summary>The error if there is one, otherwise the helper text.</summary>
    public string? Message => (string?)GetValue(MessageProperty);
    public bool HasError => (bool)GetValue(HasErrorProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        SetValue(BoxKey, GetTemplateChild("PART_Box"));
    }

    private static DependencyProperty Source(string name, Type type) => DependencyProperty.Register(
        name, type, typeof(FieldChrome), new PropertyMetadata((d, _) => ((FieldChrome)d).UpdateMessage()));

    private static readonly (DependencyProperty Target, PropertyPath Source)[] OwnerBindings =
    [
        (LabelProperty, new PropertyPath(Field.LabelProperty)),
        (PlaceholderProperty, new PropertyPath(Field.PlaceholderProperty)),
        (IconProperty, new PropertyPath(UiIcon.GlyphProperty)),
        (PrefixProperty, new PropertyPath(Field.PrefixProperty)),
        (SuffixProperty, new PropertyPath(Field.SuffixProperty)),
        (IsRequiredProperty, new PropertyPath(Field.IsRequiredProperty)),
        (HelperSourceProperty, new PropertyPath(Field.HelperTextProperty)),
        (ErrorSourceProperty, new PropertyPath(Field.ErrorTextProperty)),
        (HasValidationSourceProperty, new PropertyPath(Validation.HasErrorProperty)),
        // "/" is the current item, so an empty error list is not a binding error.
        (ValidationSourceProperty, new PropertyPath("(0)/ErrorContent", Validation.ErrorsProperty)),
    ];

    private static void OnOwnerChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chrome = (FieldChrome)d;
        foreach (var (target, path) in OwnerBindings)
        {
            if (e.NewValue is null) BindingOperations.ClearBinding(chrome, target);
            else chrome.SetBinding(target, new Binding { Source = e.NewValue, Path = path, Mode = BindingMode.OneWay });
        }
    }

    private void UpdateMessage()
    {
        var error = (string?)GetValue(ErrorSourceProperty);
        var invalid = (bool)GetValue(HasValidationSourceProperty);
        if (string.IsNullOrEmpty(error) && invalid) error = GetValue(ValidationSourceProperty)?.ToString();
        if (string.IsNullOrEmpty(error)) error = OwnError;
        SetValue(HasErrorKey, invalid || !string.IsNullOrEmpty(error));
        SetValue(MessageKey, string.IsNullOrEmpty(error) ? (string?)GetValue(HelperSourceProperty) : error);
    }
}
