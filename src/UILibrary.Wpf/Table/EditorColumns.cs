using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Diagrams;

namespace UILibrary.Wpf.Table;

/// <summary>A column whose cells do something when Space is pressed, without an editor.</summary>
internal interface IPressColumn
{
    void Press(DataGridCell cell);
}

/// <summary>What the editor columns share: text that shows the value, and a field that edits it.</summary>
public abstract class UiEditorColumn : DataGridBoundColumn
{
    private protected CultureInfo Culture => DataGridOwner?.Language.GetSpecificCulture() ?? CultureInfo.CurrentCulture;

    private protected TextBlock CreateText()
    {
        var text = new TextBlock();
        if (ElementStyle is { } style) text.Style = style;
        else text.SetResourceReference(FrameworkElement.StyleProperty, "Ui.Table.Text");
        return text;
    }

    private protected T Place<T>(T field) where T : Control
    {
        // Lines the text of the field up with that of the cell.
        (field.Margin, field.VerticalAlignment) = (new Thickness(-10, 1, -10, 1), VerticalAlignment.Center);
        AutomationProperties.SetName(field, Header?.ToString() ?? "");
        if (EditingElementStyle is { } style) field.Style = style;
        return field;
    }

    /// <summary>The binding for a field, which must not get the format of the text.</summary>
    private protected void Bind(FrameworkElement field, DependencyProperty property, IValueConverter? converter = null)
    {
        if (Binding is not Binding source)
        {
            if (Binding is not null) field.SetBinding(property, Binding);
            return;
        }
        var binding = UiNumberColumn.WithoutFormat(source);
        binding.Converter ??= converter;
        field.SetBinding(property, binding);
    }

    private protected static bool OpensList(RoutedEventArgs e) => e is MouseButtonEventArgs || IsOpenKey(e as KeyEventArgs);

    internal static bool IsOpenKey(KeyEventArgs? e) => e is { Key: Key.F4 } or { Key: Key.System, SystemKey: Key.Down or Key.Up };

    /// <summary>Puts the focus into a field, and starts it with what was typed on the cell.</summary>
    private protected static void Start(Control field, TextBox? text, RoutedEventArgs e)
    {
        if (text is null)
        {
            field.Focus();
            return;
        }
        text.Focus();
        if (e is TextCompositionEventArgs { Text: { Length: > 0 } typed })
        {
            text.Text = typed;
            text.CaretIndex = typed.Length;
        }
        else text.SelectAll();
    }
}

