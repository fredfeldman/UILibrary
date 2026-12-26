# Fields

[All documentation](README.md)

`UiTextField`, `UiSuggestField`, `UiMaskedField`, `UiNumericField`, `UiComboField`, `UiMultiSelectField`, `UiColorField`, `UiDateField`, `UiTimeField`, `UiPathField` and `UiPasswordField` share `Label`, `Placeholder`,
`HelperText`, `ErrorText`, `IsRequired` and `Icon`. Text, path and numeric fields also have `Prefix` and `Suffix`. WPF
binding validation errors appear under the field.

```xml
<ui:UiTextField Label="Email" IsRequired="True" Text="{Binding Email, ValidatesOnDataErrors=True}" />
<ui:UiNumericField Label="Price" Format="C2" Minimum="0" Step="0.5" Value="{Binding Price}" />
<TextBox ui:Field.Label="Works on plain controls too" />
```

| Field | Holds | Extra |
|---|---|---|
| `UiTextField` | `Text` | `ShowClearButton`, `ShowCharacterCount` (with `MaxLength`), and all of `TextBox`, such as `AcceptsReturn` |
| `UiNumericField` | `Value`, a `decimal?` | `Format`, `Minimum`, `Maximum`, `Step`, `ShowSpinButtons` |
| `UiComboField` | `SelectedItem` | All of `ComboBox`, such as `IsEditable` |
| `UiDateField` | `SelectedDate` | All of `DatePicker` |
| `UiTimeField` | `Value`, a `TimeOnly?` | `Minimum`, `Maximum`, `Step`, `Format` |
| `UiSuggestField` | `Text` | `ItemsSource`, `DisplayMember`, `DetailMember`, `OnlyFromList`, `Hint`, and all of `UiTextField` |
| `UiPathField` | `Text` | `Kind`, `Filter`, `MustExist`, `StartFolder`, `DialogTitle`, and all of `UiTextField` |
| [`UiFormulaField`](formulas.md) | `Text`, with its `Result` | `Names`, `Functions`, `ResultKind`, `ResultFormat`, `Unit`, and all of `UiTextField` |
| `UiPasswordField` | `Password` | `IsRevealed`, `MaxLength` |
| `UiMaskedField` | `Value`, a `string` | `Mask`, `IncludeLiterals`, `PromptChar`, `IsComplete` |
| `UiMultiSelectField` | `SelectedItems`, a list | `DisplayMember`, `ShowSearch` |
| `UiColorField` | `Value`, a `Color?` | `Palette` |

## Numbers

`UiNumericField` shows the formatted value, and the plain number while it is edited. What is typed counts from Enter or when the focus
leaves. Text that is no number goes back to the last value. So does one with a separator in the wrong place, such as 1,5 where the comma separates thousands. An empty field is null, so bind `Value` to a `decimal?` where that may happen.
The up and down keys step, and Page Up and Page Down step by ten. Escape drops what was typed.

## Times

```xml
<ui:UiTimeField Label="Inspection at" Minimum="07:00" Maximum="17:00" Step="0:15" Value="{Binding Inspection}" />
```

Short forms do: `9`, `930`, `9.30`, `9h30`, `9 pm` or `930p`. As with numbers, what is typed counts from Enter or when the focus leaves, text that is no time goes back,
and Escape drops it. A time outside `Minimum` and `Maximum` becomes the nearest one inside. The range cannot go over midnight, so 22:00 to 06:00 does not work.

The list has a time for every `Step`, half an hour unless set. The up and down keys go to the next time of the list, Page Up and Page Down go an hour. Any other time can be typed.
Times show in the short form of the culture, or in a `Format` such as `HH:mm`. The value is a time of day. For a length of time use a number.

## Files and folders

```xml
<ui:UiPathField Label="Drawing" Filter="Drawings (*.dwg)|*.dwg|All files|*.*" MustExist="True" Text="{Binding Drawing}" />
<ui:UiPathField Label="Export to" Kind="Folder" Text="{Binding ExportFolder}" />
```

