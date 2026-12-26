using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;
using UILibrary.Wpf.Barcodes;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Table;

/// <summary>Right-aligned number column. The display uses the binding's StringFormat; editing uses the plain number.</summary>
public class UiNumberColumn : DataGridTextColumn
{
    public UiNumberColumn() => UiColumn.SetAlignment(this, HorizontalAlignment.Right);

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var element = base.GenerateElement(cell, dataItem);
        if (element is TextBlock text)
        {
            text.TextAlignment = TextAlignment.Right;
            Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
        }
        return element;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
    {
        var element = base.GenerateEditingElement(cell, dataItem);
        if (element is TextBox box)
        {
            box.TextAlignment = TextAlignment.Right;
            // "$1,200.00" would not convert back to a number, so drop the format while editing.
            if (Binding is Binding { StringFormat: not null } source)
                box.SetBinding(TextBox.TextProperty, WithoutFormat(source));
        }
        return element;
    }

    internal static Binding WithoutFormat(Binding source)
    {
        var copy = new Binding
        {
            Path = source.Path, Mode = source.Mode, Converter = source.Converter,
            ConverterParameter = source.ConverterParameter, ConverterCulture = source.ConverterCulture,
            UpdateSourceTrigger = source.UpdateSourceTrigger, TargetNullValue = source.TargetNullValue,
            ValidatesOnDataErrors = source.ValidatesOnDataErrors, ValidatesOnExceptions = source.ValidatesOnExceptions,
            ValidatesOnNotifyDataErrors = source.ValidatesOnNotifyDataErrors,
        };
        foreach (var rule in source.ValidationRules) copy.ValidationRules.Add(rule);
        return copy;
    }
}

/// <summary>Maps a cell value to a badge tone.</summary>
public class StatusRule
{
    /// <summary>Compared with the cell value's text, ignoring case.</summary>
    public string Value { get; set; } = "";
    public Tone Tone { get; set; }
}

/// <summary>Read-only column that shows the value as a colored badge.</summary>
[ContentProperty(nameof(Rules))]
public class UiStatusColumn : DataGridBoundColumn
{
    public UiStatusColumn() => IsReadOnly = true;

    public Collection<StatusRule> Rules { get; } = [];

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var badge = new UiBadge
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (Binding is Binding binding)
        {
            badge.SetBinding(ContentControl.ContentProperty, binding);
            badge.SetBinding(UiBadge.ToneProperty,
                new Binding { Path = binding.Path, Mode = BindingMode.OneWay, Converter = new ToneConverter(Rules) });
            badge.SetBinding(UIElement.VisibilityProperty, new Binding { Path = binding.Path, Mode = BindingMode.OneWay, Converter = _whenFilled });
        }
        return badge;
    }

    private static readonly FilledConverter _whenFilled = new();

    /// <summary>Without words there is no badge.</summary>
    private sealed class FilledConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => string.IsNullOrEmpty(value?.ToString()) ? Visibility.Collapsed : Visibility.Visible;
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) =>
        GenerateElement(cell, dataItem);

    private sealed class ToneConverter(Collection<StatusRule> rules) : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            rules.FirstOrDefault(r => string.Equals(r.Value, value?.ToString(), StringComparison.OrdinalIgnoreCase))?.Tone
            ?? Tone.Neutral;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

/// <summary>Read-only column that shows a number as a data bar with its text beside it.</summary>
public class UiProgressColumn : DataGridBoundColumn
{
    public UiProgressColumn() => IsReadOnly = true;

    public double Minimum { get; set; }
    public double Maximum { get; set; } = 100;

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var text = new TextBlock
        {
            Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
        DockPanel.SetDock(text, Dock.Right);
        var bar = new ProgressBar
        {
            Minimum = Minimum, Maximum = Maximum, VerticalAlignment = VerticalAlignment.Center, Focusable = false,
        };
        if (Binding is Binding binding)
        {
            text.SetBinding(TextBlock.TextProperty, binding);
            bar.SetBinding(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
                new Binding { Path = binding.Path, Mode = BindingMode.OneWay, Converter = binding.Converter });
        }
        return new DockPanel { Children = { text, bar } };
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) =>
        GenerateElement(cell, dataItem);
}

/// <summary>Read-only column that shows the value as a <see cref="UiBarcode"/>. Search, filters and exports use its text.</summary>
public class UiBarcodeColumn : DataGridBoundColumn
{
    public UiBarcodeColumn() => IsReadOnly = true;

    public BarcodeKind Kind { get; set; }
    /// <summary>How much of a QR code may be damaged.</summary>
    public QrCorrection Correction { get; set; } = QrCorrection.Medium;
    /// <summary>Width of the narrowest bar or one small square, in 1/96 inch. The code gets smaller when the column is narrow.</summary>
    public double ModuleSize { get; set; } = 2;
    /// <summary>Height of bars, without the text below them.</summary>
    public double BarHeight { get; set; } = 28;
    /// <summary>Writes the text below bars.</summary>
    public bool ShowText { get; set; } = true;

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var code = new UiBarcode
        {
            Kind = Kind, Correction = Correction, ModuleSize = ModuleSize, BarHeight = BarHeight, ShowText = ShowText,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2),
        };
        if (Binding is { } binding) code.SetBinding(UiBarcode.ValueProperty, binding);
        return code;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) =>
        GenerateElement(cell, dataItem);
}

/// <summary>
/// Read-only column with a <see cref="UiSparkline"/> of the numbers in a list of each row. It has no search, filter or total, and cannot sort unless SortMemberPath and
/// CanUserSort are set. Copies and exports leave it out, unless ClipboardContentBinding gives them a value.
/// </summary>
public class UiSparklineColumn : DataGridBoundColumn
{
    public UiSparklineColumn() => (IsReadOnly, CanUserSort) = (true, false);

    public SparklineKind Kind { get; set; }
    /// <summary>The value at the lower edge in every row. NaN, the default, fits each row to its own data.</summary>
    public double Minimum { get; set; } = double.NaN;
    /// <summary>The value at the upper edge in every row. NaN, the default, fits each row to its own data.</summary>
    public double Maximum { get; set; } = double.NaN;
    /// <summary>Start of the normal range, drawn as a band. NaN means no lower end.</summary>
    public double NormalFrom { get; set; } = double.NaN;
    /// <summary>End of the normal range. NaN means no upper end.</summary>
    public double NormalTo { get; set; } = double.NaN;
    public bool ShowExtremes { get; set; }
    /// <summary>Unit in the tooltip and for screen readers.</summary>
    public string? Unit { get; set; }
    /// <summary>Number format in the tooltip and for screen readers.</summary>
    public string Format { get; set; } = "0.##";

    // The base would give the list itself, which is no text.
    public override BindingBase? ClipboardContentBinding { get; set; }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var line = new UiSparkline
        {
            Kind = Kind, Minimum = Minimum, Maximum = Maximum, NormalFrom = NormalFrom, NormalTo = NormalTo, ShowExtremes = ShowExtremes, Unit = Unit, Format = Format,
            Label = Header as string, Background = System.Windows.Media.Brushes.Transparent, Height = 24, VerticalAlignment = VerticalAlignment.Center,
        };
        if (Binding is { } binding) line.SetBinding(UiSparkline.ValuesProperty, binding);
        return line;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) =>
        GenerateElement(cell, dataItem);
}
