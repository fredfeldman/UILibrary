using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace UILibrary.Wpf.Controls;

/// <summary>Gives entries that show a property of their object that same text for screen readers. WPF would take the ToString of the object.</summary>
internal static class ItemNames
{
    /// <summary>For PrepareContainerForItemOverride of a list with DisplayMemberPath.</summary>
    public static void Follow(ItemsControl list, DependencyObject container, object item)
    {
        if (container == item || string.IsNullOrEmpty(list.DisplayMemberPath)) return;
        // Not over a name from the app's ItemContainerStyle. A container that is used again has the binding already.
        if (DependencyPropertyHelper.GetValueSource(container, AutomationProperties.NameProperty).BaseValueSource != BaseValueSource.Default) return;
        BindingOperations.SetBinding(container, AutomationProperties.NameProperty, new Binding(list.DisplayMemberPath)
        {
            Mode = BindingMode.OneWay, StringFormat = list.ItemStringFormat, Converter = new TextConverter(string.IsNullOrEmpty(list.ItemStringFormat)), FallbackValue = UiTexts.Get("blank"),
        });
    }

    /// <summary>An empty text takes the fallback: a name cannot be null, and for an empty one WPF takes the ToString again.</summary>
    private sealed class TextConverter(bool asText) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            string.IsNullOrWhiteSpace(System.Convert.ToString(value, culture)) ? DependencyProperty.UnsetValue : asText ? System.Convert.ToString(value, culture) : value;
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
