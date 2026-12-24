using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace UILibrary.Wpf.Controls;

/// <summary>Text field with a label, messages, and an optional clear button and character counter.</summary>
[TemplatePart(Name = "PART_Clear", Type = typeof(ButtonBase))]
public class UiTextField : TextBox
{
    static UiTextField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTextField), new FrameworkPropertyMetadata(typeof(UiTextField)));

    public static readonly DependencyProperty LabelProperty = Field.LabelProperty.AddOwner(typeof(UiTextField));
    public static readonly DependencyProperty PlaceholderProperty = Field.PlaceholderProperty.AddOwner(typeof(UiTextField));
    public static readonly DependencyProperty HelperTextProperty = Field.HelperTextProperty.AddOwner(typeof(UiTextField));
    public static readonly DependencyProperty ErrorTextProperty = Field.ErrorTextProperty.AddOwner(typeof(UiTextField));
    public static readonly DependencyProperty IsRequiredProperty = Field.IsRequiredProperty.AddOwner(typeof(UiTextField));
    public static readonly DependencyProperty IconProperty = UiIcon.GlyphProperty.AddOwner(typeof(UiTextField));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? HelperText { get => (string?)GetValue(HelperTextProperty); set => SetValue(HelperTextProperty, value); }
    public string? ErrorText { get => (string?)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }
    public bool IsRequired { get => (bool)GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public static readonly DependencyProperty PrefixProperty = Field.PrefixProperty.AddOwner(typeof(UiTextField));
    public static readonly DependencyProperty SuffixProperty = Field.SuffixProperty.AddOwner(typeof(UiTextField));

    public string? Prefix { get => (string?)GetValue(PrefixProperty); set => SetValue(PrefixProperty, value); }
    public string? Suffix { get => (string?)GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }

    public static readonly DependencyProperty ShowClearButtonProperty = DependencyProperty.Register(
        nameof(ShowClearButton), typeof(bool), typeof(UiTextField), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowCharacterCountProperty = DependencyProperty.Register(
        nameof(ShowCharacterCount), typeof(bool), typeof(UiTextField),
        new PropertyMetadata(false, (d, _) => ((UiTextField)d).UpdateCount()));
    private static readonly DependencyPropertyKey CharacterCountTextKey = DependencyProperty.RegisterReadOnly(
        nameof(CharacterCountText), typeof(string), typeof(UiTextField), new PropertyMetadata(null));
    public static readonly DependencyProperty CharacterCountTextProperty = CharacterCountTextKey.DependencyProperty;

    public bool ShowClearButton { get => (bool)GetValue(ShowClearButtonProperty); set => SetValue(ShowClearButtonProperty, value); }
    /// <summary>Shows the length, and the limit when MaxLength is set.</summary>
    public bool ShowCharacterCount { get => (bool)GetValue(ShowCharacterCountProperty); set => SetValue(ShowCharacterCountProperty, value); }
    public string? CharacterCountText => (string?)GetValue(CharacterCountTextProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Clear") is ButtonBase clear)
            clear.Click += (_, _) => { SetCurrentValue(TextProperty, ""); Focus(); };
        UpdateCount();
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        UpdateCount();
    }

    /// <summary>Writes to the bound property at once, for a value that the user has chosen and not typed.</summary>
    private protected void UpdateSource()
    {
        if (GetBindingExpression(TextProperty) is { ParentBinding.UpdateSourceTrigger: not UpdateSourceTrigger.Explicit } binding) binding.UpdateSource();
    }

    private void UpdateCount() => SetValue(CharacterCountTextKey,
        !ShowCharacterCount ? null : MaxLength > 0 ? $"{Text.Length} / {MaxLength}" : $"{Text.Length}");
}
