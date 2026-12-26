using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

public sealed class IoChannelEventArgs(IoChannel channel) : EventArgs
{
    public IoChannel Channel { get; } = channel;
}

/// <param name="value">What the operator wants the channel to be held at. Null gives it back to the program.</param>
public sealed class IoForceEventArgs(IoChannel channel, double? value) : EventArgs
{
    public IoChannel Channel { get; } = channel;
    public double? Value { get; } = value;
}

/// <summary>
/// The inputs and outputs of a controller or module, with a lamp or a value for each, its fault, and whether it is forced. For commissioning and for finding faults.
/// </summary>
public class UiIoModule : Control
{
    private static readonly DependencyPropertyKey GroupsKey = DependencyProperty.RegisterReadOnly(nameof(Groups), typeof(IReadOnlyList<IoChannelGroup>), typeof(UiIoModule), new PropertyMetadata(Array.Empty<IoChannelGroup>()));
    private static readonly DependencyPropertyKey SummaryKey = DependencyProperty.RegisterReadOnly(nameof(Summary), typeof(string), typeof(UiIoModule), new PropertyMetadata(""));
    private static readonly DependencyPropertyKey SummaryToneKey = DependencyProperty.RegisterReadOnly(nameof(SummaryTone), typeof(Tone), typeof(UiIoModule), new PropertyMetadata(Tone.Neutral));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(UiIoModule), new PropertyMetadata(null));
    public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(nameof(Detail), typeof(string), typeof(UiIoModule), new PropertyMetadata(null));
    public static readonly DependencyProperty IsOnlineProperty = DependencyProperty.Register(nameof(IsOnline), typeof(bool?), typeof(UiIoModule), new PropertyMetadata(null, (d, _) => ((UiIoModule)d).Update()));
    public static readonly DependencyProperty ChannelsProperty = DependencyProperty.Register(nameof(Channels), typeof(ObservableCollection<IoChannel>), typeof(UiIoModule),
        new PropertyMetadata(null, (d, e) => ((UiIoModule)d).OnChannelsReplaced((ObservableCollection<IoChannel>?)e.OldValue)));
    public static readonly DependencyProperty AllowForceProperty = DependencyProperty.Register(nameof(AllowForce), typeof(bool), typeof(UiIoModule), new PropertyMetadata(false));
    public static readonly DependencyProperty GroupWidthProperty = DependencyProperty.Register(nameof(GroupWidth), typeof(double), typeof(UiIoModule), new PropertyMetadata(280.0), v => (double)v is >= 100 and < 10000);
    public static readonly DependencyProperty GroupsProperty = GroupsKey.DependencyProperty;
    public static readonly DependencyProperty SummaryProperty = SummaryKey.DependencyProperty;
    public static readonly DependencyProperty SummaryToneProperty = SummaryToneKey.DependencyProperty;

    private readonly HashSet<IoChannel> _watched = [];

    static UiIoModule()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiIoModule), new FrameworkPropertyMetadata(typeof(UiIoModule)));
        FocusableProperty.OverrideMetadata(typeof(UiIoModule), new FrameworkPropertyMetadata(false));
    }

    public UiIoModule()
    {
        Channels = [];
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is ButtonBase { DataContext: IoChannel channel }) ChannelActivated?.Invoke(this, new(channel));
        }));
        ContextMenuOpening += OnMenuOpening;
    }

    /// <summary>The tag of the module, such as "-A1".</summary>
    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    /// <summary>More about it, such as its type or address.</summary>
    public string? Detail { get => (string?)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }
    /// <summary>Whether the module answers. Null, the default, shows nothing about it.</summary>
    public bool? IsOnline { get => (bool?)GetValue(IsOnlineProperty); set => SetValue(IsOnlineProperty, value); }
    public ObservableCollection<IoChannel> Channels { get => (ObservableCollection<IoChannel>)GetValue(ChannelsProperty); set => SetValue(ChannelsProperty, value); }
    /// <summary>
    /// Lets the user ask for a channel to be forced, in its right-click menu. Off by default. It acts on real equipment, past the program and its interlocks: ask the user first in <see cref="ForceRequested"/>.
    /// </summary>
    public bool AllowForce { get => (bool)GetValue(AllowForceProperty); set => SetValue(AllowForceProperty, value); }
    /// <summary>Of the list for each kind of channel. As many stand side by side as there is room for.</summary>
    public double GroupWidth { get => (double)GetValue(GroupWidthProperty); set => SetValue(GroupWidthProperty, value); }
    /// <summary>The channels by their kind.</summary>
    public IReadOnlyList<IoChannelGroup> Groups => (IReadOnlyList<IoChannelGroup>)GetValue(GroupsProperty);
    /// <summary>One line, such as "Online, 1 fault, 2 forced".</summary>
    public string Summary => (string)GetValue(SummaryProperty);
    public Tone SummaryTone => (Tone)GetValue(SummaryToneProperty);

    /// <summary>After a click on a channel, or Enter. The app can show its wire on the drawing.</summary>
    public event EventHandler<IoChannelEventArgs>? ChannelActivated;
    /// <summary>The user wants to force a channel or give it back. The module changes nothing itself: write it to the controller, and set <see cref="IoChannel.IsForced"/> from what it reports.</summary>
    public event EventHandler<IoForceEventArgs>? ForceRequested;

    private void OnMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (!AllowForce || e.OriginalSource is not FrameworkElement { DataContext: IoChannel channel } source) return;
        var menu = MenuFor(channel);
        (menu.PlacementTarget, menu.Placement) = (source, e.CursorLeft < 0 ? PlacementMode.Bottom : PlacementMode.MousePoint); // -1 is from the keyboard
        menu.IsOpen = true;
        e.Handled = true;
    }

    internal ContextMenu MenuFor(IoChannel channel)
    {
        var menu = new ContextMenu();
        if (channel.IsDigital)
        {
            Add(UiTexts.Get("Force on"), 1);
            Add(UiTexts.Get("Force off"), 0);
        }
        else if (channel.HasSignal) Add(UiTexts.Fill($"Hold at {channel.ValueText}"), channel.Value);
        if (channel.IsForced) Add(UiTexts.Get("End forcing"), null);
        return menu;

        void Add(string header, double? value)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => ForceRequested?.Invoke(this, new(channel, value));
            menu.Items.Add(item);
        }
    }

    private void OnChannelsReplaced(ObservableCollection<IoChannel>? old)
    {
        if (old is not null) CollectionChangedEventManager.RemoveHandler(old, OnChannelsChanged);
        if (Channels is not null) CollectionChangedEventManager.AddHandler(Channels, OnChannelsChanged);
        OnChannelsChanged(null, null);
    }

    // Weak, because an app keeps its channels longer than its pages.
    private void OnChannelsChanged(object? sender, NotifyCollectionChangedEventArgs? e)
    {
        foreach (var gone in _watched.Except(Channels ?? []).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnChannelChanged, "");
        }
        foreach (var channel in Channels ?? [])
            if (_watched.Add(channel)) PropertyChangedEventManager.AddHandler(channel, OnChannelChanged, "");
        SetValue(GroupsKey, (Channels ?? []).GroupBy(c => c.Kind).OrderBy(g => g.Key).Select(g => new IoChannelGroup(g.Key, [.. g])).ToArray());
        Update();
    }

    private void OnChannelChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        int faults = _watched.Count(c => c.HasFault), forced = _watched.Count(c => c.IsForced);
        var parts = new List<string>();
        if (IsOnline is { } online) parts.Add(online ? UiTexts.Get("Online") : UiTexts.Get("Offline"));
        if (faults > 0) parts.Add(faults == 1 ? UiTexts.Get("1 fault") : UiTexts.Fill($"{faults} faults"));
        if (forced > 0) parts.Add(UiTexts.Fill($"{forced} forced"));
        SetValue(SummaryKey, string.Join(", ", parts));
        SetValue(SummaryToneKey, IsOnline == false || faults > 0 ? Tone.Danger : forced > 0 ? Tone.Warning : IsOnline == true ? Tone.Success : Tone.Neutral);
    }
}
