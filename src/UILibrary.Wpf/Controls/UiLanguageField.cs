using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

/// <summary>A language in a list.</summary>
/// <param name="Name">Such as <c>de</c>, or null for the one that Windows shows.</param>
/// <param name="Title">The name in its own language, so that everybody finds theirs.</param>
public sealed record LanguageChoice(string? Name, string Title)
{
    public override string ToString() => Title;

    internal static LanguageChoice For(CultureInfo culture) => new(culture.Name, TitleOf(culture));
    internal static string TitleOf(CultureInfo culture) => culture.NativeName is { Length: > 0 } name ? char.ToUpper(name[0], culture) + name[1..] : culture.Name;
}

/// <summary>
/// Lets the user choose the language of the app from those that have a file in <see cref="Folder"/>. The choice goes to <see cref="UiTexts.ChosenLanguage"/>, and <see cref="UiTexts.Load"/> takes it at the
/// next start of the app. The field tells so below.
/// </summary>
public class UiLanguageField : UiComboField
{
    private bool _isFilling;

    public static readonly DependencyProperty FolderProperty = DependencyProperty.Register(nameof(Folder), typeof(string), typeof(UiLanguageField),
        new PropertyMetadata("Texts", (d, _) => ((UiLanguageField)d).Reload()));
    private static readonly DependencyPropertyKey NeedsRestartKey = DependencyProperty.RegisterReadOnly(nameof(NeedsRestart), typeof(bool), typeof(UiLanguageField), new PropertyMetadata(false));
    public static readonly DependencyProperty NeedsRestartProperty = NeedsRestartKey.DependencyProperty;

    static UiLanguageField() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiLanguageField), new FrameworkPropertyMetadata(typeof(UiLanguageField)));

    public UiLanguageField()
    {
        SetCurrentValue(LabelProperty, UiTexts.Get("Language"));
        Reload();
    }

    /// <summary>The folder with the files, as for <see cref="UiTexts.Load"/>.</summary>
    public string Folder { get => (string)GetValue(FolderProperty); set => SetValue(FolderProperty, value); }
    /// <summary>True when the app shows another language than it will after its next start.</summary>
    public bool NeedsRestart => (bool)GetValue(NeedsRestartProperty);

    /// <summary>After the user chose a language and it was stored. The app can offer to start again.</summary>
    public event EventHandler? LanguageChosen;

    /// <summary>Looks for the files again.</summary>
    public void Reload()
    {
        _isFilling = true;
        try
        {
            var folder = Folder ?? "";
            Items.Clear();
            var windows = UiTexts.CultureOf(UiTexts.LanguageFor(folder, null))!;
            Items.Add(new LanguageChoice(null, UiTexts.Format("As in Windows ({0})", LanguageChoice.TitleOf(windows))));
            foreach (var language in UiTexts.FindLanguages(folder)) Items.Add(LanguageChoice.For(language));
            // A choice whose file is gone falls back in the same way as the texts do.
            var chosen = UiTexts.ChosenLanguage is { } name ? UiTexts.LanguageFor(folder, name) : null;
            SetCurrentValue(SelectedItemProperty, Items.OfType<LanguageChoice>().First(c => c.Name == chosen));
        }
        finally { _isFilling = false; }
        ShowState();
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (_isFilling || SelectedItem is not LanguageChoice choice) return;
        try { UiTexts.ChosenLanguage = choice.Name; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SetCurrentValue(ErrorTextProperty, error.Message);
            return;
        }
        SetCurrentValue(ErrorTextProperty, null);
        ShowState();
        LanguageChosen?.Invoke(this, EventArgs.Empty);
    }

    private void ShowState()
    {
        var needsRestart = UiTexts.LanguageFor(Folder ?? "", UiTexts.ChosenLanguage) != UiTexts.Language;
        if (needsRestart == NeedsRestart) return;
        SetValue(NeedsRestartKey, needsRestart);
        if (needsRestart) SetCurrentValue(HelperTextProperty, UiTexts.Get("Shown after the next start of the program"));
        else InvalidateProperty(HelperTextProperty);
    }
}
