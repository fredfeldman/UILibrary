using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace UILibrary.Wpf.Controls;

/// <summary>Where the work is with a <see cref="UiStep"/>.</summary>
public enum UiStepState { Upcoming, Current, Done }

/// <summary>Shows how far some work is: the steps done, the one under way and those to come.</summary>
public class UiSteps : ItemsControl
{
    static UiSteps()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiSteps), new FrameworkPropertyMetadata(typeof(UiSteps)));
        FocusableProperty.OverrideMetadata(typeof(UiSteps), new FrameworkPropertyMetadata(false));
    }

    public UiSteps() => ItemContainerGenerator.StatusChanged += (_, _) =>
    {
        if (ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated) Update();
    };

    public static readonly DependencyProperty CurrentIndexProperty = DependencyProperty.Register(
        nameof(CurrentIndex), typeof(int), typeof(UiSteps),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiSteps)d).Update()));
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(
        nameof(Orientation), typeof(Orientation), typeof(UiSteps), new PropertyMetadata(Orientation.Horizontal, (d, _) => ((UiSteps)d).Update()));
    public static readonly DependencyProperty CanGoBackProperty = DependencyProperty.Register(
        nameof(CanGoBack), typeof(bool), typeof(UiSteps), new PropertyMetadata(false, (d, _) => ((UiSteps)d).Update()));

    /// <summary>The step under way, from 0. The number of steps when all are done, and -1 before the first.</summary>
    public int CurrentIndex { get => (int)GetValue(CurrentIndexProperty); set => SetValue(CurrentIndexProperty, value); }
    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }
    /// <summary>Lets the user choose a step that is done, to go back to it.</summary>
    public bool CanGoBack { get => (bool)GetValue(CanGoBackProperty); set => SetValue(CanGoBackProperty, value); }

    /// <summary>Raised when the user chooses a step to go back to. Set Handled to stay, or to move in your own way.</summary>
    public event EventHandler<UiStepClickEventArgs>? StepClick;

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiStep;
    protected override DependencyObject GetContainerForItemOverride() => new UiStep();

    protected override void OnItemsChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        Update();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    internal void Choose(UiStep step)
    {
        var index = ItemContainerGenerator.IndexFromContainer(step);
        if (index < 0) return;
        var e = new UiStepClickEventArgs(index);
        StepClick?.Invoke(this, e);
        if (!e.Handled) SetCurrentValue(CurrentIndexProperty, index);
    }

    private void Update()
    {
        for (var i = 0; i < Items.Count; i++)
            (ItemContainerGenerator.ContainerFromIndex(i) as UiStep ?? Items[i] as UiStep)?.Update(this, i, Items.Count);
    }

    private sealed class Peer(UiSteps owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiSteps);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
    }
}

/// <summary>The step that the user chose in <see cref="UiSteps"/>.</summary>
public sealed class UiStepClickEventArgs(int index) : EventArgs
{
    public int Index { get; } = index;
    /// <summary>Set this to keep <see cref="UiSteps.CurrentIndex"/> as it is.</summary>
    public bool Handled { get; set; }
}

/// <summary>Step of <see cref="UiSteps"/>. Its content is the title.</summary>
public class UiStep : Button
{
    private UiSteps? _owner;