/// <summary>
/// Column with a choice from a list. Without <see cref="ItemsSource"/>, a property of an enum type offers its values. Search, filters, copies and exports use the text of the
/// choice, also where the row holds only its key.
/// </summary>
public class UiComboColumn : UiEditorColumn, ITextColumn
{
    private ChoiceLookup? _lookup;

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(UiComboColumn), new PropertyMetadata(null, (d, e) => ((UiComboColumn)d).OnItemsSourceChanged(e)));

    /// <summary>The choices. A column has no data context, so set this in code or bind it to a resource.</summary>
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    /// <summary>Property of a choice to show. Without it, the text of the choice itself.</summary>
    public string? DisplayMemberPath { get; set; }
    /// <summary>Property of a choice that the row holds. Without it, the row holds the choice itself.</summary>
    public string? SelectedValuePath { get; set; }

    private ChoiceLookup? Lookup => ItemsSource is null ? null : _lookup ??= new ChoiceLookup(ItemsSource, DisplayMemberPath, SelectedValuePath, Culture);

    bool ITextColumn.HasOwnText => true;

    string ITextColumn.TextOf(object? value, CultureInfo culture) => TextOf(value);

    private string TextOf(object? value) => value is null ? "" : Lookup?.TextOf(value) ?? Convert.ToString(value, Culture) ?? "";

    bool ITextColumn.TryParse(string text, Type type, CultureInfo culture, out object? value)
    {
        if (Lookup is { } lookup) return lookup.TryFind(text.Trim(), out value) || lookup.TryFind(text, out value);
        return CellEditor.TryConvert(text, Nullable.GetUnderlyingType(type) ?? type, null, culture, out value);
    }

    public override object OnCopyingCellClipboardContent(object item) =>
        ClipboardContentBinding == Binding && CellReader.For(this, Culture) is { } reader ? reader.Text(item) : base.OnCopyingCellClipboardContent(item);

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var text = CreateText();
        if (Binding is Binding { Path: { } path } source)
            text.SetBinding(TextBlock.TextProperty, new Binding { Path = path, Mode = BindingMode.OneWay, Converter = new TextConverter(TextOf, source) });
        return text;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
    {
        var field = Place(new UiComboField { DisplayMemberPath = DisplayMemberPath ?? "", SelectedValuePath = SelectedValuePath ?? "", IsSynchronizedWithCurrentItem = false });
        var editor = CellEditor.For(this, Culture, always: true);
        var value = editor?.Get(dataItem);
        if (ItemsSource is { } items)
            // A value from before the list changed stays there to choose.
            field.ItemsSource = value is not null && string.IsNullOrEmpty(SelectedValuePath) && Lookup?.Has(value) == false ? items.Cast<object>().Prepend(value).ToList() : items;
        else if (editor?.TypeOf(dataItem) is { } type && (Nullable.GetUnderlyingType(type) ?? type) is { IsEnum: true } choices) field.ItemsSource = Enum.GetValues(choices);
        Bind(field, Selector.SelectedValueProperty);
        return field;
    }

    protected override object? PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
    {
        if (editingElement is not ComboBox field) return null;
        var old = field.SelectedValue;
        field.Focus();
        if (editingEventArgs is TextCompositionEventArgs { Text: { Length: > 0 } typed })
        {
            var display = string.IsNullOrEmpty(DisplayMemberPath) ? null : CellReader.At(DisplayMemberPath, Culture);
            var match = field.Items.Cast<object>().FirstOrDefault(i => (display?.Text(i) ?? Convert.ToString(i, Culture) ?? "").StartsWith(typed, StringComparison.CurrentCultureIgnoreCase));
            if (match is not null) field.SelectedItem = match;
        }
        else if (OpensList(editingEventArgs))
            // The click that opened the editor is not over yet, and would close the list.
            field.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (field.IsKeyboardFocusWithin) field.IsDropDownOpen = true; });
        return old;
    }

    private void OnItemsSourceChanged(DependencyPropertyChangedEventArgs e)
    {
        // Weak, so that a list that outlives the window does not keep the column.
        if (e.OldValue is INotifyCollectionChanged before) CollectionChangedEventManager.RemoveHandler(before, OnItemsChanged);
        if (e.NewValue is INotifyCollectionChanged after) CollectionChangedEventManager.AddHandler(after, OnItemsChanged);
        OnItemsChanged(null, null);
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs? e)
    {
        _lookup = null;
        NotifyPropertyChanged(nameof(ItemsSource));
        (DataGridOwner as UiTable)?.OnChoicesChanged();
    }

    protected override void RefreshCellContent(FrameworkElement element, string propertyName)
    {
        if (propertyName != nameof(ItemsSource)) base.RefreshCellContent(element, propertyName);
        else if (element is DataGridCell { Content: TextBlock text }) text.GetBindingExpression(TextBlock.TextProperty)?.UpdateTarget();
    }

    private sealed class TextConverter(Func<object?, string> text, Binding source) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            text(source.Converter is { } converter ? converter.Convert(value, typeof(object), source.ConverterParameter, culture) : value);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}

