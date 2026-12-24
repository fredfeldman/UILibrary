using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

/// <summary>Raised surface with an optional header.</summary>
public class UiCard : HeaderedContentControl
{
    static UiCard()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiCard), new FrameworkPropertyMetadata(typeof(UiCard)));
        FocusableProperty.OverrideMetadata(typeof(UiCard), new FrameworkPropertyMetadata(false));
    }
}
