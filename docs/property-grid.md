# Property grid, accordion and range slider

[All documentation](README.md)

## Property grid

`UiPropertyGrid` shows the properties of `SelectedObject` and edits them, with an editor for each type.

```xml
<ui:UiPropertyGrid SelectedObject="{Binding SelectedMotor}" NameWidth="140" />
```

| Type | Editor |
|---|---|
| Numbers | `UiNumericField`, held to the `[Range]` of the property or else to its type |
| `bool` | `UiToggleSwitch` |
| `bool?` | `UiComboField` with Yes, No and nothing |
| An enum | `UiComboField`. One that can be null has a choice for nothing, unless it is `[Required]`. An enum with `[Flags]` is text, such as `Read, Write` |
| `DateTime`, `DateOnly` | `UiDateField`. A `DateTime` keeps its time of day |
| `TimeOnly` | `UiTimeField` |
| `Color` | `UiColorField` |
| Anything else | Text, through the `TypeConverter` of the type. Read only when that takes no text |

The attributes `Category`, `DisplayName`, `Description`, `ReadOnly`, `Browsable`, `Range` and `Unit` count. The description is the tooltip of the name, and the unit stands in the field.

```csharp
public sealed class Motor
{
    [Category("Electrical"), Unit("kW"), Range(0.1, 500)]
    public double Power { get; set; } = 7.5;
}
```

- A setter that throws leaves the old value, and its message shows under the editor. So does what an object says through `IDataErrorInfo`.
- An object with `INotifyPropertyChanged` is followed. Without it, the other rows are still read again after each edit.
- `PropertyValueChanged` comes after each edit, with the old and the new value. `Changes` has them for each object. Use it for undo.
- `ShowCategories`, `ShowSearch` and `IsReadOnly` do what they say. Closed categories stay closed for the next object.

### Several objects

`SelectedObjects` takes a list, such as the selected rows of a table, and follows its changes:

```xml
<ui:UiTable x:Name="Motors" ItemsSource="{Binding Motors}" />
<ui:UiPropertyGrid SelectedObjects="{Binding SelectedItems, ElementName=Motors}" />
```

- It shows the properties that all of the objects have, with the same name and type. A property with `[MergableProperty(false)]` is left out, such as a name that must be different in each.
- Where the values differ, the editor is empty and says "Several values". An edit goes into all objects, or into none when one of them refuses it.
- When the list is empty, the grid shows `SelectedObject`.

### Your own editors

An editor of your own goes into `Editors`, for a property name, a type or both. It binds to `Value`, `Text` or `Number` of a `UiPropertyItem`:

```xml
<ui:UiPropertyGrid SelectedObject="{Binding SelectedMotor}">
  <ui:UiPropertyGrid.Editors>
    <ui:UiPropertyEditor PropertyName="Load">
      <DataTemplate>
        <Slider Maximum="100" Value="{Binding Number}" />
      </DataTemplate>
    </ui:UiPropertyEditor>
  </ui:UiPropertyGrid.Editors>
</ui:UiPropertyGrid>
```

## Accordion

One section is open at a time, or several with `AllowMultiple="True"`.

```xml
<ui:UiAccordion>
  <ui:UiAccordionItem Header="Supply" IsExpanded="True">
    <TextBlock Text="Three-phase, 400 V" />
  </ui:UiAccordionItem>
  <ui:UiAccordionItem Header="Enclosure">
    <TextBlock Text="Steel, with a mounting plate" />
  </ui:UiAccordionItem>
</ui:UiAccordion>
```

With `ItemsSource`, `HeaderTemplate` makes the headers and `ItemTemplate` the contents.

## Range slider

```xml
<ui:UiRangeSlider Minimum="-40" Maximum="60" Step="5" LowerValue="{Binding Coldest}" UpperValue="{Binding Warmest}" />
```

The ends never cross. Values are whole steps from the minimum; `Step="0"` allows any. Each thumb takes the focus: the arrow keys move it by a step, Page Up and
Page Down by ten, Home and End as far as it goes.
