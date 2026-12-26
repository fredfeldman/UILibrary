using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Instruments;

public sealed class InterlockEventArgs(InterlockItem item) : EventArgs
{
    public InterlockItem Item { get; } = item;
}

/// <summary>
/// Shows why a machine does not start: every condition it needs, with those that are missing, and the one that stopped it. For display only: the interlocks themselves belong in the controller.
/// </summary>
public class UiInterlockList : Control
{
    /// <summary>Forgets what stopped the machine.</summary>
    public static readonly RoutedCommand ClearFirstCommand = new(nameof(ClearFirstCommand), typeof(UiInterlockList));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(UiInterlockList), new PropertyMetadata(UiTexts.Get("Conditions")));
    public static readonly DependencyProperty InterlocksProperty = DependencyProperty.Register(nameof(Interlocks), typeof(Interlocks), typeof(UiInterlockList),
        new PropertyMetadata(null, (_, _) => CommandManager.InvalidateRequerySuggested()));
    public static readonly DependencyProperty OnlyOpenProperty = DependencyProperty.Register(nameof(OnlyOpen), typeof(bool), typeof(UiInterlockList), new PropertyMetadata(false));

    static UiInterlockList()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiInterlockList), new FrameworkPropertyMetadata(typeof(UiInterlockList)));
        FocusableProperty.OverrideMetadata(typeof(UiInterlockList), new FrameworkPropertyMetadata(false));
    }

    public UiInterlockList()
    {
        Interlocks = [];
        CommandBindings.Add(new CommandBinding(ClearFirstCommand, (_, _) => Interlocks?.ClearFirst(), (_, e) => e.CanExecute = Interlocks?.HasFirst == true));
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is ButtonBase { DataContext: InterlockItem item, Command: null }) ItemActivated?.Invoke(this, new(item));
        }));
    }

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public Interlocks Interlocks { get => (Interlocks)GetValue(InterlocksProperty); set => SetValue(InterlocksProperty, value); }
    /// <summary>Leaves out the conditions that are met or bypassed.</summary>
    public bool OnlyOpen { get => (bool)GetValue(OnlyOpenProperty); set => SetValue(OnlyOpenProperty, value); }

    /// <summary>After a click on a condition, or Enter. The app can show the device on its drawing.</summary>
    public event EventHandler<InterlockEventArgs>? ItemActivated;
}
