using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// Password field with a reveal toggle. <see cref="Password"/> is bindable, which keeps the password in
/// memory as a plain string; use a PasswordBox and SecurePassword where that matters.
/// </summary>
[TemplatePart(Name = "PART_Password", Type = typeof(PasswordBox))]
[TemplatePart(Name = "PART_Plain", Type = typeof(TextBox))]
public class UiPasswordField : Control
{
    private PasswordBox? _password;
    private TextBox? _plain;

    static UiPasswordField()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPasswordField), new FrameworkPropertyMetadata(typeof(UiPasswordField)));
        // The inner editor is the tab stop.
        IsTabStopProperty.OverrideMetadata(typeof(UiPasswordField), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiPasswordField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiPasswordField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiPasswordField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiPasswordField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiPasswordField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiPasswordField));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public static readonly DependencyProperty PasswordProperty = DependencyProperty.Register(
        nameof(Password), typeof(string), typeof(UiPasswordField),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((UiPasswordField)d).PushPassword(), (_, value) => value ?? "")
        { DefaultUpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
    public static readonly DependencyProperty MaxLengthProperty =
        TextBox.MaxLengthProperty.AddOwner(typeof(UiPasswordField));
    public static readonly DependencyProperty IsRevealedProperty = DependencyProperty.Register(
        nameof(IsRevealed), typeof(bool), typeof(UiPasswordField),
        new PropertyMetadata(false, (d, _) => ((UiPasswordField)d).OnRevealedChanged()));

    public string Password { get => (string)GetValue(PasswordProperty); set => SetValue(PasswordProperty, value); }
    public int MaxLength { get => (int)GetValue(MaxLengthProperty); set => SetValue(MaxLengthProperty, value); }
    public bool IsRevealed { get => (bool)GetValue(IsRevealedProperty); set => SetValue(IsRevealedProperty, value); }

    private Control? Editor => IsRevealed ? _plain : _password;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_password is not null) _password.PasswordChanged -= OnInnerPasswordChanged;
        _password = GetTemplateChild("PART_Password") as PasswordBox;
        _plain = GetTemplateChild("PART_Plain") as TextBox;
        PushPassword();
        if (_password is not null) _password.PasswordChanged += OnInnerPasswordChanged;
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (ReferenceEquals(e.NewFocus, this)) Editor?.Focus();
    }

    private void OnInnerPasswordChanged(object sender, RoutedEventArgs e) =>
        SetCurrentValue(PasswordProperty, _password!.Password);

    private void PushPassword()
    {
        // Assigning an equal value would still move the caret to the start.
        if (_password is not null && _password.Password != Password) _password.Password = Password;
    }

    private void OnRevealedChanged()
    {
        if (!IsKeyboardFocusWithin) return;
        UpdateLayout();
        Editor?.Focus();
        if (IsRevealed && _plain is not null) _plain.CaretIndex = _plain.Text.Length;
    }
}
