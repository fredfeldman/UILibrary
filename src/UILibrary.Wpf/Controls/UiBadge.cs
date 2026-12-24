using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Controls;

public enum Tone { Neutral, Accent, Success, Warning, Danger }

/// <summary>Small status label.</summary>
public class UiBadge : ContentControl
{
    static UiBadge()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiBadge), new FrameworkPropertyMetadata(typeof(UiBadge)));
        FocusableProperty.OverrideMetadata(typeof(UiBadge), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty ToneProperty = DependencyProperty.Register(
        nameof(Tone), typeof(Tone), typeof(UiBadge), new PropertyMetadata(Tone.Neutral));

    public Tone Tone { get => (Tone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
}
