# UILibrary.Wpf.Controls

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`DocumentClosedEventArgs`](#documentclosedeventargs) | Says which tab has closed. |
| [`DocumentClosingEventArgs`](#documentclosingeventargs) | Says which tab is about to close. |
| [`DrawingPalette`](#drawingpalette) | The colors and the font of a drawing that is shown on screen and printed by the same code. |
| [`Field`](#field) | Field metadata. |
| [`FieldChrome`](#fieldchrome) | The shared look of every field: label, box, icon, prefix/suffix, placeholder, helper text and error. |
| [`Glyphs`](#glyphs) | Glyphs available in both Segoe Fluent Icons (Windows 11) and Segoe MDL2 Assets (Windows 10). |
| [`LanguageChoice`](#languagechoice) | A language in a list. |
| [`MenuArrow`](#menuarrow) | What the arrow of a button does. |
| [`Notification`](#notification) | A message to the user. |
| [`NotificationList`](#notificationlist) | The messages of a `UiNotifications`, oldest first. |
| [`Tone`](#tone) |  |
| [`UiAccordion`](#uiaccordion) | Sections under each other that fold in and out. |
| [`UiAccordionItem`](#uiaccordionitem) | Section of a `UiAccordion`. |
| [`UiBadge`](#uibadge) | Small status label. |
| [`UiBreadcrumb`](#uibreadcrumb) | The way to where the user is, such as a project, a sheet and a drawing on it. |
| [`UiBreadcrumbEventArgs`](#uibreadcrumbeventargs) | What the user chose in a `UiBreadcrumb`. |
| [`UiBreadcrumbItem`](#uibreadcrumbitem) | Item of a `UiBreadcrumb`. |
| [`UiBusyCover`](#uibusycover) | Covers its content while something is under way. |
| [`UiCard`](#uicard) | Raised surface with an optional header. |
| [`UiCardField`](#uicardfield) | Line of the cards of a `UiCardList`: a name and a value. |
| [`UiCardList`](#uicardlist) | Shows the rows of a list as cards, each with a title and some `UiCardList.Fields`. |
| [`UiCardListItem`](#uicardlistitem) | Card of a `UiCardList`. |
| [`UiChoice`](#uichoice) | An item of a `UiMultiSelectField`, for its templates. |
| [`UiColorField`](#uicolorfield) | Field for a color. |
| [`UiComboField`](#uicombofield) | Drop-down field. |
| [`UiDataForm`](#uidataform) | Edits one object as a form, with a field for each property that suits its type. |
| [`UiDataFormEventArgs`](#uidataformeventargs) | The object of a `UiDataForm` that is saved or canceled. |
| [`UiDateField`](#uidatefield) | Date field with a themed calendar drop-down. |
| [`UiDatePreset`](#uidatepreset) | A range with a name, for `UiDateRangeField.Presets`. |
| [`UiDateRangeField`](#uidaterangefield) | Field for a first and a last day. |
| [`UiDocumentTab`](#uidocumenttab) | Tab of `UiDocumentTabs`. |
| [`UiDocumentTabs`](#uidocumenttabs) | Tabs for open documents, which the user can close. |
| [`UiDropDownField`](#uidropdownfield) | Base of the fields with a drop-down that is not a plain list. |
| [`UiIcon`](#uiicon) | Attaches an icon-font glyph to a button, toggle button or field. |
| [`UiLanguageField`](#uilanguagefield) | Lets the user choose the language of the app from those that have a file in `UiLanguageField.Folder`. |
| [`UiMaskedField`](#uimaskedfield) | Text field that only takes what fits a mask, such as `000-0000`. |
| [`UiMenuButton`](#uimenubutton) | Button that opens a menu. |
| [`UiMessage`](#uimessage) | Messages and questions in a window with the theme of the app, instead of the message box of Windows. |
| [`UiMultiSelectField`](#uimultiselectfield) | Field for choosing several items of a list. |
| [`UiNavigationItem`](#uinavigationitem) | Page of a `UiNavigationPane`. |
| [`UiNavigationPane`](#uinavigationpane) | The pages of an app, with a list of them on the left. |
| [`UiNotifications`](#uinotifications) | Short messages over a window, in the lower right corner unless its alignment is set. |
| [`UiNumericField`](#uinumericfield) | Numeric field. |
| [`UiPasswordField`](#uipasswordfield) | Password field with a reveal toggle. |
| [`UiPathField`](#uipathfield) | Text field for the path of a file or folder. |
| [`UiPathKind`](#uipathkind) | What a `UiPathField` asks for. |
| [`UiPropertyChange`](#uipropertychange) | An object with another value of a property than before. |
| [`UiPropertyChangedEventArgs`](#uipropertychangedeventargs) | What was edited in a `UiPropertyGrid`. |
| [`UiPropertyChoice`](#uipropertychoice) | A choice of a `UiPropertyItem`. |
| [`UiPropertyEditor`](#uipropertyeditor) | Editor for some properties of a `UiPropertyGrid` or `UiDataForm`. |
| [`UiPropertyGrid`](#uipropertygrid) | Shows and edits the properties of an object, with an editor for each type. |
| [`UiPropertyGroup`](#uipropertygroup) | Rows of one category of a `UiPropertyGrid`. |
| [`UiPropertyItem`](#uipropertyitem) | A row of a `UiPropertyGrid` or a field of a `UiDataForm`, and what an editor template binds to. |
| [`UiRangeSlider`](#uirangeslider) | Slider with two thumbs, for a range. |
| [`UiStep`](#uistep) | Step of `UiSteps`. |
| [`UiStepClickEventArgs`](#uistepclickeventargs) | The step that the user chose in `UiSteps`. |
| [`UiStepState`](#uistepstate) | Where the work is with a `UiStep`. |
| [`UiSteps`](#uisteps) | Shows how far some work is: the steps done, the one under way and those to come. |
| [`UiSuggestField`](#uisuggestfield) | Text field that suggests values while the user types. |
| [`UiSuggestion`](#uisuggestion) | A line in the list of a `UiSuggestField`. |
| [`UiSuggestionEventArgs`](#uisuggestioneventargs) |  |
| [`UiTextField`](#uitextfield) | Text field with a label, messages, and an optional clear button and character counter. |
| [`UiTile`](#uitile) | Tile of a `UiTileBoard`, with a header, a large value, a small text and content of any kind. |
| [`UiTileBoard`](#uitileboard) | Tiles in columns that fill the width, for a first page with numbers, charts and ways on. |
| [`UiTimeField`](#uitimefield) | Field for a time of day. |
| [`UiToggleSwitch`](#uitoggleswitch) | On/off switch. |
| [`UiTranslationEditor`](#uitranslationeditor) | A table to translate the texts of an app: the English text, the translation, and whether it is missing or has a mistake. |
| [`UiWindow`](#uiwindow) | Window with a themed title bar. |
| [`UiWizard`](#uiwizard) | Leads the user through some pages, with Back, Next and Finish. |
| [`UiWizardLeavingEventArgs`](#uiwizardleavingeventargs) | The user is about to leave a page of a `UiWizard`. |
| [`UiWizardPage`](#uiwizardpage) | Page of a `UiWizard`. |
| [`UiZoomSurface`](#uizoomsurface) | A drawing that can be zoomed with Ctrl+wheel and panned by dragging, with any mouse button. |
| [`UnitAttribute`](#unitattribute) | What the number of a property is in, such as "mm". |
| [`WindowMemory`](#windowmemory) | Opens a window where the user left it: `<Window ui:WindowMemory.Name="Main">`. |

## DocumentClosedEventArgs

`sealed class DocumentClosedEventArgs : EventArgs`

Says which tab has closed.

| Constructor | About |
|---|---|
| `DocumentClosedEventArgs(UiDocumentTab tab, object item)` | Says which tab has closed. |

| Property | Type | About |
|---|---|---|
| `Item` | `object` | The object from ItemsSource, or the tab itself. |
| `Tab` | `UiDocumentTab` |  |


## DocumentClosingEventArgs

`sealed class DocumentClosingEventArgs : CancelEventArgs`

Says which tab is about to close. Set Cancel to keep it.

| Constructor | About |
|---|---|
| `DocumentClosingEventArgs(UiDocumentTab tab, object item)` | Says which tab is about to close. Set Cancel to keep it. |

| Property | Type | About |
|---|---|---|
| `Item` | `object` | The object from ItemsSource, or the tab itself. |
| `Tab` | `UiDocumentTab` |  |


## DrawingPalette

`sealed record DrawingPalette`

The colors and the font of a drawing that is shown on screen and printed by the same code.

| Constructor | About |
|---|---|
| `DrawingPalette(Brush Plate, Brush Line, Brush Fill, Brush Text, Brush Muted, Brush Accent, Brush Danger, FontFamily Font)` | The colors and the font of a drawing that is shown on screen and printed by the same code. |

| Property | Type | About |
|---|---|---|
| `Accent` | `Brush` |  |
| `Danger` | `Brush` |  |
| `Fill` | `Brush` |  |
| `Font` | `FontFamily` |  |
| `Line` | `Brush` |  |
| `Muted` | `Brush` |  |
| `Paper` (static) | `DrawingPalette` | Black on white, for print. |
| `Plate` | `Brush` | Background. |
| `Text` | `Brush` |  |

| Method | About |
|---|---|
| `DrawingPalette Of(FrameworkElement element)` (static) | The colors of the theme that an element has now. |


## Field

`static class Field`

Field metadata. The Ui\*Field controls expose these as ordinary properties; they can also be attached to a plain TextBox, ComboBox, DatePicker or PasswordBox, e.g. `ui:Field.Label="Name"`.

| Attached property | Type | About |
|---|---|---|
| `Field.Label` | `string` |  |
| `Field.Placeholder` | `string` |  |
| `Field.HelperText` | `string` |  |
| `Field.ErrorText` | `string` | Error shown under the field. Takes priority over WPF binding validation errors. |
| `Field.IsRequired` | `bool` | Marks the label as required. This is visual only; validate through the binding. |
| `Field.Prefix` | `string` |  |
| `Field.Suffix` | `string` |  |


## FieldChrome

`class FieldChrome : ContentControl`

The shared look of every field: label, box, icon, prefix/suffix, placeholder, helper text and error. Used inside control templates; set `FieldChrome.Owner` to the templated control.

| Property | Type | About |
|---|---|---|
| `Actions` | `object?` | Buttons shown at the right edge of the box. |
| `Box` | `FrameworkElement?` | The bordered box, for popups to align to. |
| `Counter` | `string?` |  |
| `HasError` | `bool` |  |
| `Icon` | `string?` |  |
| `IsEmpty` | `bool` | True while the editor has no value, which shows the placeholder. |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Message` | `string?` | The error if there is one, otherwise the helper text. |
| `OwnError` | `string?` | A mistake that the field itself found. An error from the app goes before it. |
| `Owner` | `Control?` |  |
| `Placeholder` | `string?` |  |
| `Prefix` | `string?` |  |
| `Suffix` | `string?` |  |


## Glyphs

`static class Glyphs`

Glyphs available in both Segoe Fluent Icons (Windows 11) and Segoe MDL2 Assets (Windows 10).

| Constant or field | About |
|---|---|
| `Add` | Value: `U+E710`. |
| `Calendar` | Value: `U+E787`. |
| `Check` | Value: `U+E73E`. |
| `ChevronDown` | Value: `U+E70D`. |
| `ChevronLeft` | Value: `U+E76B`. |
| `ChevronRight` | Value: `U+E76C`. |
| `ChevronUp` | Value: `U+E70E`. |
| `Clear` | Value: `U+E711`. |
| `Clock` | Value: `U+E823`. |
| `Columns` | Value: `U+E71D`. |
| `Contact` | Value: `U+E77B`. |
| `Delete` | Value: `U+E74D`. |
| `DockLeft` | Value: `U+E90C`. |
| `Edit` | Value: `U+E70F`. |
| `Error` | Value: `U+E783`. |
| `Export` | Value: `U+EDE1`. |
| `Filter` | Value: `U+E71C`. |
| `Grip` | Value: `U+E784`. |
| `Import` | Value: `U+E8B5`. |
| `Info` | Value: `U+E946`. |
| `List` | Value: `U+E8FD`. |
| `Lock` | Value: `U+E72E`. |
| `Mail` | Value: `U+E715`. |
| `Menu` | Value: `U+E700`. |
| `More` | Value: `U+E712`. |
| `OpenFolder` | Value: `U+E838`. |
| `Pause` | Value: `U+E769`. |
| `Pin` | Value: `U+E718`. |
| `Play` | Value: `U+E768`. |
| `Print` | Value: `U+E749`. |
| `Refresh` | Value: `U+E72C`. |
| `Restart` | Value: `U+E777`. |
| `Reveal` | Value: `U+E7B3`. |
| `Save` | Value: `U+E74E`. |
| `Search` | Value: `U+E721`. |
| `Back` | Value: `U+E72B`. |
| `Forward` | Value: `U+E72A`. |
| `Rotate` | Value: `U+E7AD`. |
| `Settings` | Value: `U+E713`. |
| `Step` | Value: `U+E893`. |
| `Stop` | Value: `U+E71A`. |
| `Warning` | Value: `U+E7BA`. |
| `WindowClose` | Value: `U+E8BB`. |
| `WindowMaximize` | Value: `U+E922`. |
| `WindowMinimize` | Value: `U+E921`. |
| `WindowRestore` | Value: `U+E923`. |
| `ZoomIn` | Value: `U+E8A3`. |
| `ZoomOut` | Value: `U+E71F`. |


## LanguageChoice

`sealed record LanguageChoice`

A language in a list.

| Constructor | About |
|---|---|
| `LanguageChoice(string? Name, string Title)` | A language in a list. |

| Property | Type | About |
|---|---|---|
| `Name` | `string?` | Such as `de`, or null for the one that Windows shows. |
| `Title` | `string` | The name in its own language, so that everybody finds theirs. |


## MenuArrow

`enum MenuArrow`

What the arrow of a button does.

| Value | About |
|---|---|
| `None` | There is no arrow. |
| `Menu` | The whole button opens the menu. |
| `Split` | The arrow alone opens the menu. |


## Notification

`class Notification`

A message to the user. It may change while it is on show; its time then starts again.

| Property | Type | About |
|---|---|---|
| `Action` | `Action?` |  |
| `ActionText` | `string?` | Text of a button that runs `Notification.Action` and closes the message. |
| `Count` | `int` | How often the same message came while it was on show. |
| `Duration` | `TimeSpan?` | Time on show. Zero or less stays until it is closed. Null, the start value, means that warnings and errors stay, a message with a button has 10 seconds, and others have 5. |
| `Text` | `string` |  |
| `Title` | `string?` |  |
| `Tone` | `Tone` | Gives the color and the icon. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## NotificationList

`class NotificationList : ObservableCollection<Notification>`

The messages of a `UiNotifications`, oldest first. A view model can have one. Change it on the thread of the window.

| Method | About |
|---|---|
| `Notification Show(string text, Tone tone = Neutral, string? title = null, string? actionText = null, Action? action = null)` | Shows a message. One that is there already, without a button, is counted instead of shown twice. |


## Tone

`enum Tone`

| Value | About |
|---|---|
| `Neutral` |  |
| `Accent` |  |
| `Success` |  |
| `Warning` |  |
| `Danger` |  |


## UiAccordion

`class UiAccordion : ItemsControl`

Sections under each other that fold in and out. One is open at a time, unless `UiAccordion.AllowMultiple` is set.

| Property | Type | About |
|---|---|---|
| `AllowMultiple` | `bool` | Lets several sections be open. |
| `HeaderTemplate` | `DataTemplate?` | Header of the sections made from ItemsSource. ItemTemplate is their content. |


## UiAccordionItem

`class UiAccordionItem : Expander`

Section of a `UiAccordion`.


## UiBadge

`class UiBadge : ContentControl`

Small status label.

| Property | Type | About |
|---|---|---|
| `Tone` | `Tone` | Default: `Neutral`. |


## UiBreadcrumb

`class UiBreadcrumb : ItemsControl`

The way to where the user is, such as a project, a sheet and a drawing on it. A click goes back up. What does not fit goes into a menu at the start.

| Property | Type | About |
|---|---|---|
| `Command` | `ICommand?` | Runs with the chosen item as its parameter. |
| `HasOverflow` | `bool` | True while some items are in the menu. |

| Event | About |
|---|---|
| `ItemClick` | Raised when the user chooses an item. The breadcrumb does not change by itself: the app sets the new way. |


## UiBreadcrumbEventArgs

`sealed class UiBreadcrumbEventArgs : EventArgs`

What the user chose in a `UiBreadcrumb`.

| Constructor | About |
|---|---|
| `UiBreadcrumbEventArgs(object item, int index)` | What the user chose in a `UiBreadcrumb`. |

| Property | Type | About |
|---|---|---|
| `Index` | `int` |  |
| `Item` | `object` | The object of ItemsSource, or the `UiBreadcrumbItem` without one. |


## UiBreadcrumbItem

`class UiBreadcrumbItem : Button`

Item of a `UiBreadcrumb`. The last one is where the user is, and cannot be chosen.

| Property | Type | About |
|---|---|---|
| `IsCurrent` | `bool` | True for the last one. |


## UiBusyCover

`class UiBusyCover : ContentControl`

Covers its content while something is under way. The content takes no input from the moment `UiBusyCover.IsBusy` is set. The Background is what the content fades to: set it to the color below the content when that is not the window.

| Property | Type | About |
|---|---|---|
| `CancelCommand` | `ICommand?` | Shows a Cancel button that runs this. |
| `Delay` | `TimeSpan` | Time before the cover shows, so that short work does not flash. 0.3 seconds unless set. Default: `00:00:00.3000000`. |
| `IsBusy` | `bool` | Blocks the content, and covers it after `UiBusyCover.Delay`. |
| `IsCovering` | `bool` | Whether the cover is on show. |
| `Message` | `string?` | What is under way. |
| `Progress` | `double?` | How far it is, from 0 to 100. Null when that is not known. |


## UiCard

`class UiCard : HeaderedContentControl`

Raised surface with an optional header.


## UiCardField

`class UiCardField`

Line of the cards of a `UiCardList`: a name and a value.

| Property | Type | About |
|---|---|---|
| `Format` | `string?` | A .NET format such as "N2" or "{0:N2} mm". |
| `Header` | `string?` | The name. Without it, that of the property. |
| `Path` | `string?` | Property of the row. |
| `Template` | `DataTemplate?` | Shows the value in another way, such as in a badge. Its data context is the value. |


## UiCardList

`class UiCardList : ListBox`

Shows the rows of a list as cards, each with a title and some `UiCardList.Fields`. It is a ListBox, so the selection works as it does there. Only the cards in view exist, so a long list is no problem.

| Property | Type | About |
|---|---|---|
| `CardHeight` | `double` | Height of a card. By default that of the tallest one seen so far. Default: `NaN`. |
| `CardWidth` | `double` | Least width of a card. The cards grow to fill the width. Default: `240`. |
| `Fields` | `ObservableCollection<UiCardField>` | The lines of a card. With an ItemTemplate, that is the whole card and these do nothing. |
| `Gap` | `double` | Default: `12`. |
| `SubtitlePath` | `string?` | Property for the smaller text under the title. |
| `TitlePath` | `string?` | Property of the rows for the title. |


## UiCardListItem

`class UiCardListItem : ListBoxItem`

Card of a `UiCardList`.


## UiChoice

`sealed class UiChoice`

An item of a `UiMultiSelectField`, for its templates.

| Property | Type | About |
|---|---|---|
| `IsSelected` | `bool` | Setting this chooses the item in the field. |
| `Item` | `object` |  |
| `Text` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## UiColorField

`class UiColorField : UiDropDownField`

Field for a color. Takes a hex code or a color name, and has a drop-down with swatches and sliders. Text that is no color goes back to the last value. Colors are always opaque.

| Property | Type | About |
|---|---|---|
| `DefaultPalette` (static) | `IReadOnlyList<Color>` | Greys, then eight hues in a strong, a middle and a light tint. |
| `Palette` | `IEnumerable<Color>` | The swatches in the drop-down. |
| `Swatch` | `Brush?` | The value as a brush, null without a value. |
| `Value` | `Color?` |  |

| Method | About |
|---|---|
| `void Commit()` | Takes the typed text as the value. |


## UiComboField

`class UiComboField : ComboBox`

Drop-down field. Everything ComboBox supports works here too, including IsEditable.

| Property | Type | About |
|---|---|---|
| `ErrorText` | `string?` |  |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Placeholder` | `string?` |  |


## UiDataForm

`class UiDataForm : Control`

Edits one object as a form, with a field for each property that suits its type. The object gets each value at once. Save checks and keeps them, and Cancel puts the old ones back. It reads the same attributes as `UiPropertyGrid`, and also those for validation.

| Property | Type | About |
|---|---|---|
| `CancelText` | `string` | Default: `"Cancel"`. |
| `ColumnWidth` | `double` | Least width of a field while `UiDataForm.Columns` is 0. Default: `260`. |
| `Columns` | `int` | Fields next to each other. 0 takes as many as fit. Default: `0`. |
| `Editors` | `ObservableCollection<UiPropertyEditor>` | Editors of your own. The first that suits a property goes before the standard one. |
| `Groups` | `IReadOnlyList<UiPropertyGroup>` | The fields on show. |
| `HasChanges` | `bool` | True after an edit, until it is saved or canceled. |
| `IsReadOnly` | `bool` |  |
| `Item` | `object?` | The object to edit. When another one comes, edits that pass the checks are saved first, and others are put back. |
| `ItemsSource` | `IEnumerable?` | The objects that Previous and Next go through. Without it, there are no such buttons. |
| `PositionText` | `string` | Such as "3 of 12". |
| `Properties` | `string?` | Names of the properties to show, in this order and with commas between them. Null shows all. |
| `SaveCommand` | `ICommand?` | Runs after `UiDataForm.Saved`, with the object as its parameter. |
| `SaveText` | `string` | Default: `"Save"`. |
| `ShowButtons` | `bool` | Has the buttons Save and Cancel. Default: `True`. |
| `ShowCategories` | `bool` | Puts the fields under their category, when there is more than one. Default: `True`. |

| Method | About |
|---|---|
| `void CancelEdit()` | Puts the values back that the object had before the edits. |
| `bool Next()` | Saves, and goes to the next object of `UiDataForm.ItemsSource`. |
| `bool Previous()` | Saves, and goes to the object before. |
| `bool Save()` | Checks all fields and keeps the changes. False when one has an error, which then gets the focus. Without changes it only checks. |

| Event | About |
|---|---|
| `Canceled` | Raised after the old values are back. |
| `PropertyValueChanged` | Raised after each edit of a field. |
| `Saved` | Raised after the changes are saved in the object. Write them to a file or database here. |
| `Saving` | Raised when all fields are right. Set Cancel to go on editing. |


## UiDataFormEventArgs

`sealed class UiDataFormEventArgs : CancelEventArgs`

The object of a `UiDataForm` that is saved or canceled. Cancel counts in Saving only.

| Constructor | About |
|---|---|
| `UiDataFormEventArgs(object item)` | The object of a `UiDataForm` that is saved or canceled. Cancel counts in Saving only. |

| Property | Type | About |
|---|---|---|
| `Item` | `object` |  |


## UiDateField

`class UiDateField : DatePicker`

Date field with a themed calendar drop-down.

| Property | Type | About |
|---|---|---|
| `ErrorText` | `string?` |  |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Placeholder` | `string?` |  |


## UiDatePreset

`sealed class UiDatePreset`

A range with a name, for `UiDateRangeField.Presets`.

| Constructor | About |
|---|---|
| `UiDatePreset(string name, Func<DateTime, (DateTime, DateTime)> range)` | A range with a name, for `UiDateRangeField.Presets`. |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Range` | `Func<DateTime, (DateTime, DateTime)>` |  |


## UiDateRangeField

`class UiDateRangeField : UiDropDownField`

Field for a first and a last day. The drop-down has usual ranges, two boxes to type in, and a calendar in which two clicks choose a range. Without a first day it goes back without end, and without a last day it goes on without end.

| Property | Type | About |
|---|---|---|
| `End` | `DateTime?` | The last day, which belongs to the range. It has no time either, so compare with `UiDateRangeField.Contains`. |
| `Maximum` | `DateTime?` | The latest day that the user can choose. |
| `Minimum` | `DateTime?` | The earliest day that the user can choose. |
| `Presets` | `ObservableCollection<UiDatePreset>` | The ranges with a name. Add your own, or clear the usual ones. |
| `ShowPresets` | `bool` | Default: `True`. |
| `Start` | `DateTime?` | The first day, without a time. |
| `Text` | `string` | The range as the field shows it. |

| Method | About |
|---|---|
| `bool Contains(DateTime time)` | True for a time on a day of the range, also late on the last one. |
| `void SetRange(DateTime? start, DateTime? end)` | Sets both days. They may come in any order. |

| Event | About |
|---|---|
| `RangeChanged` | Raised once for each change of the range, also when both days change. |


## UiDocumentTab

`class UiDocumentTab : TabItem`

Tab of `UiDocumentTabs`. An icon comes from `ui:UiIcon.Glyph`.

| Property | Type | About |
|---|---|---|
| `CanClose` | `bool` | Whether the user may close the tab. Code always can. Default: `True`. |
| `IsModified` | `bool` | Marks unsaved changes with a dot. |


## UiDocumentTabs

`class UiDocumentTabs : TabControl`

Tabs for open documents, which the user can close. The app can ask first, and a dot marks unsaved changes.

| Method | About |
|---|---|
| `bool CloseAllTabs()` | Closes all tabs, also those that the user may not close. When `UiDocumentTabs.TabClosing` stops one of them, all stay. Call it when the window closes. |
| `bool CloseTab(object item)` | Closes a tab, unless `UiDocumentTabs.TabClosing` stops it. To close one without asking, remove it from the items. |

| Event | About |
|---|---|
| `TabClosed` | Comes after a tab has closed. |
| `TabClosing` | Comes before a tab closes, also for each tab that closes with others. This is the place to ask about unsaved changes. |

| Constant or field | About |
|---|---|
| `CloseCommand` | Closes the tab that it comes from, or else the selected one. |
| `CloseOthersCommand` | Closes all tabs but the one that it comes from, or the selected one. |
| `CloseAllCommand` | Closes all tabs. |


## UiDropDownField

`abstract class UiDropDownField : Control`

Base of the fields with a drop-down that is not a plain list. F4 and Alt+Down open it, Escape closes it.

| Property | Type | About |
|---|---|---|
| `ErrorText` | `string?` |  |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IsDropDownOpen` | `bool` |  |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Placeholder` | `string?` |  |


## UiIcon

`static class UiIcon`

Attaches an icon-font glyph to a button, toggle button or field.

| Attached property | Type | About |
|---|---|---|
| `UiIcon.Glyph` | `string` |  |


## UiLanguageField

`class UiLanguageField : UiComboField`

Lets the user choose the language of the app from those that have a file in `UiLanguageField.Folder`. The choice goes to `UiTexts.ChosenLanguage`, and `UiTexts.Load` takes it at the next start of the app. The field tells so below.

| Property | Type | About |
|---|---|---|
| `Folder` | `string` | The folder with the files, as for `UiTexts.Load`. Default: `"Texts"`. |
| `NeedsRestart` | `bool` | True when the app shows another language than it will after its next start. |

| Method | About |
|---|---|
| `void Reload()` | Looks for the files again. |

| Event | About |
|---|---|
| `LanguageChosen` | After the user chose a language and it was stored. The app can offer to start again. |


## UiMaskedField

`class UiMaskedField : TextBox`

Text field that only takes what fits a mask, such as `000-0000`. Fixed characters fill in by themselves. Without a mask it holds any text.

The mask has the characters of `MaskedTextProvider`: 0 a digit, 9 a digit or nothing, L a letter, ? a letter or nothing, A a letter or digit, > and &lt; upper and lower case from there on, and \ before a character that is meant as itself.

| Property | Type | About |
|---|---|---|
| `ErrorText` | `string?` |  |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IncludeLiterals` | `bool` | Whether `UiMaskedField.Value` has the fixed characters of the mask too. |
| `IsComplete` | `bool` | True when every character that the mask needs is there. Without a mask, when there is any text. |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Mask` | `string?` |  |
| `Placeholder` | `string?` |  |
| `PromptChar` | `Char` | Shown where a character is still missing. |
| `Value` | `string?` | What was typed, empty when nothing was. Bind to this, not to Text. A gap before other characters is a space. |


## UiMenuButton

`class UiMenuButton : Button`

Button that opens a menu. With `UiMenuButton.IsSplit`, only its arrow does, and the rest is a button of its own.

| Property | Type | About |
|---|---|---|
| `IsSplit` | `bool` | Lets the button do its own Command or Click, and only the arrow open the menu. |
| `Menu` | `ContextMenu?` | The menu. It has the data context of the button, unless it has its own. |

| Attached property | Type | About |
|---|---|---|
| `UiMenuButton.Arrow` | `MenuArrow` | What the arrow of a button does. Templates of buttons use it. |

| Method | About |
|---|---|
| `void OpenMenu()` | Opens the menu below the button. |


## UiMessage

`static class UiMessage`

Messages and questions in a window with the theme of the app, instead of the message box of Windows. They wait for the answer.

| Method | About |
|---|---|
| `int Ask(DependencyObject? owner, string text, string title, IReadOnlyList<string> buttons, Tone tone = Neutral, int defaultButton = 0)` (static) | Asks a question with buttons of its own, and gives the index of the one chosen. |
| `bool Confirm(DependencyObject? owner, string text, string title, string action = "OK", string cancel = "Cancel", Tone tone = Neutral)` (static) | Asks for a yes. False when the user cancels or closes the window. |
| `void Show(DependencyObject? owner, string text, string title, Tone tone = Neutral)` (static) | Shows a message with an OK button. |


## UiMultiSelectField

`class UiMultiSelectField : UiDropDownField`

Field for choosing several items of a list. The chosen items show as tags, in the order they were chosen. Bind `UiMultiSelectField.SelectedItems` to a collection of the view model: the field adds and removes items in it.

| Property | Type | About |
|---|---|---|
| `Choices` | `IReadOnlyList<UiChoice>` | The items in the drop-down, after the search. |
| `DisplayMember` | `string?` | Property of the items to show. Without it, the text of the item itself. |
| `ItemsSource` | `IEnumerable?` |  |
| `SearchText` | `string` |  |
| `SelectedChoices` | `IReadOnlyList<UiChoice>` | The items shown as tags. |
| `SelectedItems` | `IList?` | The chosen items. The field changes this list itself, so it must not be null, read-only or of fixed size. |
| `ShowSearch` | `bool` | Shows a search box above the list. |

| Method | About |
|---|---|
| `void Clear()` |  |
| `void SelectAll()` | Chooses every item that the search shows. |


## UiNavigationItem

`class UiNavigationItem : TabItem`

Page of a `UiNavigationPane`. The header is its name, and the content the page.

| Property | Type | About |
|---|---|---|
| `Badge` | `string?` | Short text at the end, such as a number of findings. A dot while the list is narrow. |
| `HasBadge` | `bool` |  |
| `HasSection` | `bool` |  |
| `Icon` | `string?` | From `Glyphs`. An item without one is empty while the list is narrow. |
| `IsNarrow` | `bool` | True while the pane shows only the icons. |
| `Section` | `string?` | Heading above this item, for it and those after it. |


## UiNavigationPane

`class UiNavigationPane : TabControl`

The pages of an app, with a list of them on the left. The list can be narrowed to its icons. It is a TabControl, so the selection, the pages and the keys work as they do there.

| Property | Type | About |
|---|---|---|
| `IsOpen` | `bool` | False shows only the icons, with the names as tooltips. Default: `True`. |
| `OpenWidth` | `double` | Width of the list while it is open. Default: `220`. |
| `PaneFooter` | `object?` | At the bottom of the list, such as the user or a button for the settings. It has 52 units of width while the list is narrow. |
| `PaneHeader` | `object?` | Beside the button at the top, such as the name of the app. Hidden while the list is narrow. |
| `ShowContent` | `bool` | False leaves out the page. The app then shows its own for the SelectedItem. Default: `True`. |
| `ShowToggle` | `bool` | Has the button that narrows the list. Default: `True`. |


## UiNotifications

`class UiNotifications : Control`

Short messages over a window, in the lower right corner unless its alignment is set. Put it last in the grid it lies over.

| Property | Type | About |
|---|---|---|
| `HiddenCount` | `int` | How many messages do not fit in `UiNotifications.MaxShown`. Default: `0`. |
| `MaxShown` | `int` | How many show at once: the newest. The others are counted above them. Default: `4`. |
| `Messages` | `NotificationList?` | All messages. The control has a list of its own until this is set. |
| `Shown` | `ReadOnlyObservableCollection<Notification>` | The messages on show. |

| Method | About |
|---|---|
| `Notification Show(string text, Tone tone = Neutral, string? title = null, string? actionText = null, Action? action = null)` | Shows a message, as `NotificationList.Show` does. |

| Constant or field | About |
|---|---|
| `ActCommand` | Runs the action of the message in the parameter, and closes it. |
| `CloseCommand` | Closes the message in the parameter. |
| `CloseAllCommand` |  |


## UiNumericField

`class UiNumericField : TextBox`

Numeric field. Shows a formatted value, and the plain number while editing. Typed text is committed on Enter or when focus leaves; text that is not a number reverts. Up/Down step, Page Up/Down step by ten.

| Property | Type | About |
|---|---|---|
| `ErrorText` | `string?` |  |
| `Format` | `string?` | A .NET numeric format such as "N2", "C0" or "0.0". Uses the current culture. |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Maximum` | `decimal?` |  |
| `Minimum` | `decimal?` |  |
| `Placeholder` | `string?` |  |
| `Prefix` | `string?` |  |
| `ShowSpinButtons` | `bool` | Default: `True`. |
| `Step` | `decimal` | Default: `1`. |
| `Suffix` | `string?` |  |
| `Value` | `decimal?` |  |

| Method | About |
|---|---|
| `void Commit()` | Parses the typed text into `UiNumericField.Value`. Invalid text is reverted. |

| Event | About |
|---|---|
| `ValueChanged` |  |


## UiPasswordField

`class UiPasswordField : Control`

Password field with a reveal toggle. `UiPasswordField.Password` is bindable, which keeps the password in memory as a plain string; use a PasswordBox and SecurePassword where that matters.

| Property | Type | About |
|---|---|---|
| `ErrorText` | `string?` |  |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IsRequired` | `bool` |  |
| `IsRevealed` | `bool` |  |
| `Label` | `string?` |  |
| `MaxLength` | `int` | Default: `0`. |
| `Password` | `string` |  |
| `Placeholder` | `string?` |  |


## UiPathField

`class UiPathField : UiTextField`

Text field for the path of a file or folder. The button, F4 and Alt+Down open the dialog of Windows, and a file can be dropped on the field. The path is in Text.

| Property | Type | About |
|---|---|---|
| `DialogTitle` | `string?` | Title of the dialog. Without it the label is used. |
| `Filter` | `string?` | File types of the dialog, such as "Drawings (\*.dwg)\|\*.dwg\|All files\|\*.\*". |
| `Kind` | `UiPathKind` | Default: `OpenFile`. |
| `MustExist` | `bool` | Shows an error for a path that is not there. For a file to write, its folder has to be there. |
| `StartFolder` | `string?` | Where the dialog starts while the field has no path of its own. |

| Method | About |
|---|---|
| `void Browse()` | Lets the user choose a path in the dialog of Windows. |


## UiPathKind

`enum UiPathKind`

What a `UiPathField` asks for.

| Value | About |
|---|---|
| `OpenFile` | A file to read. |
| `SaveFile` | A file to write, which may be new. |
| `Folder` |  |


## UiPropertyChange

`sealed record UiPropertyChange`

An object with another value of a property than before.

| Constructor | About |
|---|---|
| `UiPropertyChange(object Target, object? OldValue, object? NewValue)` | An object with another value of a property than before. |

| Property | Type | About |
|---|---|---|
| `NewValue` | `object?` |  |
| `OldValue` | `object?` |  |
| `Target` | `object` |  |


## UiPropertyChangedEventArgs

`sealed class UiPropertyChangedEventArgs : EventArgs`

What was edited in a `UiPropertyGrid`.

| Constructor | About |
|---|---|
| `UiPropertyChangedEventArgs(UiPropertyItem item, object? oldValue, object? newValue, IReadOnlyList<UiPropertyChange>? changes = null)` | What was edited in a `UiPropertyGrid`. |

| Property | Type | About |
|---|---|---|
| `Changes` | `IReadOnlyList<UiPropertyChange>` | The objects that changed, each with its old value, for undo. |
| `Item` | `UiPropertyItem` |  |
| `NewValue` | `object?` |  |
| `OldValue` | `object?` | Null when several objects had different values. |


## UiPropertyChoice

`sealed record UiPropertyChoice`

A choice of a `UiPropertyItem`. The value is null for the one that chooses nothing.

| Constructor | About |
|---|---|
| `UiPropertyChoice(object? Value, string Text)` | A choice of a `UiPropertyItem`. The value is null for the one that chooses nothing. |

| Property | Type | About |
|---|---|---|
| `Text` | `string` |  |
| `Value` | `object?` |  |


## UiPropertyEditor

`class UiPropertyEditor`

Editor for some properties of a `UiPropertyGrid` or `UiDataForm`. The template binds to a `UiPropertyItem`: its Value, Text or Number.

| Property | Type | About |
|---|---|---|
| `PropertyName` | `string?` | Only for the property of this name. |
| `PropertyType` | `Type?` | Only for properties of this type or one made from it. |
| `Template` | `DataTemplate?` |  |


## UiPropertyGrid

`class UiPropertyGrid : Control`

Shows and edits the properties of an object, with an editor for each type. The attributes Category, DisplayName, Description, ReadOnly, Browsable and Range of the properties count.

| Property | Type | About |
|---|---|---|
| `Editors` | `ObservableCollection<UiPropertyEditor>` | Editors of your own. The first that suits a property goes before the standard one. |
| `Groups` | `IReadOnlyList<UiPropertyGroup>` | The rows on show. |
| `IsReadOnly` | `bool` |  |
| `NameWidth` | `GridLength` | Width of the names. The editors have three stars. |
| `SearchText` | `string` | Shows only the rows with this in their name or category. |
| `SelectedObject` | `object?` |  |
| `SelectedObjects` | `IEnumerable?` | Several objects to edit at once, such as the SelectedItems of a table, whose changes the grid follows. It shows the properties that all of them have with the same name and type, and an edit goes into all of them. Goes before `UiPropertyGrid.SelectedObject`, unless it is empty. |
| `ShowCategories` | `bool` | Puts the rows under their category. Default: `True`. |
| `ShowSearch` | `bool` | Default: `True`. |

| Method | About |
|---|---|
| `void CommitEdit()` | Takes what is being typed. This happens by itself on Enter, when the focus leaves and before another object is shown. |

| Event | About |
|---|---|
| `PropertyValueChanged` | Raised after an edit in the grid, for undo and for marking a document as changed. |


## UiPropertyGroup

`sealed class UiPropertyGroup`

Rows of one category of a `UiPropertyGrid`.

| Property | Type | About |
|---|---|---|
| `IsExpanded` | `bool` | Remembered by the grid for the next object. |
| `Items` | `IReadOnlyList<UiPropertyItem>` |  |
| `Name` | `string?` | The category, or null when the grid shows none. |


## UiPropertyItem

`sealed class UiPropertyItem`

A row of a `UiPropertyGrid` or a field of a `UiDataForm`, and what an editor template binds to.

| Property | Type | About |
|---|---|---|
| `Category` | `string` |  |
| `ChoiceItem` | `UiPropertyChoice?` | The one of the `UiPropertyItem.ChoiceItems` that is the value. |
| `ChoiceItems` | `IReadOnlyList<UiPropertyChoice>?` | The `UiPropertyItem.Choices` with their texts, and one to choose nothing where the property can be null. Null without choices. |
| `Choices` | `IEnumerable?` | The values of an enum, or yes and no for a bool that can be empty. Otherwise null. |
| `Date` | `DateTime?` | The day of a DateTime or DateOnly. Setting it keeps the time of day. |
| `Description` | `string?` | Null when the property has none. |
| `DisplayName` | `string` |  |
| `Error` | `string?` | Why the last edit was not taken, or what the object says about its value through IDataErrorInfo. In a `UiDataForm` also what its validation attributes and INotifyDataErrorInfo say. |
| `IsEditable` | `bool` |  |
| `IsMixed` | `bool` | True when the grid shows several objects, and they have different values. The value is null then, and an edit goes into all of them. |
| `IsReadOnly` | `bool` |  |
| `IsRequired` | `bool` | True for a property with the attribute Required. |
| `Maximum` | `decimal?` |  |
| `Minimum` | `decimal?` | Lowest number, from a Range attribute or the type. |
| `Name` | `string` | Name of the property in the code. |
| `Number` | `decimal?` | The value of a number property. Held between `UiPropertyItem.Minimum` and `UiPropertyItem.Maximum`. |
| `Placeholder` | `string?` | What an editor says while it is empty. |
| `Text` | `string` | The value as text of the current culture. |
| `Unit` | `string?` | What the number is in, from the `UnitAttribute` of the property, such as "mm". Null without one. |
| `Value` | `object?` | The value. A value that the object refuses leaves the old one, and sets `UiPropertyItem.Error`. |
| `ValueType` | `Type` | Type of the value, without Nullable. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## UiRangeSlider

`class UiRangeSlider : Control`

Slider with two thumbs, for a range. The arrow keys move the focused thumb by a step, Page Up and Page Down by ten, Home and End as far as it goes. A click on the track moves the nearest thumb.

| Property | Type | About |
|---|---|---|
| `LowerValue` | `double` | Start of the range. Never above `UiRangeSlider.UpperValue`, which goes first when both are set. Default: `0`. |
| `Maximum` | `double` | Default: `100`. |
| `Minimum` | `double` | Default: `0`. |
| `Step` | `double` | The values are whole steps from the minimum on. Zero allows any value. Default: `1`. |
| `UpperValue` | `double` | End of the range. Default: `100`. |

| Event | About |
|---|---|
| `RangeChanged` | Raised for each change of either end, also during a drag. |


## UiStep

`class UiStep : Button`

Step of `UiSteps`. Its content is the title.

| Property | Type | About |
|---|---|---|
| `CanChoose` | `bool` | True when a click goes back to this step. |
| `Description` | `string?` | Smaller text under the title. |
| `HasError` | `bool` | Marks a step in which something is wrong. |
| `IsFirst` | `bool` |  |
| `IsLast` | `bool` |  |
| `Number` | `int` | From 1. Default: `1`. |
| `Orientation` | `Orientation` | Default: `Horizontal`. |
| `State` | `UiStepState` | Default: `Upcoming`. |


## UiStepClickEventArgs

`sealed class UiStepClickEventArgs : EventArgs`

The step that the user chose in `UiSteps`.

| Constructor | About |
|---|---|
| `UiStepClickEventArgs(int index)` | The step that the user chose in `UiSteps`. |

| Property | Type | About |
|---|---|---|
| `Handled` | `bool` | Set this to keep `UiSteps.CurrentIndex` as it is. |
| `Index` | `int` |  |


## UiStepState

`enum UiStepState`

Where the work is with a `UiStep`.

| Value | About |
|---|---|
| `Upcoming` |  |
| `Current` |  |
| `Done` |  |


## UiSteps

`class UiSteps : ItemsControl`

Shows how far some work is: the steps done, the one under way and those to come.

| Property | Type | About |
|---|---|---|
| `CanGoBack` | `bool` | Lets the user choose a step that is done, to go back to it. |
| `CurrentIndex` | `int` | The step under way, from 0. The number of steps when all are done, and -1 before the first. Default: `0`. |
| `Orientation` | `Orientation` | Default: `Horizontal`. |

| Event | About |
|---|---|
| `StepClick` | Raised when the user chooses a step to go back to. Set Handled to stay, or to move in your own way. |


## UiSuggestField

`class UiSuggestField : UiTextField`

Text field that suggests values while the user types. The focus stays in the text: Up and Down go through the list, Enter takes the chosen line or else what was typed, Escape closes the list. F4 and Alt+Down open it without typing.

| Property | Type | About |
|---|---|---|
| `DetailMember` | `string?` | Property to show in a muted color at the right, such as a type. |
| `DisplayMember` | `string?` | Property of the items to show. Without it, the text of the item itself. |
| `Hint` | `string?` | Line under the list. |
| `IsDropDownOpen` | `bool` | Opens only when there is something to suggest. |
| `IsFiltered` | `bool` | Shows only what has the typed text in it. Turn it off to fill `UiSuggestField.ItemsSource` yourself on each change of the text. Default: `True`. |
| `ItemsSource` | `IEnumerable?` | Texts, or objects that the members below read. |
| `OnlyFromList` | `bool` | Takes no other text than that of an item. An empty field stays allowed. |
| `Suggestions` | `IReadOnlyList<UiSuggestion>` | The lines in the list. |
| `TabTakesFirst` | `bool` | Lets Tab take the first line when none is chosen. With `UiSuggestField.OnlyFromList` it always does. |
| `TextMember` | `string?` | Property that goes into the field, where that is not what the list shows. |

| Event | About |
|---|---|
| `SuggestionChosen` | The user took a line of the list. Its text is in the field already. |


## UiSuggestion

`sealed class UiSuggestion`

A line in the list of a `UiSuggestField`.

| Property | Type | About |
|---|---|---|
| `Detail` | `string?` |  |
| `Item` | `object` |  |
| `Label` | `string` |  |
| `Text` | `string` | What goes into the field. |


## UiSuggestionEventArgs

`sealed class UiSuggestionEventArgs : RoutedEventArgs`

| Property | Type | About |
|---|---|---|
| `Item` | `object` | The object of ItemsSource. |


## UiTextField

`class UiTextField : TextBox`

Text field with a label, messages, and an optional clear button and character counter.

| Property | Type | About |
|---|---|---|
| `CharacterCountText` | `string?` |  |
| `ErrorText` | `string?` |  |
| `HelperText` | `string?` |  |
| `Icon` | `string?` |  |
| `IsRequired` | `bool` |  |
| `Label` | `string?` |  |
| `Placeholder` | `string?` |  |
| `Prefix` | `string?` |  |
| `ShowCharacterCount` | `bool` | Shows the length, and the limit when MaxLength is set. |
| `ShowClearButton` | `bool` |  |
| `Suffix` | `string?` |  |


## UiTile

`class UiTile : ButtonBase`

Tile of a `UiTileBoard`, with a header, a large value, a small text and content of any kind. A click leads on.

| Property | Type | About |
|---|---|---|
| `Columns` | `int` | Width in columns. On a narrow board it is as many as there are. Default: `1`. |
| `Detail` | `string?` | Small text at the bottom. |
| `Header` | `string?` |  |
| `Icon` | `string?` | Icon before the header, from `Glyphs`. |
| `IsClickable` | `bool` | False for a tile that only shows something. Default: `True`. |
| `IsDragged` | `bool` | True while the user drags it. |
| `Rows` | `int` | Height in rows. Default: `1`. |
| `TileId` | `string?` | Name in saved layouts. Never change it. |
| `Tone` | `Tone` | Colors the edge, the icon and the value. Say the same in words, since not everybody sees it. Default: `Neutral`. |
| `Value` | `string?` | Large text, such as a number. |


## UiTileBoard

`class UiTileBoard : ItemsControl`

Tiles in columns that fill the width, for a first page with numbers, charts and ways on. The user can put them in another order.

| Property | Type | About |
|---|---|---|
| `AllowMove` | `bool` | Lets the user drag tiles, and move the one with the focus with Alt and an arrow key. |
| `Gap` | `double` | Default: `12`. |
| `TileHeight` | `double` | Height of a tile of one row. Default: `120`. |
| `TileWidth` | `double` | Least width of a tile of one column. The columns grow to fill the board. Default: `180`. |
| `Tiles` | `IReadOnlyList<UiTile>` | The tiles as they are on the board. |

| Method | About |
|---|---|
| `void LoadLayout(string layout)` | Puts the tiles in a saved order. Those that it does not have come after the others, and an id without a tile is skipped. |
| `void Move(UiTile tile, int index)` | Puts a tile at another place among the `UiTileBoard.Tiles`. |
| `string SaveLayout()` | The order of the tiles that have a `UiTile.TileId`, as text for the settings of the app. |

| Event | About |
|---|---|
| `LayoutChanged` | Raised after the user moved a tile. Save the layout here. |


## UiTimeField

`class UiTimeField : UiDropDownField`

Field for a time of day. Takes short forms such as "930" and "9 pm", and has a list of times. Typed text counts from Enter or when the focus leaves; text that is no time reverts. Up and Down go to the next time of the list, Page Up and Page Down go an hour.

| Property | Type | About |
|---|---|---|
| `Format` | `string?` | A .NET time format such as "HH:mm". Without it, the short time of the current culture. |
| `Maximum` | `TimeOnly?` |  |
| `Minimum` | `TimeOnly?` | Earliest time. The list starts here. |
| `Step` | `TimeSpan` | Time between two entries of the list, half an hour unless set. Any other time can be typed. Default: `00:30:00`. |
| `Value` | `TimeOnly?` |  |

| Method | About |
|---|---|
| `void Commit()` | Takes the typed text as the value. |

| Event | About |
|---|---|
| `ValueChanged` |  |


## UiToggleSwitch

`class UiToggleSwitch : ToggleButton`

On/off switch. Content is the caption.


## UiTranslationEditor

`class UiTranslationEditor : UiTable`

A table to translate the texts of an app: the English text, the translation, and whether it is missing or has a mistake. It reads and writes the files of `UiTranslationEditor.Folder`. Export and import send the texts to a translator as an Excel or CSV file and bring them back.

The app shows the new texts after its next start.

| Property | Type | About |
|---|---|---|
| `CanImportRows` | `bool` |  |
| `Current` | `TextTable?` | The texts on screen, or null when there is no language. |
| `Folder` | `string?` | The folder with one file for each language, as for `TextTable`. Take the one in your source code, so that the translations get into the next version. |
| `IsModified` | `bool` | Whether a language has changes that are not saved. |
| `OnlyOpen` | `bool` | Shows only the texts that are missing or have a mistake. A row that gets its translation stays until the list is filled again. |
| `TextLanguage` | `string?` | The language to translate into, such as `de`. The first of the folder when it is not set. |
| `Texts` | `IEnumerable<string>?` | The texts of the app, such as those from `TextScanner`. Those that are not in the files yet are shown too. Null shows what is in the files, and the texts of the library. |

| Method | About |
|---|---|
| `void AddLanguage(string language)` | Starts a new language and shows it. Its file is made by `UiTranslationEditor.Save`. One that is there already is shown. |
| `void Reload()` | Reads the files again. Changes that are not saved are lost. |
| `bool Save()` | Writes the files of all languages that were changed. False when a cell is being edited and does not close. |

| Event | About |
|---|---|
| `Saved` | After the files were written. |


## UiWindow

`class UiWindow : Window`

Window with a themed title bar.

| Property | Type | About |
|---|---|---|
| `MaximizedInset` | `Thickness` | A maximized window extends past the screen by its resize border; the template insets by this much. |
| `TitleBarContent` | `object?` | Content placed in the title bar, left of the window buttons. |
| `UseDarkFrame` | `bool` | Asks Windows for a dark frame. Set by the theme. |


## UiWizard

`class UiWizard : ItemsControl`

Leads the user through some pages, with Back, Next and Finish. Enter goes on, and Esc cancels.

| Property | Type | About |
|---|---|---|
| `BackText` | `string` | Default: `"Back"`. |
| `CancelCommand` | `ICommand?` | Runs after `UiWizard.Canceled`. |
| `CancelText` | `string` | Default: `"Cancel"`. |
| `CurrentIndex` | `int` | The page on show, from 0. Setting it goes there without a check, and without `UiWizard.Leaving`. Default: `0`. |
| `CurrentPage` | `UiWizardPage?` |  |
| `FinishCommand` | `ICommand?` | Runs after `UiWizard.Finished`. While it cannot run, the last page has no way on. |
| `FinishText` | `string` | Text of the Next button on the last page, such as "Create project". Default: `"Finish"`. |
| `NextText` | `string` | Default: `"Next"`. |
| `ShowCancel` | `bool` | Has a Cancel button. Without it, Esc does nothing either. Default: `True`. |
| `ShowSteps` | `bool` | Shows the titles of the pages as steps. The user can choose an earlier one. Default: `True`. |
| `StepsOrientation` | `Orientation` | Horizontal puts the steps above the page, Vertical to the left of it. Default: `Horizontal`. |

| Method | About |
|---|---|
| `bool Back()` | Goes to the page before. False when there is none, or when the page may not be left. |
| `void Cancel()` | Does what the Cancel button does. |
| `bool Next()` | Goes to the next page, or finishes on the last. False when the page may not be left. |

| Event | About |
|---|---|
| `Canceled` | Raised by the Cancel button and Esc. The wizard does nothing else. |
| `Finished` | Raised when the last page is done. The wizard stays as it is, so the app closes its window. |
| `Leaving` | Raised before the user leaves a page, also to finish. Set Cancel to stay. |
| `PageChanged` | Raised when another page shows. |


## UiWizardLeavingEventArgs

`sealed class UiWizardLeavingEventArgs : CancelEventArgs`

The user is about to leave a page of a `UiWizard`.

| Constructor | About |
|---|---|
| `UiWizardLeavingEventArgs(UiWizardPage page, UiWizardPage? target, bool isForward)` | The user is about to leave a page of a `UiWizard`. |

| Property | Type | About |
|---|---|---|
| `IsForward` | `bool` | True for Next and Finish. Checks are for these: let the user go back with errors. |
| `Page` | `UiWizardPage` |  |
| `Target` | `UiWizardPage?` | Where the user goes, or null to finish. |


## UiWizardPage

`class UiWizardPage : HeaderedContentControl`

Page of a `UiWizard`. Its header is the title.

| Property | Type | About |
|---|---|---|
| `CanGoNext` | `bool` | False disables Next. Bind it to what the page needs, and say on the page what is missing. Default: `True`. |
| `Description` | `string?` | What to do on the page, under its title. |
| `IsCurrent` | `bool` |  |
| `IsIncluded` | `bool` | False leaves the page out, for example when an earlier answer makes it needless. Default: `True`. |
| `ShortTitle` | `string?` | Title among the steps, when the header is too long for that. |
| `StepTitle` | `string` | The short title, or else the header as text. |


## UiZoomSurface

`abstract class UiZoomSurface : FrameworkElement`

A drawing that can be zoomed with Ctrl+wheel and panned by dragging, with any mouse button.

| Property | Type | About |
|---|---|---|
| `Zoom` | `double` |  |

| Method | About |
|---|---|
| `void Fit()` |  |
| `void ZoomBy(double factor)` |  |


## UnitAttribute

`sealed class UnitAttribute : Attribute`

What the number of a property is in, such as "mm". The property grid and the data form show it in the field.

| Constructor | About |
|---|---|
| `UnitAttribute(string unit)` | What the number of a property is in, such as "mm". The property grid and the data form show it in the field. |

| Property | Type | About |
|---|---|---|
| `Unit` | `string` |  |


## WindowMemory

`static class WindowMemory`

Opens a window where the user left it: `<Window ui:WindowMemory.Name="Main">`. It remembers the place, the size and whether the window filled the screen. A place on a screen that is not there any more is moved to one that is.

| Property | Type | About |
|---|---|---|
| `Folder` (static) | `string` | Where the places are stored, one small file for each name. By default in the local data of the user, in a folder with the name of the app. |

| Attached property | Type | About |
|---|---|---|
| `WindowMemory.Name` | `string` |  |

| Method | About |
|---|---|
| `string? GetPlace(Window window)` (static) | The place of a window as a short text, for an app that stores it with its own settings. Null while the window is not open. |
| `bool SetPlace(Window window, string? place)` (static) | Puts a window where `WindowMemory.GetPlace` said. Do it in `OnSourceInitialized` or later. False when the text says nothing. |

