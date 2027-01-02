using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UILibrary.Data;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.LiveData;

/// <summary>
/// Shows a point of a <see cref="PointSource"/> in a component by its name. Set <c>ui:Live.Source</c> once on a page, and
/// <c>ui:Live.Point="Suction pressure"</c> on each gauge, readout, lamp or text block in it.
/// </summary>
/// <remarks>A gauge also takes its label, unit and format from the point, unless they are set on it. Without a signal the component says so, and its tooltip gives the reason.</remarks>
public static class Live
{
    /// <summary>The source for this element and everything in it.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached("Source", typeof(PointSource), typeof(Live),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnChanged));
    /// <summary>Name of the point to show. For a gauge, readout, lamp or text block.</summary>
    public static readonly DependencyProperty PointProperty = DependencyProperty.RegisterAttached("Point", typeof(string), typeof(Live), new PropertyMetadata(null, OnChanged));

    public static PointSource? GetSource(DependencyObject element) => (PointSource?)element.GetValue(SourceProperty);
    public static void SetSource(DependencyObject element, PointSource? value) => element.SetValue(SourceProperty, value);
    public static string? GetPoint(DependencyObject element) => (string?)element.GetValue(PointProperty);
    public static void SetPoint(DependencyObject element, string? value) => element.SetValue(PointProperty, value);

    private static readonly IValueConverter SignalWords = new WordsConverter();

    // The data library has no translations, so its "No signal" is translated here.
    private sealed class WordsConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is "No signal" ? UiTexts.Get("No signal") : value;
        public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => Binding.DoNothing;
    }

    private static readonly DependencyProperty LinkProperty = DependencyProperty.RegisterAttached("Link", typeof(Link), typeof(Live));

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var link = (Link?)d.GetValue(LinkProperty);
        if (link is null)
        {
            // The source goes by every element on the page.
            if (GetPoint(d) is null) return;
            if (d is not (UiGauge or UiLed or TextBlock)) throw new InvalidOperationException($"ui:Live.Point works on gauges, readouts, lamps and text blocks, not on {d.GetType().Name}. Bind to a DataPoint instead.");
            d.SetValue(LinkProperty, link = new Link((FrameworkElement)d));
        }
        link.Update();
    }

    /// <summary>Ties one element to its point, and undoes that when either changes.</summary>
    private sealed class Link
    {
        private readonly FrameworkElement _element;
        private readonly Dictionary<DependencyProperty, object?> _set = [];
        private PointSource? _source;

        public Link(FrameworkElement element)
        {
            _element = element;
            // Only then it is known what the XAML sets itself.
            if (!element.IsInitialized) element.Initialized += (_, _) => Update();
        }

        public void Update()
        {
            if (!_element.IsInitialized) return;
            var (source, name) = (GetSource(_element), GetPoint(_element));
            if (source != _source)
            {
                if (_source is not null) CollectionChangedEventManager.RemoveHandler(_source.Points, OnPoints);
                if (source is not null) CollectionChangedEventManager.AddHandler(source.Points, OnPoints);
                _source = source;
            }
            foreach (var (property, value) in _set)
                if (value is BindingBase ? BindingOperations.GetBindingBase(_element, property) == value : Equals(_element.ReadLocalValue(property), value)) _element.ClearValue(property);
            _set.Clear();
            if (name is null) return;
            var point = source?.Find(name);
            switch (_element)
            {
                case UiGauge:
                    Bind(UiGauge.ValueProperty, nameof(DataPoint.Value), double.NaN);
                    Offer(UiInstrument.LabelProperty, name);
                    if (point is null) break;
                    if (point.Unit is not null) Offer(UiGauge.UnitProperty, point.Unit);
                    Offer(UiGauge.FormatProperty, point.Definition.Format);
                    break;
                case UiLed:
                    Bind(UiLed.IsOnProperty, nameof(DataPoint.IsOn), false);
                    Bind(UiLed.HasSignalProperty, nameof(DataPoint.HasSignal), false);
                    Offer(UiInstrument.LabelProperty, name);
                    break;
                default: Bind(TextBlock.TextProperty, nameof(DataPoint.ValueText), UiTexts.Get("No signal"), SignalWords); break;
            }
            if (_element.ReadLocalValue(FrameworkElement.ToolTipProperty) == DependencyProperty.UnsetValue)
                Bind(FrameworkElement.ToolTipProperty, nameof(DataPoint.Error), source is null ? null : UiTexts.Fill($"There is no point named \"{name}\""));

            void Bind(DependencyProperty property, string path, object? missing, IValueConverter? converter = null)
            {
                if (point is null) _element.SetValue(property, _set[property] = missing);
                else
                {
                    var binding = new Binding(path) { Source = point, Mode = BindingMode.OneWay, Converter = converter };
                    _set[property] = binding;
                    BindingOperations.SetBinding(_element, property, binding);
                }
            }

            void Offer(DependencyProperty property, object value)
            {
                if (_element.ReadLocalValue(property) == DependencyProperty.UnsetValue) _element.SetValue(property, _set[property] = value);
            }
        }

        // The point may come after the page.
        private void OnPoints(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (GetPoint(_element) is { } name && e.NewItems?.OfType<DataPoint>().Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) == true) Update();
        }
    }
}
