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
        BindingOperations.SetBinding(container, AutomationProperties.NameProperty, new Binding(list.DisplayMemberPath) { Mode = BindingMode.OneWay, StringFormat = list.ItemStringFormat });
    }
}
