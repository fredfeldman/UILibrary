using System.Windows;
using System.Windows.Controls.Primitives;

namespace UILibrary.Wpf.Controls;

/// <summary>On/off switch. Content is the caption.</summary>
public class UiToggleSwitch : ToggleButton
{
    static UiToggleSwitch() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiToggleSwitch), new FrameworkPropertyMetadata(typeof(UiToggleSwitch)));
}