/// <summary>Text column that suggests values while the user types, such as part numbers. See <see cref="UiSuggestField"/>.</summary>
public class UiSuggestColumn : DataGridTextColumn, ITextColumn
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(UiSuggestColumn), new PropertyMetadata(null));

    /// <summary>Texts, or objects that the members below read. A column has no data context, so set this in code or bind it to a resource.</summary>
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    /// <summary>Property of the items to show. Without it, the text of the item itself.</summary>
    public string? DisplayMember { get; set; }
    /// <summary>Property to show in a muted color at the right, such as a description.</summary>
    public string? DetailMember { get; set; }
    /// <summary>Property that goes into the cell, where that is not what the list shows.</summary>
    public string? TextMember { get; set; }
    /// <summary>Takes no other text than that of an item. Pasted text has to be in the list too.</summary>
    public bool OnlyFromList { get; set; }

    bool ITextColumn.HasOwnText => false;

    string ITextColumn.TextOf(object? value, CultureInfo culture) => Convert.ToString(value, culture) ?? "";

    bool ITextColumn.TryParse(string text, Type type, CultureInfo culture, out object? value)
    {
        value = null;
        if (OnlyFromList && text != "")
        {
            var reader = (TextMember ?? DisplayMember) is { Length: > 0 } path ? CellReader.At(path, culture) : null;
            var texts = (ItemsSource ?? Array.Empty<object>()).Cast<object?>().OfType<object>().Select(i => reader?.Text(i) ?? i.ToString() ?? "");
            if (texts.FirstOrDefault(t => string.Equals(t, text.Trim(), StringComparison.CurrentCultureIgnoreCase)) is not { } found) return false;
            text = found;
        }
        return CellEditor.TryConvert(text, Nullable.GetUnderlyingType(type) ?? type, (Binding as Binding)?.StringFormat, culture, out value);
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
    {
        var field = new UiSuggestField
        {
            ItemsSource = ItemsSource, DisplayMember = DisplayMember, DetailMember = DetailMember, TextMember = TextMember, OnlyFromList = OnlyFromList,
            Margin = new Thickness(-10, 1, -10, 1), VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(field, Header?.ToString() ?? "");
        if (Binding is Binding source) field.SetBinding(TextBox.TextProperty, UiNumberColumn.WithoutFormat(source));
        else if (Binding is not null) field.SetBinding(TextBox.TextProperty, Binding);
        return field;
    }

    protected override object? PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
    {
        var old = base.PrepareCellForEdit(editingElement, editingEventArgs);
        if (editingElement is UiSuggestField field)
        {
            if (editingEventArgs is TextCompositionEventArgs) field.Suggest(); // text that is set opens no list
            else if (UiEditorColumn.IsOpenKey(editingEventArgs as KeyEventArgs)) field.IsDropDownOpen = true;
        }
        return old;
    }

    protected override bool CommitCellEdit(FrameworkElement editingElement)
    {
        (editingElement as UiSuggestField)?.Commit();
        return base.CommitCellEdit(editingElement);
    }
}

/// <summary>Column for a date, with a calendar. Works with DateTime and DateOnly. Shows the short date unless the binding has a StringFormat.</summary>
public class UiDateColumn : UiEditorColumn
{
    public override BindingBase Binding
    {
        get => base.Binding;
        set
        {
            if (value is Binding { StringFormat: null, Converter: null } binding) binding.StringFormat = "d";
            base.Binding = value;
        }
    }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var text = CreateText();
        if (Binding is not null) text.SetBinding(TextBlock.TextProperty, Binding);
        return text;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
    {
        var field = Place(new UiDateField());
        if (DataGridOwner is { } owner) field.Language = owner.Language;
        Bind(field, DatePicker.SelectedDateProperty, new DateConverter());
        return field;
    }

    private static DatePickerTextBox? TextOf(FrameworkElement field) => (field as Control)?.Template?.FindName("PART_TextBox", field) as DatePickerTextBox;

    protected override object? PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
    {
        if (editingElement is not DatePicker field) return null;
        var old = field.SelectedDate;
        field.ApplyTemplate();
        Start(field, TextOf(field), editingEventArgs);
        if (IsOpenKey(editingEventArgs as KeyEventArgs)) field.IsDropDownOpen = true;
        return old;
    }

    protected override bool CommitCellEdit(FrameworkElement editingElement)
    {
        // The date field reads its text only when it loses the focus, which is after this.
        if (editingElement is DatePicker field && TextOf(field) is { } text)
        {
            if (string.IsNullOrWhiteSpace(text.Text)) field.SetCurrentValue(DatePicker.SelectedDateProperty, null);
            else if (DateTime.TryParse(text.Text, field.Language.GetSpecificCulture(), out var date) && date.Date != field.SelectedDate?.Date)
                field.SetCurrentValue(DatePicker.SelectedDateProperty, date);
        }
        return base.CommitCellEdit(editingElement);
    }

    private sealed class DateConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is DateOnly day ? day.ToDateTime(TimeOnly.MinValue) : value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is DateTime date && (Nullable.GetUnderlyingType(targetType) ?? targetType) == typeof(DateOnly) ? DateOnly.FromDateTime(date) : value;
    }
}

