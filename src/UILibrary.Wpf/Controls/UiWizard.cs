using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace UILibrary.Wpf.Controls;

/// <summary>Leads the user through some pages, with Back, Next and Finish. Enter goes on, and Esc cancels.</summary>
[TemplatePart(Name = "PART_Steps", Type = typeof(UiSteps))]
[TemplatePart(Name = "PART_Back", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Next", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Cancel", Type = typeof(ButtonBase))]
public class UiWizard : ItemsControl
{
    private UiSteps? _steps;
    private ButtonBase? _back, _next, _cancel;
    private List<UiWizardPage> _stepPages = [];

    static UiWizard()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiWizard), new FrameworkPropertyMetadata(typeof(UiWizard)));
        FocusableProperty.OverrideMetadata(typeof(UiWizard), new FrameworkPropertyMetadata(false));
    }

    public UiWizard()
    {
        ItemContainerGenerator.StatusChanged += (_, _) =>
        {
            if (ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated) Update();
        };
        Loaded += (_, _) => Update();
    }

    public static readonly DependencyProperty CurrentIndexProperty = DependencyProperty.Register(
        nameof(CurrentIndex), typeof(int), typeof(UiWizard),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiWizard)d).Update()));
    private static readonly DependencyPropertyKey CurrentPageKey = DependencyProperty.RegisterReadOnly(
        nameof(CurrentPage), typeof(UiWizardPage), typeof(UiWizard), new PropertyMetadata(null));
    public static readonly DependencyProperty CurrentPageProperty = CurrentPageKey.DependencyProperty;
    public static readonly DependencyProperty ShowStepsProperty = DependencyProperty.Register(
        nameof(ShowSteps), typeof(bool), typeof(UiWizard), new PropertyMetadata(true));
    public static readonly DependencyProperty StepsOrientationProperty = DependencyProperty.Register(
        nameof(StepsOrientation), typeof(Orientation), typeof(UiWizard), new PropertyMetadata(Orientation.Horizontal));
    public static readonly DependencyProperty ShowCancelProperty = DependencyProperty.Register(
        nameof(ShowCancel), typeof(bool), typeof(UiWizard), new PropertyMetadata(true));
    public static readonly DependencyProperty BackTextProperty = Text(nameof(BackText), UiTexts.Get("Back"));
    public static readonly DependencyProperty NextTextProperty = Text(nameof(NextText), UiTexts.Get("Next"));
    public static readonly DependencyProperty FinishTextProperty = Text(nameof(FinishText), UiTexts.Get("Finish"));
    public static readonly DependencyProperty CancelTextProperty = Text(nameof(CancelText), UiTexts.Get("Cancel"));
    public static readonly DependencyProperty FinishCommandProperty = DependencyProperty.Register(
        nameof(FinishCommand), typeof(ICommand), typeof(UiWizard), new PropertyMetadata(null, (d, e) =>
        {
            var wizard = (UiWizard)d;
            if (e.OldValue is ICommand old) CanExecuteChangedEventManager.RemoveHandler(old, wizard.OnCanExecuteChanged);
            if (e.NewValue is ICommand now) CanExecuteChangedEventManager.AddHandler(now, wizard.OnCanExecuteChanged);
            wizard.UpdateButtons();
        }));
    public static readonly DependencyProperty CancelCommandProperty = DependencyProperty.Register(
        nameof(CancelCommand), typeof(ICommand), typeof(UiWizard), new PropertyMetadata(null));

    private static DependencyProperty Text(string name, string text) =>
        DependencyProperty.Register(name, typeof(string), typeof(UiWizard), new PropertyMetadata(text, (d, _) => ((UiWizard)d).UpdateButtons()));

    /// <summary>The page on show, from 0. Setting it goes there without a check, and without <see cref="Leaving"/>.</summary>
    public int CurrentIndex { get => (int)GetValue(CurrentIndexProperty); set => SetValue(CurrentIndexProperty, value); }
    public UiWizardPage? CurrentPage => (UiWizardPage?)GetValue(CurrentPageProperty);
    /// <summary>Shows the titles of the pages as steps. The user can choose an earlier one.</summary>
    public bool ShowSteps { get => (bool)GetValue(ShowStepsProperty); set => SetValue(ShowStepsProperty, value); }
    /// <summary>Horizontal puts the steps above the page, Vertical to the left of it.</summary>
    public Orientation StepsOrientation { get => (Orientation)GetValue(StepsOrientationProperty); set => SetValue(StepsOrientationProperty, value); }
    /// <summary>Has a Cancel button. Without it, Esc does nothing either.</summary>
    public bool ShowCancel { get => (bool)GetValue(ShowCancelProperty); set => SetValue(ShowCancelProperty, value); }
    public string BackText { get => (string)GetValue(BackTextProperty); set => SetValue(BackTextProperty, value); }
    public string NextText { get => (string)GetValue(NextTextProperty); set => SetValue(NextTextProperty, value); }
    /// <summary>Text of the Next button on the last page, such as "Create project".</summary>
    public string FinishText { get => (string)GetValue(FinishTextProperty); set => SetValue(FinishTextProperty, value); }
    public string CancelText { get => (string)GetValue(CancelTextProperty); set => SetValue(CancelTextProperty, value); }
    /// <summary>Runs after <see cref="Finished"/>. While it cannot run, the last page has no way on.</summary>
    public ICommand? FinishCommand { get => (ICommand?)GetValue(FinishCommandProperty); set => SetValue(FinishCommandProperty, value); }
    /// <summary>Runs after <see cref="Canceled"/>.</summary>
    public ICommand? CancelCommand { get => (ICommand?)GetValue(CancelCommandProperty); set => SetValue(CancelCommandProperty, value); }

    /// <summary>Raised before the user leaves a page, also to finish. Set Cancel to stay.</summary>
    public event EventHandler<UiWizardLeavingEventArgs>? Leaving;
    /// <summary>Raised when another page shows.</summary>
    public event EventHandler? PageChanged;
    /// <summary>Raised when the last page is done. The wizard stays as it is, so the app closes its window.</summary>
    public event EventHandler? Finished;
    /// <summary>Raised by the Cancel button and Esc. The wizard does nothing else.</summary>
    public event EventHandler? Canceled;

    /// <summary>Goes to the next page, or finishes on the last. False when the page may not be left.</summary>
    public bool Next()
    {
        if (CurrentPage is not { } page || !MayGoNext(page)) return false;
        FieldEdit.Commit(page);
        // What was typed may have taken the way on, or changed which page is next.
        if (!MayGoNext(page) || !IsRight(page)) return false;
        var pages = Included();
        var target = pages.ElementAtOrDefault(pages.IndexOf(page) + 1);
        if (!MayLeave(page, target, true)) return false;
        if (target is not null) Show(target);
        else
        {
            Finished?.Invoke(this, EventArgs.Empty);
            if (FinishCommand?.CanExecute(null) == true) FinishCommand.Execute(null);
        }
        return true;
    }

    /// <summary>Goes to the page before. False when there is none, or when the page may not be left.</summary>
    public bool Back()
    {
        var pages = Included();
        return CurrentPage is { } page && pages.IndexOf(page) is > 0 and var at && GoBack(page, pages[at - 1]);
    }

    /// <summary>Does what the Cancel button does.</summary>
    public void Cancel()
    {
        Canceled?.Invoke(this, EventArgs.Empty);
        if (CancelCommand?.CanExecute(null) == true) CancelCommand.Execute(null);
    }

    public override void OnApplyTemplate()
    {
        if (_steps is not null) _steps.StepClick -= OnStepClick;
        if (_back is not null) _back.Click -= OnBack;
        if (_next is not null) _next.Click -= OnNext;
        if (_cancel is not null) _cancel.Click -= OnCancel;
        base.OnApplyTemplate();
        _steps = GetTemplateChild("PART_Steps") as UiSteps;
        _back = GetTemplateChild("PART_Back") as ButtonBase;
        _next = GetTemplateChild("PART_Next") as ButtonBase;
        _cancel = GetTemplateChild("PART_Cancel") as ButtonBase;
        if (_steps is not null) _steps.StepClick += OnStepClick;
        if (_back is not null) _back.Click += OnBack;
        if (_next is not null) _next.Click += OnNext;
        if (_cancel is not null) _cancel.Click += OnCancel;
        _stepPages = [];
        Update();
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is UiWizardPage;
    protected override DependencyObject GetContainerForItemOverride() => new UiWizardPage();

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        Update();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key == Key.Enter)
        {
            Next();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && ShowCancel)
        {
            Cancel();
            e.Handled = true;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    internal void Update()
    {
        var pages = Pages();
        foreach (var page in pages) page.Wizard = this;
        // A page that is left out gives way to the one after it, or else to the one before.
        var index = Math.Clamp(CurrentIndex, 0, Math.Max(0, pages.Count - 1));
        var current = pages.Skip(index).FirstOrDefault(p => p.IsIncluded) ?? pages.Take(index).LastOrDefault(p => p.IsIncluded);
        // Before that, pages and bindings may still be on their way.
        if (IsLoaded && current is not null && pages.IndexOf(current) != CurrentIndex)
        {
            SetCurrentValue(CurrentIndexProperty, pages.IndexOf(current)); // comes back here
            if (pages.IndexOf(current) == CurrentIndex) return;
        }
        var old = CurrentPage;
        foreach (var page in pages) page.SetCurrent(page == current);
        SetValue(CurrentPageKey, current);
        UpdateSteps(current);
        UpdateButtons();
        if (old is not null && current is not null && old != current) PageChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void UpdateButtons()
    {
        if (_back is null && _next is null) return;
        var pages = Included();
        var at = CurrentPage is { } page ? pages.IndexOf(page) : -1;
        var last = at == pages.Count - 1;
        if (_back is not null) _back.IsEnabled = at > 0;
        if (_next is null) return;
        _next.Content = last ? FinishText : NextText;
        _next.IsEnabled = CurrentPage is { } now && MayGoNext(now);
    }

    private bool MayGoNext(UiWizardPage page) => page.CanGoNext && (FinishCommand is not { } finish || Included().LastOrDefault() != page || finish.CanExecute(null));

    private List<UiWizardPage> Pages() =>
        [.. Enumerable.Range(0, Items.Count).Select(i => Items[i] as UiWizardPage ?? ItemContainerGenerator.ContainerFromIndex(i) as UiWizardPage).OfType<UiWizardPage>()];

    private List<UiWizardPage> Included() => Pages().FindAll(p => p.IsIncluded);

    private void UpdateSteps(UiWizardPage? current)
    {
        if (_steps is null) return;
        var pages = Included();
        if (!pages.SequenceEqual(_stepPages))
        {
            _stepPages = pages;
            _steps.Items.Clear();
            foreach (var page in pages)
            {
                var step = new UiStep();
                step.SetBinding(ContentControl.ContentProperty, new Binding(nameof(UiWizardPage.StepTitle)) { Source = page });
                _steps.Items.Add(step);
            }
        }
        _steps.CurrentIndex = current is null ? -1 : pages.IndexOf(current);
    }

    private bool GoBack(UiWizardPage page, UiWizardPage target)
    {
        FieldEdit.Commit(page);
        if (!MayLeave(page, target, false)) return false;
        Show(target);
        return true;
    }

    private bool MayLeave(UiWizardPage page, UiWizardPage? target, bool forward)
    {
        var e = new UiWizardLeavingEventArgs(page, target, forward);
        Leaving?.Invoke(this, e);
        return !e.Cancel;
    }

    private void Show(UiWizardPage page)
    {
        var focused = IsKeyboardFocusWithin;
        SetCurrentValue(CurrentIndexProperty, Pages().IndexOf(page));
        // The page has no size yet, and what has none cannot take the focus.
        if (focused) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (CurrentPage == page && !page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))) _next?.Focus();
        });
    }

    /// <summary>Saves the forms of a page and looks for fields with an error. The first of them gets the focus.</summary>
    private static bool IsRight(UiWizardPage page)
    {
        foreach (var form in Shown(page).OfType<UiDataForm>().ToList())
            if (!form.Save()) return false;
        if (Shown(page).FirstOrDefault(HasError) is not { } field) return true;
        field.BringIntoView();
        if (!field.Focus()) field.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        return false;
    }

    internal static bool HasError(FrameworkElement field) => field.IsEnabled && (Validation.GetHasError(field) || !string.IsNullOrEmpty(Field.GetErrorText(field)));

    internal static IEnumerable<FrameworkElement> Shown(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is FrameworkElement element) yield return element;
            foreach (var inner in Shown(child)) yield return inner;
        }
    }

    private void OnBack(object sender, RoutedEventArgs e) => Back();
    private void OnNext(object sender, RoutedEventArgs e) => Next();
    private void OnCancel(object sender, RoutedEventArgs e) => Cancel();
    private void OnCanExecuteChanged(object? sender, EventArgs e) => UpdateButtons();

    private void OnStepClick(object? sender, UiStepClickEventArgs e)
    {
        e.Handled = true;
        if (CurrentPage is { } page && _stepPages.ElementAtOrDefault(e.Index) is { } target) GoBack(page, target);
    }

    private sealed class Peer(UiWizard owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiWizard);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
    }
}

