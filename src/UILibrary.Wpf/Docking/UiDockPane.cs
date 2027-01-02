using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Docking;

/// <summary>A pane of a <see cref="UiDockHost"/>: a list, a form or any other content with a title, which the user can move. An icon comes from <c>ui:UiIcon.Glyph</c>.</summary>
public class UiDockPane : ContentControl
{
    static UiDockPane()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDockPane), new FrameworkPropertyMetadata(typeof(UiDockPane)));
        FocusableProperty.OverrideMetadata(typeof(UiDockPane), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(UiDockPane), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(UiDockPane), new PropertyMetadata(""));
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(UiDockPane),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiDockPane)d).Host?.OnIsOpenChanged((UiDockPane)d)));
    public static readonly DependencyProperty CanCloseProperty = DependencyProperty.Register(nameof(CanClose), typeof(bool), typeof(UiDockPane), new PropertyMetadata(true, OnAllowedChanged));
    public static readonly DependencyProperty CanFloatProperty = DependencyProperty.Register(nameof(CanFloat), typeof(bool), typeof(UiDockPane), new PropertyMetadata(true, OnAllowedChanged));
    public static readonly DependencyProperty CanCollapseProperty = DependencyProperty.Register(nameof(CanCollapse), typeof(bool), typeof(UiDockPane), new PropertyMetadata(true, OnAllowedChanged));
    public static readonly DependencyProperty IsModifiedProperty = DependencyProperty.Register(nameof(IsModified), typeof(bool), typeof(UiDockPane), new PropertyMetadata(false));
    private static readonly DependencyPropertyKey StateKey = DependencyProperty.RegisterReadOnly(nameof(State), typeof(DockPaneState), typeof(UiDockPane), new PropertyMetadata(DockPaneState.Closed));
    public static readonly DependencyProperty StateProperty = StateKey.DependencyProperty;

    /// <summary>Comes before the user closes the pane by its button, its menu or its window. Set Cancel to keep it. Setting <see cref="IsOpen"/> does not ask.</summary>
    public event EventHandler<CancelEventArgs>? Closing;

    /// <summary>The name that a saved layout has for this pane. It must stay the same in later versions of the app. Without one, <c>x:Name</c> counts.</summary>
    public string? PaneId { get; set; }
    /// <summary>The text on the tab, on the edge and in menus.</summary>
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    /// <summary>The side the pane starts at, or the center, when no layout says otherwise.</summary>
    public DockSide DefaultSide { get; set; }
    /// <summary>The width at the left or right side, or the height at the top or bottom, that the pane starts with. NaN takes 260 or 180.</summary>
    public double DefaultSize { get; set; } = double.NaN;
    /// <summary>The id of another pane that this one starts together with, as a tab.</summary>
    public string? TabWith { get; set; }
    /// <summary>Whether the pane starts at the edge, with only its name.</summary>
    public bool StartsCollapsed { get; set; }

    /// <summary>Whether the pane is shown anywhere. Bind a menu item to it, so that the user can open a closed pane again.</summary>
    public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    /// <summary>Whether the user may close the pane. Code always can.</summary>
    public bool CanClose { get => (bool)GetValue(CanCloseProperty); set => SetValue(CanCloseProperty, value); }
    /// <summary>Whether the user may give the pane a window of its own. Code always can.</summary>
    public bool CanFloat { get => (bool)GetValue(CanFloatProperty); set => SetValue(CanFloatProperty, value); }
    /// <summary>Whether the user may collapse the pane to the edge. Code always can.</summary>
    public bool CanCollapse { get => (bool)GetValue(CanCollapseProperty); set => SetValue(CanCollapseProperty, value); }
    /// <summary>Marks unsaved changes with a dot on the tab.</summary>
    public bool IsModified { get => (bool)GetValue(IsModifiedProperty); set => SetValue(IsModifiedProperty, value); }
    /// <summary>Where the pane is now.</summary>
    public DockPaneState State { get => (DockPaneState)GetValue(StateProperty); internal set => SetValue(StateKey, value); }

    internal UiDockHost? Host { get; set; }
    internal string Id => !string.IsNullOrEmpty(PaneId) ? PaneId : Name;
    /// <summary>What <see cref="IsOpen"/> was before any layout changed it.</summary>
    internal bool StartsOpen { get; set; }
    /// <summary>The place of the last window of its own.</summary>
    internal Rect? LastFloat { get; set; }
    internal WeakReference<System.Windows.IInputElement>? LastFocus { get; set; }

    /// <summary>Asks the app. False when the pane has to stay.</summary>
    internal bool AllowsClose()
    {
        var e = new CancelEventArgs();
        Closing?.Invoke(this, e);
        return !e.Cancel;
    }

    private static void OnAllowedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((UiDockPane)d).Host?.UpdateButtons();
}