/// <summary>
/// Column for a color, shown as a swatch with its code. The property is a Color or a text such as #C81E1E. With <see cref="UseWireCodes"/> it is a text with a code of
/// <see cref="WireColors"/>, such as BK or GNYE.
/// </summary>
public class UiColorColumn : UiEditorColumn, ITextColumn
{
    /// <summary>Takes the wire colors of IEC 60757 instead of any color. Their names work in search and when pasting.</summary>
    public bool UseWireCodes { get; set; }

    bool ITextColumn.HasOwnText => true;

    string ITextColumn.TextOf(object? value, CultureInfo culture) => TextOf(value);

    private string TextOf(object? value) => value switch
    {
        null => "",
        Color color => $"#{color.R:X2}{color.G:X2}{color.B:X2}",
        string code when UseWireCodes && NameOf(code) is { } name => $"{code} {name}",
        _ => value.ToString() ?? "",
    };

    private static string? NameOf(string code) => WireColors.All.FirstOrDefault(c => c.Code == code)?.Name;

    bool ITextColumn.TryParse(string text, Type type, CultureInfo culture, out object? value)
    {
        value = null;
        text = text.Trim();
        if (UseWireCodes)
        {
            value = text == "" ? "" : WireColors.All.FirstOrDefault(c => new[] { c.Code, c.Name, $"{c.Code} {c.Name}" }.Contains(text, StringComparer.OrdinalIgnoreCase))?.Code;
            return value is not null;
        }
        if (text == "" && type == typeof(string)) value = "";
        else if (UiColorField.TryParse(text.Length == 9 && text.StartsWith("#FF", StringComparison.OrdinalIgnoreCase) ? "#" + text[3..] : text, out var color))
            value = type == typeof(string) ? TextOf(color) : color;
        return value is not null;
    }

    public override object OnCopyingCellClipboardContent(object item) =>
        ClipboardContentBinding == Binding && CellReader.For(this, Culture) is { } reader ? reader.Text(item) : base.OnCopyingCellClipboardContent(item);

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var swatch = new ColorSwatch { Margin = new Thickness(0, 0, 8, 0) };
        var text = CreateText();
        DockPanel.SetDock(swatch, Dock.Left);
        if (Binding is Binding { Path: { } path })
        {
            swatch.SetBinding(ColorSwatch.ValueProperty, new Binding { Path = path, Mode = BindingMode.OneWay });
            text.SetBinding(TextBlock.TextProperty, new Binding { Path = path, Mode = BindingMode.OneWay, Converter = new Converter(v => TextOf(v)) });
        }
        return new DockPanel { Children = { swatch, text } };
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
    {
        if (!UseWireCodes)
        {
            var field = Place(new UiColorField());
            Bind(field, UiColorField.ValueProperty, new ColorConverter());
            return field;
        }
        var choice = Place(new UiComboField { ItemsSource = WireColors.All, SelectedValuePath = nameof(WireColor.Code), ItemTemplate = ChoiceTemplate, IsSynchronizedWithCurrentItem = false });
        TextSearch.SetTextPath(choice, nameof(WireColor.Code));
        Bind(choice, Selector.SelectedValueProperty);
        return choice;
    }

    private static DataTemplate ChoiceTemplate { get; } = CreateTemplate();

