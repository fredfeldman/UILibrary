namespace UILibrary.Wpf.Docking;

/// <summary>A side of a <see cref="UiDockHost"/> that panes dock to, or its center.</summary>
public enum DockSide
{
    Left,
    Right,
    Top,
    Bottom,
    /// <summary>In the center, in place of the <c>Content</c> of the host. Several groups there are below each other. See <see cref="UiDockHost.CenterTakesPanes"/>.</summary>
    Center,
}

/// <summary>Where a <see cref="UiDockPane"/> is now.</summary>
public enum DockPaneState
{
    /// <summary>Not shown. The pane keeps its place for when it opens again.</summary>
    Closed,
    /// <summary>At a side of the host, or in its center.</summary>
    Docked,
    /// <summary>At a side, with only its name on the edge. The pane slides over the center when it is asked for.</summary>
    Collapsed,
    /// <summary>In a window of its own.</summary>
    Floating,
}
