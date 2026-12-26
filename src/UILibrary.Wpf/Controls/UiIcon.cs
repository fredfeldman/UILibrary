using System.Windows;

namespace UILibrary.Wpf.Controls;

/// <summary>Attaches an icon-font glyph to a button, toggle button or field.</summary>
public static class UiIcon
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.RegisterAttached(
        "Glyph", typeof(string), typeof(UiIcon), new FrameworkPropertyMetadata(null));

    public static void SetGlyph(DependencyObject element, string? value) => element.SetValue(GlyphProperty, value);
    public static string? GetGlyph(DependencyObject element) => (string?)element.GetValue(GlyphProperty);
}

/// <summary>Glyphs available in both Segoe Fluent Icons (Windows 11) and Segoe MDL2 Assets (Windows 10).</summary>
public static class Glyphs
{
    public const string Add = "\uE710";
    public const string Calendar = "\uE787";
    public const string Check = "\uE73E";
    public const string ChevronDown = "\uE70D";
    public const string ChevronLeft = "\uE76B";
    public const string ChevronRight = "\uE76C";
    public const string ChevronUp = "\uE70E";
    public const string Clear = "\uE711";
    public const string Clock = "\uE823";
    public const string Columns = "\uE71D";
    public const string Contact = "\uE77B";
    public const string Delete = "\uE74D";
    public const string DockLeft = "\uE90C";
    public const string Edit = "\uE70F";
    public const string Error = "\uE783";
    public const string Export = "\uEDE1";
    public const string Filter = "\uE71C";
    public const string Grip = "\uE784";
    public const string Import = "\uE8B5";
    public const string Info = "\uE946";
    public const string List = "\uE8FD";
    public const string Lock = "\uE72E";
    public const string Mail = "\uE715";
    public const string Menu = "\uE700";
    public const string More = "\uE712";
    public const string OpenFolder = "\uE838";
    public const string Pause = "\uE769";
    public const string Pin = "\uE718";
    public const string Play = "\uE768";
    public const string Print = "\uE749";
    public const string Refresh = "\uE72C";
    public const string Restart = "\uE777";
    public const string Reveal = "\uE7B3";
    public const string Save = "\uE74E";
    public const string Search = "\uE721";
    public const string Back = "\uE72B";
    public const string Forward = "\uE72A";
    public const string Rotate = "\uE7AD";
    public const string Settings = "\uE713";
    public const string Step = "\uE893";
    public const string Stop = "\uE71A";
    public const string Warning = "\uE7BA";
    public const string WindowClose = "\uE8BB";
    public const string WindowMaximize = "\uE922";
    public const string WindowMinimize = "\uE921";
    public const string WindowRestore = "\uE923";
    public const string ZoomIn = "\uE8A3";
    public const string ZoomOut = "\uE71F";
}