    private static DataTemplate CreateTemplate()
    {
        var swatch = new FrameworkElementFactory(typeof(ColorSwatch));
        swatch.SetBinding(ColorSwatch.ValueProperty, new Binding(nameof(WireColor.Code)) { Mode = BindingMode.OneWay });
        swatch.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding { Mode = BindingMode.OneWay, Converter = new Converter(c => c is WireColor color ? $"{color.Code} {color.Name}" : "") });
        var line = new FrameworkElementFactory(typeof(StackPanel));
        line.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        line.AppendChild(swatch);
        line.AppendChild(text);
        var template = new DataTemplate(typeof(WireColor)) { VisualTree = line };
        template.Seal();
        return template;
    }

    protected override object? PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
    {
        if (editingElement is ComboBox choice)
        {
            var code = choice.SelectedValue;
            choice.Focus();
            if (editingEventArgs is TextCompositionEventArgs { Text: { Length: > 0 } typed })
                choice.SelectedItem = WireColors.All.FirstOrDefault(c => c.Code.StartsWith(typed, StringComparison.OrdinalIgnoreCase)) ?? choice.SelectedItem;
            else if (OpensList(editingEventArgs)) choice.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (choice.IsKeyboardFocusWithin) choice.IsDropDownOpen = true; });
            return code;
        }
        if (editingElement is not UiColorField field) return null;
        var old = field.Value;
        field.ApplyTemplate();
        Start(field, field.Template?.FindName("PART_Text", field) as TextBox, editingEventArgs);
        if (IsOpenKey(editingEventArgs as KeyEventArgs)) field.IsDropDownOpen = true;
        return old;
    }

    protected override bool CommitCellEdit(FrameworkElement editingElement)
    {
        (editingElement as UiColorField)?.Commit();
        return base.CommitCellEdit(editingElement);
    }

    private sealed class Converter(Func<object?, string> text) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => text(value);
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    private sealed class ColorConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string text ? UiColorField.TryParse(text, out var color) ? color : null : value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            targetType == typeof(string) ? value is Color c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : "" : value;
    }
}