    static UiStep()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiStep), new FrameworkPropertyMetadata(typeof(UiStep)));
        FocusableProperty.OverrideMetadata(typeof(UiStep), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(UiStep), new PropertyMetadata(null));
    public static readonly DependencyProperty HasErrorProperty = DependencyProperty.Register(
        nameof(HasError), typeof(bool), typeof(UiStep), new PropertyMetadata(false));
    private static readonly DependencyPropertyKey StateKey = DependencyProperty.RegisterReadOnly(
        nameof(State), typeof(UiStepState), typeof(UiStep), new PropertyMetadata(UiStepState.Upcoming));
    public static readonly DependencyProperty StateProperty = StateKey.DependencyProperty;
    private static readonly DependencyPropertyKey NumberKey = DependencyProperty.RegisterReadOnly(
        nameof(Number), typeof(int), typeof(UiStep), new PropertyMetadata(1));
    public static readonly DependencyProperty NumberProperty = NumberKey.DependencyProperty;
    private static readonly DependencyPropertyKey OrientationKey = DependencyProperty.RegisterReadOnly(
        nameof(Orientation), typeof(Orientation), typeof(UiStep), new PropertyMetadata(Orientation.Horizontal));
    public static readonly DependencyProperty OrientationProperty = OrientationKey.DependencyProperty;
    private static readonly DependencyPropertyKey IsFirstKey = DependencyProperty.RegisterReadOnly(
        nameof(IsFirst), typeof(bool), typeof(UiStep), new PropertyMetadata(false));
    public static readonly DependencyProperty IsFirstProperty = IsFirstKey.DependencyProperty;
    private static readonly DependencyPropertyKey IsLastKey = DependencyProperty.RegisterReadOnly(
        nameof(IsLast), typeof(bool), typeof(UiStep), new PropertyMetadata(false));
    public static readonly DependencyProperty IsLastProperty = IsLastKey.DependencyProperty;
    private static readonly DependencyPropertyKey CanChooseKey = DependencyProperty.RegisterReadOnly(
        nameof(CanChoose), typeof(bool), typeof(UiStep), new PropertyMetadata(false, (d, e) => d.SetCurrentValue(FocusableProperty, e.NewValue)));
    public static readonly DependencyProperty CanChooseProperty = CanChooseKey.DependencyProperty;

    /// <summary>Smaller text under the title.</summary>
    public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    /// <summary>Marks a step in which something is wrong.</summary>
    public bool HasError { get => (bool)GetValue(HasErrorProperty); set => SetValue(HasErrorProperty, value); }
    public UiStepState State => (UiStepState)GetValue(StateProperty);
    /// <summary>From 1.</summary>
    public int Number => (int)GetValue(NumberProperty);
    public Orientation Orientation => (Orientation)GetValue(OrientationProperty);
    public bool IsFirst => (bool)GetValue(IsFirstProperty);
    public bool IsLast => (bool)GetValue(IsLastProperty);
    /// <summary>True when a click goes back to this step.</summary>
    public bool CanChoose => (bool)GetValue(CanChooseProperty);

    internal void Update(UiSteps owner, int index, int count)
    {
        _owner = owner;
        var current = owner.CurrentIndex;
        SetValue(StateKey, index < current ? UiStepState.Done : index == current ? UiStepState.Current : UiStepState.Upcoming);
        SetValue(NumberKey, index + 1);
        SetValue(OrientationKey, owner.Orientation);
        SetValue(IsFirstKey, index == 0);
        SetValue(IsLastKey, index == count - 1);
        SetValue(CanChooseKey, owner.CanGoBack && index < current);
        AutomationProperties.SetPositionInSet(this, index + 1);
        AutomationProperties.SetSizeOfSet(this, count);
    }

    protected override void OnClick()
    {
        if (!CanChoose) return;
        base.OnClick();
        _owner?.Choose(this);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(UiStep owner) : ButtonAutomationPeer(owner)
    {
        private UiStep Step => (UiStep)Owner;

        protected override string GetClassNameCore() => nameof(UiStep);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
        protected override string GetHelpTextCore() => base.GetHelpTextCore() is { Length: > 0 } text ? text : Step.Description ?? "";
        protected override string GetItemStatusCore() => Step.HasError ? UiTexts.Get("Has an error")
            : Step.State switch { UiStepState.Done => UiTexts.Get("Done"), UiStepState.Current => UiTexts.Get("Current step"), _ => UiTexts.Get("To do") };
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke && !Step.CanChoose ? null : base.GetPattern(pattern);
    }
}
