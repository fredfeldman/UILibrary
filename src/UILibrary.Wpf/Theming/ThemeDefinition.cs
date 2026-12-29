namespace UILibrary.Wpf.Theming;

/// <summary>Describes a theme: a palette dictionary, and the control styles that consume it.</summary>
/// <param name="Name">Unique name, e.g. "ModernDark".</param>
/// <param name="Palette">Pack URI of a dictionary defining every <c>Ui.*</c> palette key.</param>
/// <param name="ControlStyles">Pack URI of the control styles. Null uses the library's shared styles.</param>
public sealed record ThemeDefinition(string Name, Uri Palette, Uri? ControlStyles = null)
{
    public override string ToString() => Name;
}
