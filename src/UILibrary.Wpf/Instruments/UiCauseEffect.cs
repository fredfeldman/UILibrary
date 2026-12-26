using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <param name="link">Null for an empty field.</param>
public sealed class CauseEffectEventArgs(CauseEffectItem cause, CauseEffectItem effect, CauseEffectLink? link) : EventArgs
{
    public CauseEffectItem Cause { get; } = cause;
    public CauseEffectItem Effect { get; } = effect;
    public CauseEffectLink? Link { get; } = link;
}

/// <summary>
/// The table of causes and effects of a plant: causes in rows, effects in columns, and a letter where one leads to the other. It shows what was tested, what is active now, and which effect did not come.
/// For display only: the interlocks themselves belong in the controller. In a ScrollViewer the names stay in view.
/// </summary>
public class UiCauseEffect : UiInstrument
{
    private static FrameworkPropertyMetadata Meta(object? value, bool sizes = false) => new(value, FrameworkPropertyMetadataOptions.AffectsRender | (sizes ? FrameworkPropertyMetadataOptions.AffectsMeasure : 0));
    private static bool IsSize(object value) => (double)value is >= 10 and < 2000;

    public static readonly DependencyProperty MatrixProperty = DependencyProperty.Register(nameof(Matrix), typeof(CauseEffectMatrix), typeof(UiCauseEffect),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, (d, e) => ((UiCauseEffect)d).OnMatrix((CauseEffectMatrix?)e.OldValue)));
    public static readonly DependencyProperty CauseWidthProperty = DependencyProperty.Register(nameof(CauseWidth), typeof(double), typeof(UiCauseEffect), Meta(240.0, true), IsSize);
    public static readonly DependencyProperty EffectHeightProperty = DependencyProperty.Register(nameof(EffectHeight), typeof(double), typeof(UiCauseEffect), Meta(190.0, true), IsSize);
    public static readonly DependencyProperty CellWidthProperty = DependencyProperty.Register(nameof(CellWidth), typeof(double), typeof(UiCauseEffect), Meta(40.0, true), IsSize);
    public static readonly DependencyProperty CellHeightProperty = DependencyProperty.Register(nameof(CellHeight), typeof(double), typeof(UiCauseEffect), Meta(28.0, true), IsSize);
    public static readonly DependencyProperty SelectedCauseProperty = DependencyProperty.Register(nameof(SelectedCause), typeof(CauseEffectItem), typeof(UiCauseEffect), Selection());
    public static readonly DependencyProperty SelectedEffectProperty = DependencyProperty.Register(nameof(SelectedEffect), typeof(CauseEffectItem), typeof(UiCauseEffect), Selection());
    public static readonly DependencyProperty AllowEditProperty = DependencyProperty.Register(nameof(AllowEdit), typeof(bool), typeof(UiCauseEffect), new PropertyMetadata(false));
    public static readonly DependencyProperty AllowTestProperty = DependencyProperty.Register(nameof(AllowTest), typeof(bool), typeof(UiCauseEffect), new PropertyMetadata(false));
    public static readonly DependencyProperty TesterProperty = DependencyProperty.Register(nameof(Tester), typeof(string), typeof(UiCauseEffect), new PropertyMetadata(null));

    private static FrameworkPropertyMetadata Selection() => new(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault);

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private ScrollViewer? _scroll;
    private string _lastWords = "";

    static UiCauseEffect() => FocusableProperty.OverrideMetadata(typeof(UiCauseEffect), new FrameworkPropertyMetadata(true));

    public UiCauseEffect()
    {
        _timer.Tick += (_, _) => { _timer.Stop(); Refresh(); };
        Loaded += (_, _) =>
        {
            DependencyObject? at = this;
            while (at is not null and not ScrollViewer) at = VisualTreeHelper.GetParent(at);
            _scroll = at as ScrollViewer;
            if (_scroll is not null) _scroll.ScrollChanged += OnScrolled;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            if (_scroll is not null) _scroll.ScrollChanged -= OnScrolled;
            _scroll = null;
            _timer.Stop();
        };
        ContextMenuOpening += OnMenuOpening;
    }

    public CauseEffectMatrix? Matrix { get => (CauseEffectMatrix?)GetValue(MatrixProperty); set => SetValue(MatrixProperty, value); }
    /// <summary>The room for the names of the causes.</summary>
    public double CauseWidth { get => (double)GetValue(CauseWidthProperty); set => SetValue(CauseWidthProperty, value); }
    /// <summary>The room for the names of the effects, which stand upright.</summary>
    public double EffectHeight { get => (double)GetValue(EffectHeightProperty); set => SetValue(EffectHeightProperty, value); }
    public double CellWidth { get => (double)GetValue(CellWidthProperty); set => SetValue(CellWidthProperty, value); }
    public double CellHeight { get => (double)GetValue(CellHeightProperty); set => SetValue(CellHeightProperty, value); }
    public CauseEffectItem? SelectedCause { get => (CauseEffectItem?)GetValue(SelectedCauseProperty); set => SetValue(SelectedCauseProperty, value); }
    public CauseEffectItem? SelectedEffect { get => (CauseEffectItem?)GetValue(SelectedEffectProperty); set => SetValue(SelectedEffectProperty, value); }
    /// <summary>Lets the user add and remove links, with Space or the right-click menu.</summary>
    public bool AllowEdit { get => (bool)GetValue(AllowEditProperty); set => SetValue(AllowEditProperty, value); }
    /// <summary>Lets the user note what a test showed, with + and - or the right-click menu.</summary>
    public bool AllowTest { get => (bool)GetValue(AllowTestProperty); set => SetValue(AllowTestProperty, value); }
    /// <summary>The name that is noted with a test.</summary>
    public string? Tester { get => (string?)GetValue(TesterProperty); set => SetValue(TesterProperty, value); }

    public CauseEffectLink? SelectedLink => SelectedCause is { } cause && SelectedEffect is { } effect ? Matrix?[cause, effect] : null;

    /// <summary>After a double click on a field, or Enter. The app can ask for the letters and the delay there.</summary>
    public event EventHandler<CauseEffectEventArgs>? FieldActivated;

    public override string Description
    {
        get
        {
            if (Matrix is not { } matrix || matrix.Causes.Count == 0) return UiTexts.Get("No data");
            var chosen = SelectedLink?.Description ?? (SelectedCause is { } c && SelectedEffect is { } e ? $"{c.Title} → {e.Title}: {UiTexts.Get("No link")}" : "");
            return chosen.Length == 0 ? matrix.Summary : $"{matrix.Summary}. {chosen}";
        }
    }

    private double LabelHeight => string.IsNullOrEmpty(Label) ? 0 : FontSize * 1.5 + 4;
    private double Top => LabelHeight + SmallSize * 1.4 + 6;
    protected override Size NaturalSize => new(CauseWidth + (Matrix?.Effects.Count ?? 0) * CellWidth + 1, Top + EffectHeight + (Matrix?.Causes.Count ?? 0) * CellHeight + 1);

    private void OnMatrix(CauseEffectMatrix? old)
    {
        // Weak, because the table can outlive this.
        if (old is not null) WeakEventManager<CauseEffectMatrix, EventArgs>.RemoveHandler(old, nameof(CauseEffectMatrix.Changed), OnChanged);
        if (Matrix is not null) WeakEventManager<CauseEffectMatrix, EventArgs>.AddHandler(Matrix, nameof(CauseEffectMatrix.Changed), OnChanged);
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();
    private void OnScrolled(object sender, ScrollChangedEventArgs e) => InvalidateVisual();

    private void Refresh()
    {
        if (SelectedCause is { } cause && Matrix?.Causes.Contains(cause) != true) SetCurrentValue(SelectedCauseProperty, null);
        if (SelectedEffect is { } effect && Matrix?.Effects.Contains(effect) != true) SetCurrentValue(SelectedEffectProperty, null);
        _timer.Stop();
        if (IsLoaded && Matrix?.NextLook is { } wait)
        {
            _timer.Interval = wait + TimeSpan.FromMilliseconds(20);
            _timer.Start();
        }
        InvalidateMeasure();
        InvalidateVisual();
        TellWords();
    }

    private void TellWords()
    {
        var last = _lastWords;
        _lastWords = Description;
        RaiseDescriptionChanged(last);
    }

    // ---- Drawing ----

    /// <summary>How far the names have moved to stay in view.</summary>
    private Vector Shift
    {
        get
        {
            if (_scroll is null || !_scroll.IsAncestorOf(this)) return default;
            var at = _scroll.TranslatePoint(new Point(_scroll.Padding.Left, _scroll.Padding.Top), this);
            return new(Math.Clamp(at.X, 0, Math.Max(ActualWidth - CauseWidth, 0)), Math.Clamp(at.Y, 0, Math.Max(ActualHeight - Top - EffectHeight, 0)));
        }
    }

    internal Rect FieldOf(int cause, int effect) => new(CauseWidth + effect * CellWidth, Top + EffectHeight + cause * CellHeight, CellWidth, CellHeight);

    protected override void Draw(DrawingContext context, Size size)
    {
        if (Matrix is not { } matrix || matrix.Causes.Count == 0 || matrix.Effects.Count == 0)
        {
            if (!string.IsNullOrEmpty(Label)) context.DrawText(Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width), new Point());
            context.DrawText(Text(UiTexts.Get("No data"), SmallSize, SecondaryBrush), new Point(0, LabelHeight));
            return;
        }
        var shift = Shift;
        double left = CauseWidth, top = Top + EffectHeight;
        var missing = matrix.Missing.ToHashSet();
        var line = new Pen(LineBrush, 0.5);
        // The names are drawn over the fields that moved below them, so their ground may not let them through.
        var ground = Background is SolidColorBrush { Color.A: 255 } solid ? solid : TryFindResource("Ui.Brush.Surface") as Brush ?? Brushes.White;
        var active = new SolidColorBrush((AccentBrush as SolidColorBrush)?.Color ?? System.Windows.Media.Colors.SteelBlue) { Opacity = 0.16 };
        int row = SelectedCause is null ? -1 : matrix.Causes.IndexOf(SelectedCause), column = SelectedEffect is null ? -1 : matrix.Effects.IndexOf(SelectedEffect);
        double right = left + matrix.Effects.Count * CellWidth, bottom = top + matrix.Causes.Count * CellHeight;

        for (var r = 0; r < matrix.Causes.Count; r++)
        {
            if (matrix.Causes[r].IsActive == true) context.DrawRectangle(active, null, new Rect(left, top + r * CellHeight, right - left, CellHeight));
            for (var c = 0; c < matrix.Effects.Count; c++)
                if (matrix[matrix.Causes[r], matrix.Effects[c]] is { } link) DrawLink(context, FieldOf(r, c), link, missing.Contains(link));
        }
        for (var r = 0; r <= matrix.Causes.Count; r++) Line(new Point(left, top + r * CellHeight), new Point(right, top + r * CellHeight));
        for (var c = 0; c <= matrix.Effects.Count; c++) Line(new Point(left + c * CellWidth, top), new Point(left + c * CellWidth, bottom));
        if (row >= 0 && column >= 0) context.DrawRectangle(null, new Pen(Foreground, 2), Rect.Inflate(FieldOf(row, column), -1, -1));

        // Names of the causes
        context.PushTransform(new TranslateTransform(shift.X, 0));
        context.DrawRectangle(ground, null, new Rect(0, top, left, bottom - top));
        for (var r = 0; r < matrix.Causes.Count; r++)
        {
            var (item, y) = (matrix.Causes[r], top + r * CellHeight);
            if (item.IsActive == true) context.DrawRectangle(active, null, new Rect(0, y, left, CellHeight));
            DrawItem(context, item, new Point(10, y + CellHeight / 2), left - 16, r == row, false);
            Line(new Point(0, y), new Point(left, y));
        }
        Line(new Point(0, bottom), new Point(left, bottom));
        Line(new Point(left, top), new Point(left, bottom));
        context.Pop();

        // Names of the effects, read from below
        context.PushTransform(new TranslateTransform(0, shift.Y));
        context.DrawRectangle(ground, null, new Rect(left, 0, Math.Max(size.Width - left, 0), top));
        for (var c = 0; c < matrix.Effects.Count; c++)
        {
            var (item, x) = (matrix.Effects[c], left + c * CellWidth);
            var isMissing = missing.Any(l => l.Effect == item);
            if (item.IsActive == true) context.DrawRectangle(active, null, new Rect(x, Top, CellWidth, EffectHeight));
            context.PushTransform(new RotateTransform(-90, x + CellWidth / 2, top - 10));
            DrawItem(context, item, new Point(x + CellWidth / 2, top - 10), EffectHeight - 16, c == column, isMissing);
            context.Pop();
            Line(new Point(x, Top), new Point(x, top));
        }
        Line(new Point(right, Top), new Point(right, top));
        Line(new Point(left, top), new Point(right, top));
        context.Pop();

        // The corner stays in both directions.
        context.PushTransform(new TranslateTransform(shift.X, shift.Y));
        context.DrawRectangle(ground, null, new Rect(0, 0, left, top));
        context.DrawRectangle(ground, null, new Rect(0, 0, Math.Max(size.Width - shift.X, 0), Top));
        var room = Math.Max(Math.Min(size.Width, _scroll?.ViewportWidth ?? size.Width), 20);
        if (!string.IsNullOrEmpty(Label)) context.DrawText(Text(Label, FontSize, Foreground, bold: true, maxWidth: room), new Point());
        var tone = missing.Count > 0 || matrix.Links.Any(l => l.Result == TestResult.Failed) ? Tone.Danger : matrix.Links.Count > 0 && matrix.Links.All(l => l.Result == TestResult.Passed) ? Tone.Success : Tone.Neutral;
        DrawState(context, tone, matrix.Summary, new Point(0, LabelHeight), room);
        Line(new Point(0, top), new Point(left, top));
        Line(new Point(left, Top), new Point(left, top));
        context.Pop();

        void Line(Point from, Point to) => context.DrawLine(line, from, to);
    }

    /// <summary>A mark for the live state and the name. The mark is full when it is active, and has a cross when it did not come.</summary>
    private void DrawItem(DrawingContext context, CauseEffectItem item, Point at, double room, bool isSelected, bool isMissing)
    {
        var x = at.X;
        if (item.IsActive is { } isActive)
        {
            var center = new Point(x + 4, at.Y);
            if (isMissing) Cross(context, center, 4, DangerBrush);
            else context.DrawEllipse(isActive ? AccentBrush : null, new Pen(isActive ? AccentBrush : SecondaryBrush, 1.5), center, 4, 4);
            x += 14;
        }
        if (!string.IsNullOrEmpty(item.Tag))
        {
            var tag = Text(item.Tag, SmallSize, SecondaryBrush, bold: true, maxWidth: room / 2);
            context.DrawText(tag, new Point(x, at.Y - tag.Height / 2));
            x += tag.Width + 6;
        }
        var name = Text(item.Name, FontSize, isMissing ? DangerBrush : Foreground, bold: isSelected || isMissing, maxWidth: Math.Max(room - (x - at.X), 10));
        context.DrawText(name, new Point(x, at.Y - name.Height / 2));
    }

    private void DrawLink(DrawingContext context, Rect field, CauseEffectLink link, bool isMissing)
    {
        if (isMissing) context.DrawRectangle(null, new Pen(DangerBrush, 2), Rect.Inflate(field, -2, -2));
        var text = Text(link.Action, FontSize, isMissing ? DangerBrush : Foreground, bold: true, maxWidth: field.Width - 14);
        context.DrawText(text, new Point(field.X + (field.Width - text.Width) / 2 - (link.Result == TestResult.Open ? 0 : 5), field.Y + (field.Height - text.Height) / 2));
        if (link.Delay > TimeSpan.Zero) context.DrawEllipse(SecondaryBrush, null, new Point(field.X + 5, field.Y + 5), 1.5, 1.5);
        var corner = new Point(field.Right - 9, field.Y + field.Height / 2);
        if (link.Result == TestResult.Failed) Cross(context, corner, 3.5, DangerBrush);
        else if (link.Result == TestResult.Passed)
        {
            var pen = new Pen(SuccessBrush, 2);
            context.DrawLine(pen, new Point(corner.X - 4, corner.Y), new Point(corner.X - 1, corner.Y + 3));
            context.DrawLine(pen, new Point(corner.X - 1, corner.Y + 3), new Point(corner.X + 4, corner.Y - 4));
        }
    }

    private static void Cross(DrawingContext context, Point at, double half, Brush? brush)
    {
        var pen = new Pen(brush, 2);
        context.DrawLine(pen, new Point(at.X - half, at.Y - half), new Point(at.X + half, at.Y + half));
        context.DrawLine(pen, new Point(at.X - half, at.Y + half), new Point(at.X + half, at.Y - half));
    }

    // ---- Mouse and keys ----

    /// <summary>The field at a place. Null for the names, also where they cover a field.</summary>
    internal (int Cause, int Effect)? FieldAt(Point at)
    {
        if (Matrix is not { } matrix || at.X < CauseWidth + Shift.X || at.Y < Top + EffectHeight + Shift.Y) return null;
        int r = (int)((at.Y - Top - EffectHeight) / CellHeight), c = (int)((at.X - CauseWidth) / CellWidth);
        return r < matrix.Causes.Count && c < matrix.Effects.Count ? (r, c) : null;
    }

    internal void Select(int cause, int effect)
    {
        if (Matrix is not { Causes.Count: > 0, Effects.Count: > 0 } matrix) return;
        (cause, effect) = (Math.Clamp(cause, 0, matrix.Causes.Count - 1), Math.Clamp(effect, 0, matrix.Effects.Count - 1));
        SetCurrentValue(SelectedCauseProperty, matrix.Causes[cause]);
        SetCurrentValue(SelectedEffectProperty, matrix.Effects[effect]);
        TellWords();
        // With the names, as they cover what is at the edge.
        var field = FieldOf(cause, effect);
        BringIntoView(new Rect(field.X - CauseWidth, field.Y - Top - EffectHeight, field.Width + CauseWidth, field.Height + Top + EffectHeight));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var words = FieldAt(e.GetPosition(this)) is { } f && Matrix is { } m && m[m.Causes[f.Cause], m.Effects[f.Effect]] is { } link ? link.Description : null;
        if (!Equals(ToolTip, words)) SetCurrentValue(ToolTipProperty, words);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.ChangedButton is not (MouseButton.Left or MouseButton.Right) || FieldAt(e.GetPosition(this)) is not { } field) return;
        Select(field.Cause, field.Effect);
        if (e is { ChangedButton: MouseButton.Left, ClickCount: 2 }) Activate();
        if (e.ChangedButton == MouseButton.Left) e.Handled = true;
    }

    private void Activate()
    {
        if (SelectedCause is { } cause && SelectedEffect is { } effect) FieldActivated?.Invoke(this, new(cause, effect, SelectedLink));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Matrix is not { Causes.Count: > 0, Effects.Count: > 0 } matrix) return;
        int r = SelectedCause is null ? -1 : matrix.Causes.IndexOf(SelectedCause), c = SelectedEffect is null ? -1 : matrix.Effects.IndexOf(SelectedEffect);
        var hasNone = r < 0 || c < 0;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left or Key.Right or Key.Up or Key.Down when hasNone: Select(0, 0); break;
            case Key.Left: Select(r, c - 1); break;
            case Key.Right: Select(r, c + 1); break;
            case Key.Up: Select(r - 1, c); break;
            case Key.Down: Select(r + 1, c); break;
            case Key.Home: Select(Math.Max(r, 0), 0); break;
            case Key.End: Select(Math.Max(r, 0), matrix.Effects.Count - 1); break;
            case Key.Enter when !hasNone: Activate(); break;
            case Key.Space when AllowEdit && !hasNone: ToggleLink(); break;
            case Key.Add or Key.OemPlus when AllowTest && SelectedLink is not null: Note(TestResult.Passed); break;
            case Key.Subtract or Key.OemMinus when AllowTest && SelectedLink is not null: Note(TestResult.Failed); break;
            default: e.Handled = false; break;
        }
    }

    private void ToggleLink()
    {
        if (Matrix is not { } matrix || SelectedCause is not { } cause || SelectedEffect is not { } effect) return;
        if (!matrix.Unlink(cause, effect)) matrix.Link(cause, effect);
    }

    private void Note(TestResult result) => SelectedLink?.SetResult(result, Tester);

    private void OnMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (CreateMenu() is not { } menu) return;
        (menu.PlacementTarget, menu.Placement) = (this, e.CursorLeft < 0 ? PlacementMode.Center : PlacementMode.MousePoint); // -1 is from the keyboard
        menu.IsOpen = true;
        e.Handled = true;
    }

    /// <summary>For the selected field. Null when there is nothing to choose.</summary>
    internal ContextMenu? CreateMenu()
    {
        if (SelectedCause is null || SelectedEffect is null) return null;
        var menu = new ContextMenu();
        var link = SelectedLink;
        if (AllowTest && link is not null)
        {
            Add(UiTexts.Get("Passed"), () => Note(TestResult.Passed));
            Add(UiTexts.Get("Failed"), () => Note(TestResult.Failed));
            if (link.Result != TestResult.Open) Add(UiTexts.Get("Not tested"), () => Note(TestResult.Open));
        }
        if (AllowEdit)
        {
            if (menu.Items.Count > 0) menu.Items.Add(new Separator());
            Add(link is null ? UiTexts.Get("Add link") : UiTexts.Get("Remove link"), ToggleLink);
        }
        return menu.Items.Count == 0 ? null : menu;

        void Add(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
    }
}