`Kind` is `OpenFile`, `SaveFile` or `Folder`. The button, F4 and Alt+Down open the dialog of Windows, at the path in the field, or else at `StartFolder`. A file or folder can be
dropped on the field too. Quotes around a path, as Explorer copies it, are taken off. A path that was chosen or dropped goes to the bound property at once.

`MustExist` shows an error for a path that is not there; for `SaveFile` that is its folder. The error only shows. The path still goes to your data, and it can be gone a moment later,
so opening the file has to cope with that. An `ErrorText` of your own stays. A path without a drive or server is looked up from the current folder of the app.

To change the dialog, or to use another one, override `ShowDialog` in a class of your own.

## Text of a fixed form

```xml
<ui:UiMaskedField Label="Drawing number" Mask="&gt;LL-0000" Placeholder="AB-1234" Value="{Binding Drawing}" />
<ui:UiMaskedField Label="Address" Mask="099.099.099.099" IncludeLiterals="True" Value="{Binding Address}" />
```

In a mask `0` is a digit, `9` a digit or nothing, `L` a letter, `A` a letter or digit, and `>` makes capitals from there on. Bind `Value`, not `Text`. It has the
fixed characters only with `IncludeLiterals`, and a space for each gap, so an address with short parts needs its spaces taken out. The field shows no error for text that is
not complete; check it in your data, or look at `IsComplete`. A mask checks the form only: `999.999.999.999` still fits an address.

## Suggestions while typing

```xml
<ui:UiSuggestField Label="Operand" ItemsSource="{Binding Tags}" DisplayMember="Name" DetailMember="Type"
                   Hint="Up and Down: choose   Enter: take" Text="{Binding Operand}" />
```

The list shows what has the typed text in it, with the items that begin with it first. `DetailMember` is a second text at the right, such as a type; it is not searched.

| Key | Does |
|---|---|
| Up, Down | Choose a line. Down also opens the list |
| Enter | Takes the chosen line, or what was typed when none is chosen |
| Tab | Takes the chosen line and goes on. With `TabTakesFirst="True"` it takes the first line when none is chosen |
| Escape | Closes the list |
| F4, Alt+Down | Open and close the list |

The focus never leaves the text, also on a click in the list. Any text is allowed, unless `OnlyFromList="True"`. Then Enter and Tab take the first line, and when the focus leaves,
text that names no item goes back to the last value. Do not bind `Text` with `UpdateSourceTrigger=PropertyChanged` there: your data would get each half-typed word.

For a choice where people know the list, or where you need the object and not its text, use `UiComboField`.

`SuggestionChosen` comes after a line is taken, with the object from `ItemsSource`. `TextMember` is for lines that put something else into the field than they show,
such as "Make tag Motor". To fill the list yourself, such as from a server, set `IsFiltered="False"` and change `ItemsSource` when the text changes. The list opens when the lines come, also when that is later.

## Several choices

```xml
<ui:UiMultiSelectField Label="Approvals" ItemsSource="{Binding AllApprovals}" SelectedItems="{Binding Approvals}" ShowSearch="True" />
```

The field adds to and removes from the list that `SelectedItems` is bound to. Make that an `ObservableCollection`, so that changes from your side show too.
Space opens the list, and Backspace takes the last choice away.

## Colors

`UiColorField` takes a code such as `#2A6FDB`, or a color name in English. The drop-down has swatches, from `Palette`, and sliders. Colors are always opaque.

## Validation

The error under a field comes from WPF's own binding validation: `INotifyDataErrorInfo`, or `IDataErrorInfo` with `ValidatesOnDataErrors=True`
in the binding.

```csharp
public sealed class Customer : IDataErrorInfo
{
    public string Email { get; set; } = "";
    public string Error => "";
    public string this[string property] => property == nameof(Email) && !Email.Contains('@') ? "Enter an email address" : "";
}
```

`ErrorText` shows an error of your own, such as an answer from a server, and goes before a binding error. `IsRequired` only marks the
label; the check has to come from your data. `HelperText` shows while there is no error.

## Passwords

`UiPasswordField.Password` can be bound, so the password is in memory as plain text. Use a `PasswordBox` and its `SecurePassword` where that matters.
