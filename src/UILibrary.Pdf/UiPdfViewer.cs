using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Printing;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf;
using UILibrary.Wpf.Controls;

namespace UILibrary.Pdf;

/// <summary>How the size of the pages follows the size of the viewer.</summary>
public enum PdfFit
{
    /// <summary>The size stays as it is.</summary>
    None,
    PageWidth,
    WholePage,
}

public enum PdfStatus
{
    /// <summary>There is no file.</summary>
    Empty,
    Opening,
    Open,
    /// <summary>The viewer asks for the password.</summary>
    Password,
    /// <summary>The file did not open. The message says why.</summary>
    Failed,
}

/// <summary>
/// Shows a PDF file, with search, a table of contents, links, copying and printing. Give it a path in <see cref="Source"/>, or a <see cref="PdfFile"/> in <see cref="Document"/>.
/// </summary>
[TemplatePart(Name = "PART_Pages", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Page", Type = typeof(UiNumericField))]
[TemplatePart(Name = "PART_Search", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_Bookmarks", Type = typeof(TreeView))]
[TemplatePart(Name = "PART_Password", Type = typeof(UiPasswordField))]
[TemplatePart(Name = "PART_Unlock", Type = typeof(ButtonBase))]
public class UiPdfViewer : Control
{
    /// <summary>Smallest and largest <see cref="Zoom"/>.</summary>
    public const double MinZoom = 0.1, MaxZoom = 8;
    private const int MostMatches = 10000;
    private static readonly double[] Steps = [0.1, 0.25, 0.33, 0.5, 0.67, 0.75, 1, 1.25, 1.5, 2, 3, 4, 6, 8];

    private readonly DispatcherTimer _typed;
    private readonly List<PdfMatch> _matches = [];
    private readonly Stack<(int, Point)> _back = [], _forward = []; // where one read before a link or bookmark
    private ConcurrentDictionary<int, PageText> _texts = []; // letters only, for the next search
    private PdfPages? _pages;
    private UiNumericField? _page;
    private TextBox? _search;
    private UiPasswordField? _password;
    private PdfFile? _own; // opened here, so closed here
    private bool _fitting;
    private bool _placing;
    private int _opening;
    private volatile int _searching;
    private int _match = -1;

    static UiPdfViewer()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPdfViewer), new FrameworkPropertyMetadata(typeof(UiPdfViewer)));
        Command(ApplicationCommands.Copy, v => v.Copy(), v => v._pages?.Ordered() is not null && v.Document is { CanCopy: true });
        Command(ApplicationCommands.SelectAll, v => v._pages?.SelectAll());
        Command(ApplicationCommands.Find, v => v.FocusSearch());
        Command(ApplicationCommands.Print, v => v.Print(), v => v.Document is { CanPrint: true });
        Command(NavigationCommands.IncreaseZoom, v => v.ZoomIn(), v => v.Zoom < MaxZoom);
        Command(NavigationCommands.DecreaseZoom, v => v.ZoomOut(), v => v.Zoom > MinZoom);
        Command(NavigationCommands.NextPage, v => v.GoTo(v.Page + 1), v => v.Page < v.PageCount);
        Command(NavigationCommands.PreviousPage, v => v.GoTo(v.Page - 1), v => v.Page > 1);
        Command(FindNextCommand, v => v.FindNext(), v => v._matches.Count > 0);
        Command(FindPreviousCommand, v => v.FindPrevious(), v => v._matches.Count > 0);
        Command(TurnLeftCommand, v => v.SetCurrentValue(RotationProperty, v.Rotation - 90));
        Command(TurnRightCommand, v => v.SetCurrentValue(RotationProperty, v.Rotation + 90));
        Command(GoBackCommand, v => v.GoBack(), v => v._back.Count > 0);
        Command(GoForwardCommand, v => v.GoForward(), v => v._forward.Count > 0);
        Command(FitCommand, v => v.SetCurrentValue(FitProperty, PdfFit.PageWidth), parameter: PdfFit.PageWidth);
        Command(FitCommand, v => v.SetCurrentValue(FitProperty, PdfFit.WholePage), parameter: PdfFit.WholePage);
        void Input(ICommand command, Key key, ModifierKeys modifiers = ModifierKeys.None) => CommandManager.RegisterClassInputBinding(typeof(UiPdfViewer), new KeyBinding(command, key, modifiers));
        Input(FindNextCommand, Key.F3);
        Input(FindPreviousCommand, Key.F3, ModifierKeys.Shift);
        Input(NavigationCommands.IncreaseZoom, Key.OemPlus, ModifierKeys.Control);
        Input(NavigationCommands.IncreaseZoom, Key.Add, ModifierKeys.Control);
        Input(NavigationCommands.DecreaseZoom, Key.OemMinus, ModifierKeys.Control);
        Input(NavigationCommands.DecreaseZoom, Key.Subtract, ModifierKeys.Control);
        Input(TurnRightCommand, Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift);
        Input(TurnRightCommand, Key.Add, ModifierKeys.Control | ModifierKeys.Shift);
        Input(TurnLeftCommand, Key.OemMinus, ModifierKeys.Control | ModifierKeys.Shift);
        Input(TurnLeftCommand, Key.Subtract, ModifierKeys.Control | ModifierKeys.Shift);
        Input(GoBackCommand, Key.Left, ModifierKeys.Alt);
        Input(GoForwardCommand, Key.Right, ModifierKeys.Alt);
    }

    public UiPdfViewer()
    {
        _typed = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
        _typed.Tick += (_, _) => { _typed.Stop(); Search(); };
        Unloaded += (_, _) => _typed.Stop();
    }

    public static RoutedCommand FindNextCommand { get; } = new(nameof(FindNext), typeof(UiPdfViewer));
    public static RoutedCommand FindPreviousCommand { get; } = new(nameof(FindPrevious), typeof(UiPdfViewer));
    public static RoutedCommand TurnLeftCommand { get; } = new("TurnLeft", typeof(UiPdfViewer));
    public static RoutedCommand TurnRightCommand { get; } = new("TurnRight", typeof(UiPdfViewer));
    public static RoutedCommand GoBackCommand { get; } = new(nameof(GoBack), typeof(UiPdfViewer));
    public static RoutedCommand GoForwardCommand { get; } = new(nameof(GoForward), typeof(UiPdfViewer));
    /// <summary>Sets <see cref="Fit"/> to the value in the command parameter.</summary>
    public static RoutedCommand FitCommand { get; } = new(nameof(Fit), typeof(UiPdfViewer));

    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(string), typeof(UiPdfViewer), new PropertyMetadata(null, (d, _) => ((UiPdfViewer)d).Open(null)));
    public static readonly DependencyProperty DocumentProperty = DependencyProperty.Register(
        nameof(Document), typeof(PdfFile), typeof(UiPdfViewer), new PropertyMetadata(null, (d, e) => ((UiPdfViewer)d).OnDocumentChanged((PdfFile?)e.OldValue)));
    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page), typeof(int), typeof(UiPdfViewer), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPdfViewer)d).OnPageChanged()));
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
        nameof(Zoom), typeof(double), typeof(UiPdfViewer), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPdfViewer)d).OnZoomChanged(null),
            (_, value) => (double)value is var zoom && double.IsFinite(zoom) ? Math.Clamp(zoom, MinZoom, MaxZoom) : 1));
    public static readonly DependencyProperty FitProperty = DependencyProperty.Register(
        nameof(Fit), typeof(PdfFit), typeof(UiPdfViewer), new FrameworkPropertyMetadata(PdfFit.PageWidth, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPdfViewer)d).FitPages()));
    public static readonly DependencyProperty RotationProperty = DependencyProperty.Register(
        nameof(Rotation), typeof(int), typeof(UiPdfViewer), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPdfViewer)d).OnRotationChanged(),
            (_, value) => ((int)Math.Round((int)value / 90d) % 4 + 4) % 4 * 90));
    public static readonly DependencyProperty WholeWordProperty = DependencyProperty.Register(
        nameof(WholeWord), typeof(bool), typeof(UiPdfViewer), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPdfViewer)d).OnSearchTextChanged()));
    public static readonly DependencyProperty SearchTextProperty = DependencyProperty.Register(
        nameof(SearchText), typeof(string), typeof(UiPdfViewer), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiPdfViewer)d).OnSearchTextChanged()));
    public static readonly DependencyProperty ShowToolBarProperty = DependencyProperty.Register(
        nameof(ShowToolBar), typeof(bool), typeof(UiPdfViewer), new PropertyMetadata(true));
    public static readonly DependencyProperty ShowBookmarksProperty = DependencyProperty.Register(
        nameof(ShowBookmarks), typeof(bool), typeof(UiPdfViewer), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private static readonly DependencyPropertyKey PageCountKey = ReadOnly(nameof(PageCount), 0);
    private static readonly DependencyPropertyKey MatchCountKey = ReadOnly(nameof(MatchCount), 0);
    private static readonly DependencyPropertyKey SearchStatusKey = ReadOnly(nameof(SearchStatus), "");
    private static readonly DependencyPropertyKey StatusKey = ReadOnly(nameof(Status), PdfStatus.Empty);
    private static readonly DependencyPropertyKey MessageKey = ReadOnly(nameof(Message), "");
    public static readonly DependencyProperty PageCountProperty = PageCountKey.DependencyProperty;
    public static readonly DependencyProperty MatchCountProperty = MatchCountKey.DependencyProperty;
    public static readonly DependencyProperty SearchStatusProperty = SearchStatusKey.DependencyProperty;
    public static readonly DependencyProperty StatusProperty = StatusKey.DependencyProperty;
    public static readonly DependencyProperty MessageProperty = MessageKey.DependencyProperty;

    private static DependencyPropertyKey ReadOnly<T>(string name, T value) => DependencyProperty.RegisterReadOnly(name, typeof(T), typeof(UiPdfViewer), new PropertyMetadata(value));

    /// <summary>Path of the file. The viewer opens it in the background, and closes it when another one comes.</summary>
    public string? Source { get => (string?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    /// <summary>The file that is shown. One that you set here is yours to close, after you took it out of the viewer.</summary>
    public PdfFile? Document { get => (PdfFile?)GetValue(DocumentProperty); set => SetValue(DocumentProperty, value); }
    /// <summary>Number of the page that one reads, from 1. Setting it goes to that page.</summary>
    public int Page { get => (int)GetValue(PageProperty); set => SetValue(PageProperty, value); }
    /// <summary>1 is the true size on a screen with 96 dots per inch. Setting it turns <see cref="Fit"/> off.</summary>
    public double Zoom { get => (double)GetValue(ZoomProperty); set => SetValue(ZoomProperty, value); }
    public PdfFit Fit { get => (PdfFit)GetValue(FitProperty); set => SetValue(FitProperty, value); }
    /// <summary>How far all pages are turned to the right: 0, 90, 180 or 270. The file and the print stay as they are. Another file starts at 0 again.</summary>
    public int Rotation { get => (int)GetValue(RotationProperty); set => SetValue(RotationProperty, value); }
    /// <summary>The search does not find "arm" in "alarm".</summary>
    public bool WholeWord { get => (bool)GetValue(WholeWordProperty); set => SetValue(WholeWordProperty, value); }
    /// <summary>Marks this text in the pages, and goes to the first place from the current page on.</summary>
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    public bool ShowToolBar { get => (bool)GetValue(ShowToolBarProperty); set => SetValue(ShowToolBarProperty, value); }
    /// <summary>Shows the table of contents, if the file has one.</summary>
    public bool ShowBookmarks { get => (bool)GetValue(ShowBookmarksProperty); set => SetValue(ShowBookmarksProperty, value); }
    public int PageCount => (int)GetValue(PageCountProperty);
    /// <summary>How many places the search has found so far.</summary>
    public int MatchCount => (int)GetValue(MatchCountProperty);
    /// <summary>Such as "3 of 17".</summary>
    public string SearchStatus => (string)GetValue(SearchStatusProperty);
    public PdfStatus Status => (PdfStatus)GetValue(StatusProperty);
    /// <summary>Why the file did not open, or what the viewer waits for.</summary>
    public string Message => (string)GetValue(MessageProperty);

    /// <summary>The user clicked a web or mail address. Set Cancel to keep it from opening in the browser.</summary>
    public event EventHandler<PdfLinkEventArgs>? LinkClicked;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _pages = GetTemplateChild("PART_Pages") as PdfPages;
        _page = GetTemplateChild("PART_Page") as UiNumericField;
        _search = GetTemplateChild("PART_Search") as TextBox;
        _password = GetTemplateChild("PART_Password") as UiPasswordField;
        if (_pages is not null)
        {
            _pages.CurrentChanged += () => Place(_pages.Current + 1);
            _pages.ViewChanged += FitPages;
            _pages.LinkClicked += Follow;
            _pages.Show(Document);
            _pages.SetTurn(Rotation / 90);
            FitPages();
            _pages.SetZoom(Zoom);
            _pages.GoTo(Page - 1);
        }
        if (_page is not null)
        {
            _page.Value = Page;
            _page.ValueChanged += (_, e) => { if (!_placing && e.NewValue is { } page) GoTo((int)page); };
        }
        if (_search is not null) _search.PreviewKeyDown += OnSearchKey;
        if (GetTemplateChild("PART_Bookmarks") is TreeView marks)
        {
            marks.SelectedItemChanged += (_, e) => Jump((e.NewValue as PdfBookmark)?.Target);
            // A second click on the same entry goes there again.
            marks.PreviewMouseLeftButtonUp += (_, e) => { if ((e.OriginalSource as FrameworkElement)?.DataContext is PdfBookmark mark && ReferenceEquals(mark, marks.SelectedItem)) Jump(mark.Target); };
        }
        if (GetTemplateChild("PART_Unlock") is ButtonBase unlock) unlock.Click += (_, _) => Open(_password?.Password);
        if (_password is not null) _password.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Open(_password.Password); e.Handled = true; } };
    }

    /// <summary>Goes to a page.</summary>
    /// <param name="page">From 1. A number after the last page is the last page.</param>
    public void GoTo(int page)
    {
        if (PageCount == 0) return;
        page = Math.Clamp(page, 1, PageCount);
        Place(page);
        _pages?.GoTo(page - 1);
    }

    public void GoTo(PdfTarget? target)
    {
        if (target is null || PageCount == 0) return;
        Place(Math.Clamp(target.Page, 1, PageCount));
        _pages?.GoTo(target.Page - 1, Document?.TopOf(target) ?? target.Top);
    }

    /// <summary>Goes to a target and remembers the way back.</summary>
    private void Jump(PdfTarget? target)
    {
        if (target is null || PageCount == 0) return;
        if (_pages is { } pages && (_back.Count == 0 || _back.Peek() != pages.Spot)) _back.Push(pages.Spot);
        _forward.Clear();
        GoTo(target);
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Goes back to where one read before a click on a link or on the table of contents.</summary>
    public void GoBack() => Travel(_back, _forward);
    public void GoForward() => Travel(_forward, _back);

    private void Travel(Stack<(int, Point)> from, Stack<(int, Point)> to)
    {
        if (_pages is not { } pages || !from.TryPop(out var spot)) return;
        to.Push(pages.Spot);
        pages.Spot = spot;
        CommandManager.InvalidateRequerySuggested();
    }

    public void ZoomIn() => SetZoom(Steps.FirstOrDefault(s => s > Zoom * 1.01, MaxZoom), null);
    public void ZoomOut() => SetZoom(Steps.LastOrDefault(s => s < Zoom * 0.99, MinZoom), null);

    /// <summary>Goes to the next place that the search found, and from the last to the first.</summary>
    public void FindNext() => ShowMatch(_match + 1);
    public void FindPrevious() => ShowMatch(_match - 1);

    /// <summary>The text that the user selected, with an empty line between pages. A large selection takes a while.</summary>
    public Task<string> GetSelectedTextAsync()
    {
        if (Document is not { } file || _pages?.Ordered() is not var (from, to)) return Task.FromResult("");
        return Task.Run(() =>
        {
            var all = new StringBuilder();
            for (var index = from.Index; index <= to.Index; index++)
            {
                var text = file.GetText(index + 1);
                var (start, end) = (index == from.Index ? Math.Min(from.Place, text.Length) : 0, index == to.Index ? Math.Min(to.Place, text.Length) : text.Length);
                if (index > from.Index) all.Append("\r\n\r\n");
                all.Append(text, start, Math.Max(0, end - start));
            }
            return all.ToString();
        });
    }

    /// <summary>Copies the selected text, unless the author of the file does not allow it.</summary>
    public async void Copy()
    {
        if (Document is not { CanCopy: true }) return;
        try
        {
            var text = await GetSelectedTextAsync();
            if (text != "") await Dispatcher.InvokeAsync(() => Clipboard.SetDataObject(text, true));
        }
        catch (Exception e) when (e is ObjectDisposedException or System.Runtime.InteropServices.ExternalException) { } // the file is gone, or another program holds the clipboard
    }

    /// <summary>Asks for a printer and the pages, and prints. The window waits until the pages are with the printer. False when the user cancels.</summary>
    public bool Print()
    {
        if (Document is not { CanPrint: true, PageCount: > 0 } file) return false;
        var size = file.GetPageSize(Page);
        var dialog = new PrintDialog { UserPageRangeEnabled = true, CurrentPageEnabled = true, MinPage = 1, MaxPage = (uint)file.PageCount };
        dialog.PrintTicket.PageOrientation = size.Width > size.Height ? PageOrientation.Landscape : PageOrientation.Portrait;
        if (dialog.ShowDialog() != true) return false;
        var (first, last) = dialog.PageRangeSelection switch
        {
            PageRangeSelection.UserPages => (dialog.PageRange.PageFrom, dialog.PageRange.PageTo),
            PageRangeSelection.CurrentPage => (Page, Page),
            _ => (1, file.PageCount),
        };
        Mouse.OverrideCursor = Cursors.Wait;
        try { dialog.PrintDocument(new PdfPaginator(file, first, last, new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight)), file.Title ?? Path.GetFileName(Source) ?? "PDF"); }
        finally { Mouse.OverrideCursor = null; }
        return true;
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || _pages is null || Document is null) return;
        SetZoom(Zoom * Math.Pow(1.15, e.Delta / 120d), e.GetPosition(_pages));
        e.Handled = true;
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        if (e.OriginalSource is PdfPages) Focus();
        if (e.ChangedButton is not (MouseButton.XButton1 or MouseButton.XButton2)) return;
        if (e.ChangedButton == MouseButton.XButton1) GoBack();
        else GoForward();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.OriginalSource is not (UiPdfViewer or ScrollViewer) || _pages is null) return;
        var control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        switch (e.Key)
        {
            case Key.Home: GoTo(1); break;
            case Key.End: GoTo(PageCount); break;
            case Key.PageDown when control: GoTo(Page + 1); break;
            case Key.PageUp when control: GoTo(Page - 1); break;
            case Key.PageDown or Key.Space when Keyboard.Modifiers == ModifierKeys.None: _pages.PageDown(); break;
            case Key.PageUp: case Key.Space: _pages.PageUp(); break;
            case Key.Down: _pages.LineDown(); break;
            case Key.Up: _pages.LineUp(); break;
            case Key.Left: _pages.LineLeft(); break;
            case Key.Right: _pages.LineRight(); break;
            case Key.D0 or Key.NumPad0 when control: SetCurrentValue(FitProperty, PdfFit.PageWidth); break;
            case Key.Escape when _pages.Selection is not null: _pages.Select(null); break;
            default: return;
        }
        e.Handled = true;
    }

    private static void Command(RoutedCommand command, Action<UiPdfViewer> run, Func<UiPdfViewer, bool>? can = null, object? parameter = null) =>
        CommandManager.RegisterClassCommandBinding(typeof(UiPdfViewer), new CommandBinding(command,
            (s, e) => { if (Equals(e.Parameter, parameter)) { run((UiPdfViewer)s); e.Handled = true; } },
            (s, e) =>
            {
                if (!Equals(e.Parameter, parameter)) return;
                (e.CanExecute, e.Handled) = (((UiPdfViewer)s).Document is not null && can?.Invoke((UiPdfViewer)s) != false, true);
            }));

    // Opening

    private void Open(string? password)
    {
        var (path, number) = (Source, ++_opening);
        if (string.IsNullOrEmpty(path))
        {
            SetCurrentValue(DocumentProperty, null);
            Say(PdfStatus.Empty, "");
            return;
        }
        if (_own is not null || Document is not null) SetCurrentValue(DocumentProperty, null);
        Say(PdfStatus.Opening, UiTexts.Get("Opening…"));
        Task.Run(() =>
        {
            PdfFile? file = null;
            var (status, message) = (PdfStatus.Failed, "");
            try { file = PdfFile.Open(path, password); }
            catch (PdfException e) when (e.Problem == PdfProblem.Password) { (status, message) = (PdfStatus.Password, password is null ? e.Message : UiTexts.Get("This is not the password.")); }
            // The path comes from the app and can be anything. What went wrong is for the user to read.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException or OutOfMemoryException) { message = e.Message; }
            Dispatcher.BeginInvoke(() =>
            {
                if (number != _opening) // another file was asked for in the meantime
                {
                    Close(file);
                    return;
                }
                if (file is null)
                {
                    Say(status, message);
                    if (status == PdfStatus.Password && IsKeyboardFocusWithin) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => _password?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)));
                    return;
                }
                if (_password is not null) _password.Password = "";
                _own = file;
                SetCurrentValue(DocumentProperty, file);
            });
        });
    }

    private void Say(PdfStatus status, string message)
    {
        SetValue(MessageKey, message);
        SetValue(StatusKey, status);
    }

    /// <summary>On another thread, which can wait until the page that is being drawn is done.</summary>
    private static void Close(PdfFile? file)
    {
        if (file is not null) Task.Run(file.Dispose);
    }

    private void OnDocumentChanged(PdfFile? old)
    {
        var file = Document;
        if (file != _own || file is null)
        {
            Close(_own);
            _own = null;
            if (file is not null) _opening++; // one that is still opening comes too late
        }
        _texts = [];
        _back.Clear();
        _forward.Clear();
        if (old is not null) SetCurrentValue(RotationProperty, 0);
        StopSearch();
        SetValue(PageCountKey, file?.PageCount ?? 0);
        // A page that was asked for before the first file came is still wanted.
        var page = old is not null || file is null ? 1 : Math.Clamp(Page, 1, Math.Max(1, file.PageCount));
        if (old is not null || file is not null) Place(page);
        _pages?.Show(file);
        FitPages();
        _pages?.GoTo(page - 1);
        if (file is not null) Say(PdfStatus.Open, "");
        else if (Status == PdfStatus.Open) Say(PdfStatus.Empty, "");
        if (file is not null && SearchText != "") Search();
        CommandManager.InvalidateRequerySuggested();
    }

    // Page and size

    private void OnPageChanged()
    {
        if (!_placing) GoTo(Page);
    }

    /// <summary>Says which page it is, without going there.</summary>
    private void Place(int page)
    {
        _placing = true;
        try
        {
            SetCurrentValue(PageProperty, page);
            if (_page is not null) _page.Value = page;
        }
        finally { _placing = false; }
    }

    private void OnRotationChanged()
    {
        _pages?.SetTurn(Rotation / 90);
        // The places were for pages that lay another way.
        _back.Clear();
        _forward.Clear();
        FitPages();
    }

    private void OnZoomChanged(Point? around)
    {
        if (!_fitting) SetCurrentValue(FitProperty, PdfFit.None);
        _pages?.SetZoom(Zoom, around);
    }

    private void SetZoom(double zoom, Point? around)
    {
        // The point goes first: setting the property then finds nothing left to do.
        zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        SetCurrentValue(FitProperty, PdfFit.None);
        _pages?.SetZoom(zoom, around ?? new Point(_pages.ViewSize.Width / 2, _pages.ViewSize.Height / 2));
        SetCurrentValue(ZoomProperty, zoom);
    }

    private void FitPages()
    {
        if (Fit == PdfFit.None || _pages is null || Document is not { PageCount: > 0 }) return;
        var (view, page) = (_pages.ViewSize, _pages.Largest);
        const double edges = 32;
        if (view.Width <= edges || view.Height <= edges) return;
        var zoom = (view.Width - edges) / page.Width;
        if (Fit == PdfFit.WholePage) zoom = Math.Min(zoom, (view.Height - edges / 2) / page.Height);
        _fitting = true;
        try { SetCurrentValue(ZoomProperty, zoom); }
        finally { _fitting = false; }
    }

    // Search

    private void FocusSearch()
    {
        if (!ShowToolBar) return;
        _search?.Focus();
        _search?.SelectAll();
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (_typed.IsEnabled) { _typed.Stop(); Search(); }
            else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) FindPrevious();
            else FindNext();
        }
        else if (e.Key == Key.Escape)
        {
            SetCurrentValue(SearchTextProperty, "");
            Focus();
        }
        else return;
        e.Handled = true;
    }

    private void OnSearchTextChanged()
    {
        _typed.Stop();
        StopSearch();
        if (!string.IsNullOrWhiteSpace(SearchText)) _typed.Start(); // not for each letter
    }

    private void StopSearch()
    {
        _searching++;
        _matches.Clear();
        _match = -1;
        SetValue(MatchCountKey, 0);
        SetValue(SearchStatusKey, "");
        _pages?.ShowMatches([], null, false);
    }

    private void Search()
    {
        StopSearch();
        if (Document is not { } file || string.IsNullOrWhiteSpace(SearchText)) return;
        var (number, words, whole, texts) = (_searching, SearchText, WholeWord, _texts);
        SetValue(SearchStatusKey, UiTexts.Get("Searching…"));
        Task.Run(() =>
        {
            var found = new List<PdfMatch>();
            var total = 0;
            try
            {
                for (var index = 0; index < file.PageCount && total < MostMatches; index++)
                {
                    if (number != _searching) return;
                    PageText? page = null;
                    var letters = texts.GetOrAdd(index, i => new PageText((page = file.Read(i + 1)).Text, [], []));
                    if (letters.Find(words, whole).Any())
                    {
                        page ??= file.Read(index + 1);
                        foreach (var (start, end) in page.Find(words, whole))
                            if (page.Boxes(start, end) is { Count: > 0 } boxes) found.Add(new PdfMatch(index, boxes));
                    }
                    if (found.Count == 0 || index % 20 != 0) continue;
                    total += found.Count;
                    Give(found, false);
                    found = [];
                }
            }
            catch (ObjectDisposedException) { return; }
            Give(found, true);
        });

        void Give(List<PdfMatch> found, bool done) => Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (number != _searching) return;
            _matches.AddRange(found);
            SetValue(MatchCountKey, _matches.Count);
            // The first one from the page one reads. Only the end of the search can tell that there is none after it.
            var move = _match < 0 && _matches.Count > 0;
            if (move)
            {
                _match = _matches.FindIndex(m => m.Index >= Page - 1);
                if (_match < 0 && done) _match = 0;
            }
            _pages?.ShowMatches(_matches, _match < 0 ? null : _matches[_match], move);
            SetValue(SearchStatusKey, _match >= 0 ? UiTexts.Format("{0} of {1}", _match + 1, _matches.Count) : done ? UiTexts.Get("Not found") : UiTexts.Get("Searching…"));
            CommandManager.InvalidateRequerySuggested();
        });
    }

    private void ShowMatch(int match)
    {
        if (_matches.Count == 0) return;
        _match = (match + _matches.Count) % _matches.Count;
        SetValue(SearchStatusKey, UiTexts.Format("{0} of {1}", _match + 1, _matches.Count));
        _pages?.ShowMatches(_matches, _matches[_match], true);
    }

    internal void Follow(PageLink link)
    {
        Jump(link.Target);
        if (link.Address is null) return;
        var e = new PdfLinkEventArgs(link.Address);
        LinkClicked?.Invoke(this, e);
        if (e.Cancel) return;
        try { Process.Start(new ProcessStartInfo(link.Address.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception) { } // no browser, or the user said no
    }
}

public sealed class PdfLinkEventArgs : CancelEventArgs
{
    internal PdfLinkEventArgs(Uri address) => Address = address;

    /// <summary>Begins with http, https or mailto. Other links in a file do nothing.</summary>
    public Uri Address { get; }
}