/// <summary>A small square in a color, or in the one or two colors of a wire. Empty without a color.</summary>
internal sealed class ColorSwatch : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(object), typeof(ColorSwatch), new PropertyMetadata(null, (d, _) => ((ColorSwatch)d).Update()));
    private static readonly DependencyProperty FillProperty = Brush("Fill");
    private static readonly DependencyProperty StripeProperty = Brush("Stripe");
    private static readonly DependencyProperty LineProperty = Brush("Line");

    private static DependencyProperty Brush(string name) =>
        DependencyProperty.Register(name, typeof(Brush), typeof(ColorSwatch), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public ColorSwatch()
    {
        (Width, Height, VerticalAlignment, SnapsToDevicePixels) = (14, 14, VerticalAlignment.Center, true);
        SetResourceReference(LineProperty, "Ui.Brush.Border");
    }

    public object? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    private void Update()
    {
        ClearValue(FillProperty);
        ClearValue(StripeProperty);
        if (Value is Color color || Value is string text && UiColorField.TryParse(text, out color)) SetValue(FillProperty, UiColorField.BrushOf(color));
        else if (Value is string code && WireColors.All.Any(c => c.Code == code))
        {
            var parts = WireColors.StripeOf(code) ?? (code, code);
            SetResourceReference(FillProperty, "Ui.Brush.Wire." + parts.Base);
            SetResourceReference(StripeProperty, "Ui.Brush.Wire." + parts.Stripe);
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (GetValue(FillProperty) is not Brush fill) return;
        var box = new Rect(0.5, 0.5, Math.Max(0, ActualWidth - 1), Math.Max(0, ActualHeight - 1));
        drawingContext.DrawRoundedRectangle(fill, null, box, 2, 2);
        if (GetValue(StripeProperty) is Brush stripe) drawingContext.DrawRectangle(stripe, null, new Rect(box.X, box.Y + box.Height / 3, box.Width, box.Height / 3));
        drawingContext.DrawRoundedRectangle(null, new Pen((Brush?)GetValue(LineProperty), 1), box, 2, 2);
    }
}

/// <summary>Column with a switch for a yes or no. One click or Space turns it over, without opening an editor first.</summary>
public class UiToggleColumn : DataGridBoundColumn, IPressColumn
{
    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var toggle = new UiToggleSwitch { Focusable = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, Header?.ToString() ?? "");
        // A switch that nothing can change must not look as if it moved.
        toggle.SetBinding(UIElement.IsHitTestVisibleProperty, new Binding(nameof(DataGridCell.IsReadOnly)) { Source = cell, Converter = NotConverter.Instance });
        if (Binding is Binding { Path: { } path } source)
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding { Path = path, Mode = BindingMode.OneWay, Converter = source.Converter, ConverterParameter = source.ConverterParameter });
        toggle.SetBinding(UIElement.VisibilityProperty, RowOnlyConverter.Binding);
        toggle.Click += (_, _) => Write(toggle, toggle.IsChecked == true);
        return toggle;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => GenerateElement(cell, dataItem);

    void IPressColumn.Press(DataGridCell cell)
    {
        if (!cell.IsReadOnly && cell.Content is UiToggleSwitch toggle) Write(toggle, toggle.IsChecked != true);
    }

    private void Write(UiToggleSwitch toggle, bool value)
    {
        // Containers are used again for other rows, so the row is the one it has now.
        if (toggle.DataContext is not { } row) return;
        object? target = Binding is Binding { Converter: { } converter } source
            ? converter.ConvertBack(value, CellEditor.For(this, CultureInfo.CurrentCulture, always: true)?.TypeOf(row) ?? typeof(bool), source.ConverterParameter, CultureInfo.CurrentCulture) : value;
        if (DataGridOwner is UiTable table) table.SetCell(row, this, target);
        else CellEditor.For(this, CultureInfo.CurrentCulture)?.Set(row, target);
        // Shows what the row holds, also when it did not take the value.
        toggle.GetBindingExpression(ToggleButton.IsCheckedProperty)?.UpdateTarget();
    }

    private sealed class NotConverter : IValueConverter
    {
        public static NotConverter Instance { get; } = new();
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}

/// <summary>Hides what makes no sense in the empty row that adds a new one.</summary>
internal sealed class RowOnlyConverter : IValueConverter
{
    public static Binding Binding => new() { Converter = new RowOnlyConverter() };
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value == CollectionView.NewItemPlaceholder ? Visibility.Hidden : Visibility.Visible;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>The row whose button in a <see cref="UiButtonColumn"/> was pressed.</summary>
public sealed class UiRowEventArgs(object row) : EventArgs
{
    public object Row { get; } = row;
}

/// <summary>Column with a button in each row, for a click or Space. <see cref="Command"/> gets the row as its parameter. Reports and exports leave the column out.</summary>
[ContentProperty(nameof(Content))]
public class UiButtonColumn : DataGridColumn, IPressColumn, IToolColumn
{
    public UiButtonColumn() => (CanUserSort, IsReadOnly) = (false, true);

    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(UiButtonColumn), new PropertyMetadata(null));

    /// <summary>The caption.</summary>
    public string? Content { get; set; }
    /// <summary>An icon before the caption, or alone. See <see cref="Glyphs"/>.</summary>
    public string? Glyph { get; set; }
    /// <summary>Shown while the mouse rests on the button. Screen readers read it for a button with only an icon.</summary>
    public string? ToolTip { get; set; }
    /// <summary>Key of the style of the buttons.</summary>
    public string ButtonStyle { get; set; } = "Ui.Button.Ghost";
    /// <summary>Gets the row. Rows for which it cannot run have a dim button.</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public event EventHandler<UiRowEventArgs>? Click;

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var button = new Button
        {
            Content = Content, ToolTip = ToolTip, Focusable = false, MinHeight = 0, Height = 26, Margin = new Thickness(-6, 0, -6, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
        };
        button.SetResourceReference(FrameworkElement.StyleProperty, ButtonStyle);
        if (Glyph is not null) UiIcon.SetGlyph(button, Glyph);
        AutomationProperties.SetName(button, Content ?? ToolTip ?? Header?.ToString() ?? "");
        // The parameter first, or the command is asked about nothing.
        button.SetBinding(ButtonBase.CommandParameterProperty, new Binding());
        button.SetBinding(ButtonBase.CommandProperty, new Binding { Source = this, Path = new PropertyPath(CommandProperty) });
        button.Click += (_, _) => Click?.Invoke(this, new UiRowEventArgs(button.DataContext));
        button.SetBinding(UIElement.VisibilityProperty, RowOnlyConverter.Binding);
        return button;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => GenerateElement(cell, dataItem);

    void IPressColumn.Press(DataGridCell cell)
    {
        if (cell.Content is not Button { IsEnabled: true, IsVisible: true } button) return;
        var row = button.DataContext;
        Click?.Invoke(this, new UiRowEventArgs(row));
        if (Command is RoutedCommand routed) routed.Execute(row, button);
        else if (Command?.CanExecute(row) == true) Command.Execute(row);
    }
}
