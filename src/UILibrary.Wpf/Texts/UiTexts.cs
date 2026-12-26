using System.Globalization;
using System.Windows.Markup;

namespace UILibrary.Wpf;

/// <summary>
/// The texts that the controls bring along, such as those on their buttons and in their tooltips. They are in English until the app gives others.
/// The English text is the key: <c>UiTexts.Use(new Dictionary&lt;string, string&gt; { ["Search"] = "Suchen" })</c>.
/// </summary>
/// <remarks>Do this before the first window opens, best in the constructor of the app. What is on the screen already stays as it is.</remarks>
public static partial class UiTexts
{
    private static volatile Func<string, string?>? _translate;

    /// <summary>Gives the text for an English one, or null when it has none. It can be called from any thread.</summary>
    public static Func<string, string?>? Translate { get => _translate; set => _translate = value; }

    /// <summary>Takes the texts from a table, with the English text as the key. One that is not in it stays English.</summary>
    public static void Use(IReadOnlyDictionary<string, string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _translate = text => texts.TryGetValue(text, out var other) ? other : null;
    }

    /// <summary>The text that the user sees for an English one.</summary>
    public static string Get(string text)
    {
        if (_translate?.Invoke(text) is { Length: > 0 } other) return other;
        if (RecordsMissing) Untranslated.TryAdd(text, true);
        return text;
    }

    /// <summary>The same for a text with its values in it: <c>UiTexts.Fill($"{at} of {count}")</c> has the key <c>{0} of {1}</c>.</summary>
    public static string Fill(FormattableString text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Format(text.Format, text.GetArguments());
    }

    /// <summary>The same for a text with places for values, such as <c>{0} of {1}</c>. Numbers are written the way of the current culture.</summary>
    public static string Format(string text, params object?[] values)
    {
        var other = Get(text);
        if (!ReferenceEquals(other, text))
        {
            // A mistake in a translation is no reason to stop the app.
            try { return string.Format(CultureInfo.CurrentCulture, other, values); }
            catch (FormatException) { }
        }
        return string.Format(CultureInfo.CurrentCulture, text, values);
    }
}

/// <summary>A built-in text in XAML: <c>{ui:Text Search}</c>, or <c>{ui:Text 'Next page'}</c>.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TextExtension(string text) : MarkupExtension
{
    [ConstructorArgument("text")]
    public string Text { get; set; } = text;

    public override object ProvideValue(IServiceProvider serviceProvider) => UiTexts.Get(Text);
}