/// <summary>The user is about to leave a page of a <see cref="UiWizard"/>.</summary>
public sealed class UiWizardLeavingEventArgs(UiWizardPage page, UiWizardPage? target, bool isForward) : CancelEventArgs
{
    public UiWizardPage Page { get; } = page;
    /// <summary>Where the user goes, or null to finish.</summary>
    public UiWizardPage? Target { get; } = target;
    /// <summary>True for Next and Finish. Checks are for these: let the user go back with errors.</summary>
    public bool IsForward { get; } = isForward;
}

/// <summary>Page of a <see cref="UiWizard"/>. Its header is the title.</summary>
public class UiWizardPage : HeaderedContentControl
{
    static UiWizardPage()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiWizardPage), new FrameworkPropertyMetadata(typeof(UiWizardPage)));
        FocusableProperty.OverrideMetadata(typeof(UiWizardPage), new FrameworkPropertyMetadata(false));
        HeaderProperty.OverrideMetadata(typeof(UiWizardPage), new FrameworkPropertyMetadata(null, (d, _) => ((UiWizardPage)d).UpdateTitle()));
    }

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(UiWizardPage), new PropertyMetadata(null));
    public static readonly DependencyProperty ShortTitleProperty = DependencyProperty.Register(
        nameof(ShortTitle), typeof(string), typeof(UiWizardPage), new PropertyMetadata(null, (d, _) => ((UiWizardPage)d).UpdateTitle()));
    public static readonly DependencyProperty CanGoNextProperty = DependencyProperty.Register(
        nameof(CanGoNext), typeof(bool), typeof(UiWizardPage), new PropertyMetadata(true, (d, _) => ((UiWizardPage)d).Wizard?.UpdateButtons()));
    public static readonly DependencyProperty IsIncludedProperty = DependencyProperty.Register(
        nameof(IsIncluded), typeof(bool), typeof(UiWizardPage), new PropertyMetadata(true, (d, _) => ((UiWizardPage)d).Wizard?.Update()));
    private static readonly DependencyPropertyKey IsCurrentKey = DependencyProperty.RegisterReadOnly(
        nameof(IsCurrent), typeof(bool), typeof(UiWizardPage), new PropertyMetadata(false));
    public static readonly DependencyProperty IsCurrentProperty = IsCurrentKey.DependencyProperty;
    private static readonly DependencyPropertyKey StepTitleKey = DependencyProperty.RegisterReadOnly(
        nameof(StepTitle), typeof(string), typeof(UiWizardPage), new PropertyMetadata(""));
    public static readonly DependencyProperty StepTitleProperty = StepTitleKey.DependencyProperty;

    /// <summary>What to do on the page, under its title.</summary>
    public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    /// <summary>Title among the steps, when the header is too long for that.</summary>
    public string? ShortTitle { get => (string?)GetValue(ShortTitleProperty); set => SetValue(ShortTitleProperty, value); }
    /// <summary>False disables Next. Bind it to what the page needs, and say on the page what is missing.</summary>
    public bool CanGoNext { get => (bool)GetValue(CanGoNextProperty); set => SetValue(CanGoNextProperty, value); }
    /// <summary>False leaves the page out, for example when an earlier answer makes it needless.</summary>
    public bool IsIncluded { get => (bool)GetValue(IsIncludedProperty); set => SetValue(IsIncludedProperty, value); }
    public bool IsCurrent => (bool)GetValue(IsCurrentProperty);
    /// <summary>The short title, or else the header as text.</summary>
    public string StepTitle => (string)GetValue(StepTitleProperty);

    internal UiWizard? Wizard { get; set; }

    internal void SetCurrent(bool current) => SetValue(IsCurrentKey, current);

    private void UpdateTitle()
    {
        SetValue(StepTitleKey, ShortTitle ?? Header?.ToString() ?? "");
        AutomationProperties.SetName(this, Header?.ToString() ?? "");
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    // A screen reader says the group, and so the title, when the focus comes to the page.
    private sealed class Peer(UiWizardPage owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(UiWizardPage);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
    }
}
