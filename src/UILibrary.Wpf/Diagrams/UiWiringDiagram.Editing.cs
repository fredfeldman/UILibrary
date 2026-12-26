using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace UILibrary.Wpf.Diagrams;

/// <summary>What the user opened with a double-click or Enter. One of the three is set.</summary>
public sealed class DiagramItemEventArgs(string id, DiagramState state) : EventArgs
{
    public string Id { get; } = id;
    public DiagramDevice? Device { get; } = state.FindDevice(id);
    /// <summary>A wire or a pipe.</summary>
    public DiagramWire? Wire { get; } = state.Wires.Find(w => w.Id == id);
    public DiagramText? Text { get; } = state.Texts.Find(t => t.Id == id);
}

// The clipboard, lining up, read-only drawings, finding, and going to a place.
public partial class UiWiringDiagram
{
    internal const string PartFormat = "UILibrary.DiagramPart";

    public static readonly RoutedCommand DuplicateCommand = new(nameof(DuplicateCommand), typeof(UiWiringDiagram), new InputGestureCollection { new KeyGesture(Key.D, ModifierKeys.Control) });
    /// <summary>Puts the selected devices and texts on one line. The parameter is a <see cref="DiagramAlignment"/>.</summary>
    public static readonly RoutedCommand AlignCommand = new(nameof(AlignCommand), typeof(UiWiringDiagram));
    /// <summary>Makes the gaps between the selected devices and texts equal. The parameter is an <see cref="Orientation"/>.</summary>
    public static readonly RoutedCommand DistributeCommand = new(nameof(DistributeCommand), typeof(UiWiringDiagram));
    /// <summary>Shows what a check is about. The parameter is a <see cref="DiagramIssue"/>.</summary>
    public static readonly RoutedCommand GoToIssueCommand = new(nameof(GoToIssueCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand FindNextCommand = new(nameof(FindNextCommand), typeof(UiWiringDiagram), new InputGestureCollection { new KeyGesture(Key.F3) });
    public static readonly RoutedCommand FindPreviousCommand = new(nameof(FindPreviousCommand), typeof(UiWiringDiagram), new InputGestureCollection { new KeyGesture(Key.F3, ModifierKeys.Shift) });
    public static readonly RoutedCommand ReplaceMatchCommand = new(nameof(ReplaceMatchCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand ReplaceAllCommand = new(nameof(ReplaceAllCommand), typeof(UiWiringDiagram));
    public static readonly RoutedCommand CloseFinderCommand = new(nameof(CloseFinderCommand), typeof(UiWiringDiagram));

    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(UiWiringDiagram), new PropertyMetadata(false, (d, _) => ((UiWiringDiagram)d).OnReadOnlyChanged()));

    private string[]? _goTo; // shown once the drawing has a size
    private bool _fitsSoon;
    private FrameworkElement? _findBar;

    // Tests replace these: the clipboard belongs to the whole computer.
    internal Func<string?> ReadClipboard = () => Clipboard.ContainsData(PartFormat) ? Clipboard.GetData(PartFormat) as string : null;
    internal Action<string> WriteClipboard = text => Clipboard.SetDataObject(new DataObject(PartFormat, text), true);

    /// <summary>The user can look, select, copy and print, but not change the drawing. The app still can.</summary>
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    /// <summary>Finds and replaces tags, wire numbers and texts. Ctrl+H opens its bar.</summary>
    public DiagramFinder Finder { get; }

    /// <summary>
    /// The user double-clicked a device or wire, or pressed Enter with one selected, such as to open its data sheet. A text opens for typing instead,
    /// unless the drawing is read-only.
    /// </summary>
    public event EventHandler<DiagramItemEventArgs>? ItemActivated;

    private void BindEditing()
    {
        Bind(ApplicationCommands.Copy, () => CopySelection(), () => HasMovable);
        BindEdit(ApplicationCommands.Cut, () => { if (CopySelection()) DeleteSelection(); }, () => HasMovable);
        BindEdit(ApplicationCommands.Paste, () => Paste(), () => true);
        BindEdit(DuplicateCommand, () => DuplicateSelection(), () => HasMovable);
        BindWith<DiagramAlignment>(AlignCommand, how => Document.Align(Selection.Ids, how), () => Movable >= 2);
        BindWith<Orientation>(DistributeCommand, how => Document.Distribute(Selection.Ids, how), () => Movable >= 3);
        CommandBindings.Add(new CommandBinding(GoToIssueCommand, (_, e) => { if (e.Parameter is DiagramIssue issue) GoTo(issue.ItemIds); },
            (_, e) => e.CanExecute = e.Parameter is DiagramIssue { ItemIds.Count: > 0 }));
        Bind(ApplicationCommands.Replace, OpenFinder, () => true);
        Bind(FindNextCommand, Finder.FindNext, () => Finder.Text != "");
        Bind(FindPreviousCommand, Finder.FindPrevious, () => Finder.Text != "");
        BindEdit(ReplaceMatchCommand, Finder.Replace, () => Finder.Matches.Count > 0);
        BindEdit(ReplaceAllCommand, Finder.ReplaceAll, () => Finder.Matches.Count > 0);
        Bind(CloseFinderCommand, CloseFinder, () => true);
    }

    private void BindEdit(ICommand command, Action execute, Func<bool> canExecute) => Bind(command, () => { if (!IsReadOnly) execute(); }, () => !IsReadOnly && canExecute());

    private void BindWith<T>(ICommand command, Action<T> execute, Func<bool> canExecute) where T : struct, Enum
    {
        // In XAML the parameter can be a name.
        static T? Read(object? parameter) => parameter is T value ? value : Enum.TryParse<T>(parameter as string, out var named) ? named : null;
        CommandBindings.Add(new CommandBinding(command,
            (_, e) => { if (IsOurs(e) && !IsReadOnly && Read(e.Parameter) is { } how) { execute(how); e.Handled = true; } },
            (_, e) => { if (IsOurs(e)) { e.CanExecute = !IsReadOnly && Read(e.Parameter) is not null && canExecute(); e.Handled = true; } }));
    }

    internal int Movable => Document.Devices.Count(d => Selection.Ids.Contains(d.Id)) + Document.Texts.Count(t => Selection.Ids.Contains(t.Id));
    private bool HasMovable => Movable > 0;

    private void OnReadOnlyChanged()
    {
        if (IsReadOnly)
        {
            StopPlacing();
            _surface?.EndTextEdit();
            _surface?.StopDrag();
        }
        _surface?.InvalidateVisual();
        CommandManager.InvalidateRequerySuggested();
    }

    // ---- Clipboard ----

    /// <summary>Puts the selected devices and texts on the clipboard, with the wires between the devices. False when there are none, or another program holds the clipboard.</summary>
    public bool CopySelection()
    {
        if (Document.Copy(Selection.Ids) is not { } part) return false;
        try { WriteClipboard(part); }
        catch (ExternalException)
        {
            SetStatus(UiTexts.Get("Another program is using the clipboard. Try again."));
            return false;
        }
        return true;
    }

    internal bool CanPaste
    {
        get
        {
            try { return !IsReadOnly && ReadClipboard() is not null; }
            catch (ExternalException) { return false; }
        }
    }

    /// <summary>
    /// Adds what was copied, also from another drawing or program that uses this control, and selects it. It goes where it was copied from, or a little beside that
    /// when something is there. Out of view, it goes to the middle of the view.
    /// </summary>
    /// <param name="at">Where its top-left corner goes, in diagram units. Null finds a place.</param>
    /// <returns>False when nothing could be added. The status line says why.</returns>
    public bool Paste(Point? at = null)
    {
        string? text;
        try { text = ReadClipboard(); }
        catch (ExternalException)
        {
            SetStatus(UiTexts.Get("Another program is using the clipboard. Try again."));
            return false;
        }
        if (text is null)
        {
            SetStatus(UiTexts.Get("There is no part of a drawing on the clipboard."));
            return false;
        }
        try { Place(Document.ReadPart(text, Library), at); }
        catch (InvalidDataException e)
        {
            SetStatus(UiTexts.Get("This cannot go on the drawing. ") + e.Message);
            return false;
        }
        return true;
    }

    /// <summary>Copies the selected devices and texts, with the wires between the devices, to a place beside them, and selects the copy. The clipboard stays as it is.</summary>
    public void DuplicateSelection()
    {
        if (Document.PartOf(Selection.Ids) is { } part) Place(part, null);
    }

    private void Place(DiagramState part, Point? at)
    {
        var bounds = part.Devices.Select(d => d.Bounds).Concat(part.Texts.Select(t => t.Bounds)).Aggregate(Rect.Union);
        var offset = at is { } corner ? corner - bounds.TopLeft : default;
        if (at is null)
        {
            if (_surface is { IsSized: true } surface && !surface.IsInView(bounds)) offset = Document.Snap(surface.ViewCenter - (Vector)bounds.Size / 2) - bounds.TopLeft;
            var taken = Document.Devices.Select(d => d.Position).Concat(Document.Texts.Select(t => t.Position)).ToHashSet();
            var step = Math.Max(Document.GridSize, Math.Ceiling(20 / Document.GridSize) * Document.GridSize);
            while (part.Devices.Any(d => taken.Contains(d.Position + offset)) || part.Texts.Any(t => taken.Contains(t.Position + offset))) offset += new Vector(step, step);
        }
        Select(Document.Add(part, offset));
    }

    // ---- Showing a place ----

    /// <summary>Selects devices, wires and texts, and moves the view there when they are out of it or too small to read.</summary>
    public void GoTo(params IEnumerable<string> ids)
    {
        string[] all = [.. ids];
        Select(all);
        _fitsSoon = false; // a new drawing would otherwise be shown whole after this
        if (_surface is { IsSized: true }) _surface.ShowItems(Selection.Ids);
        else _goTo = all;
    }

    internal void OnSurfaceSized()
    {
        if (_goTo is not { } ids) return;
        _goTo = null;
        _surface!.ShowItems(ids.ToHashSet());
    }

    private void FitSoon()
    {
        _fitsSoon = true;
        _goTo = null;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (_fitsSoon) ZoomToFit();
            _fitsSoon = false;
        });
    }

    /// <summary>Raises <see cref="ItemActivated"/>. False when nobody listens.</summary>
    internal bool Activate(string id)
    {
        if (ItemActivated is not { } activated) return false;
        activated(this, new DiagramItemEventArgs(id, Document.State));
        return true;
    }

    // ---- Finding ----

    /// <summary>Opens the bar to find and replace tags, wire numbers and texts.</summary>
    public void OpenFinder()
    {
        _surface?.EndTextEdit();
        Finder.IsOpen = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!Finder.IsOpen || GetTemplateChild("PART_FindText") is not TextBox field) return;
            field.Focus();
            field.SelectAll();
        });
    }

    public void CloseFinder()
    {
        Finder.IsOpen = false;
        _surface?.Focus();
    }

    private void HookFindBar()
    {
        if (_findBar is not null) _findBar.PreviewKeyDown -= OnFindKey;
        _findBar = GetTemplateChild("PART_FindBar") as FrameworkElement;
        if (_findBar is not null) _findBar.PreviewKeyDown += OnFindKey;
    }

    private void OnFindKey(object sender, KeyEventArgs e)
    {
        var back = Keyboard.Modifiers == ModifierKeys.Shift;
        if (e.Key == Key.Escape) CloseFinder();
        else if (e.Key == Key.F3 || (e.Key == Key.Enter && e.OriginalSource is TextBox))
        {
            if (back) Finder.FindPrevious();
            else Finder.FindNext();
        }
        else return;
        e.Handled = true;
    }
}
