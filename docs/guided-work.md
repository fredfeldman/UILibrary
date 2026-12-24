# Wizard, step progress, breadcrumb and data form

[All documentation](README.md)

![The four controls on the demo page](images/guided-work.png)

## Wizard

`UiWizard` leads the user through pages, for work that has an order, such as starting a project.

```xml
<ui:UiWizard FinishText="Create project" FinishCommand="{Binding Create}" CancelCommand="{Binding Close}">
  <ui:UiWizardPage Header="What is the project called?" ShortTitle="Name" CanGoNext="{Binding HasName}">
    <ui:UiTextField Label="Project" Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}" />
  </ui:UiWizardPage>
  <ui:UiWizardPage Header="How are the motors protected?" ShortTitle="Motors" IsIncluded="{Binding HasMotors}">
    <TextBlock Text="Only for projects with motors" />
  </ui:UiWizardPage>
</ui:UiWizard>
```

- Next stays on the page while a field there shows an error, and puts the focus on the first one. Fields out of sight do not count. A [data form](#data-form) on the page is saved first.
- `CanGoNext="False"` disables Next. Say on the page what is missing.
- `IsIncluded="False"` leaves a page out, also among the steps.
- `Leaving` comes before the user leaves a page. Set `Cancel` to stay. `IsForward` is true for Next and Finish, and `Target` is null to finish.
- The steps are the titles of the pages. The user can click an earlier one. `StepsOrientation="Vertical"` puts them on the left, and `ShowSteps="False"` takes them away.
- Enter goes on and Esc cancels, unless the field with the focus uses the key itself.
- The wizard does not close anything. Do that in `Finished` and `Canceled`, or in the commands:

```csharp
Wizard.Finished += (_, _) => DialogResult = true;
Wizard.Canceled += (_, _) => DialogResult = false;
```

A check that takes time, such as asking a server, sets `Cancel` in `Leaving`, and goes on in code when the answer is there. `CurrentIndex` moves without any check. It counts all pages, also those left out.

## Step progress

`UiSteps` shows how far something is. The wizard uses it, and it also stands alone.

```xml
<ui:UiSteps CurrentIndex="{Binding Stage}">
  <ui:UiStep Content="Draft" />
  <ui:UiStep Content="Checked" Description="By a second person" />
  <ui:UiStep Content="Released" />
</ui:UiSteps>
```

- The steps before `CurrentIndex` are done. The number of steps means that all are done, and -1 that none has begun.
- `HasError` marks a step in which something is wrong.
- With `CanGoBack="True"` a click on a step that is done goes back to it. `StepClick` comes first: set `Handled` to stay.
- `Orientation="Vertical"` puts the steps under each other.

## Breadcrumb

`UiBreadcrumb` shows the way to where the user is. The last item is the place itself, and the others lead back.

```xml
<ui:UiBreadcrumb ItemsSource="{Binding Way}" DisplayMemberPath="Name" Command="{Binding GoTo}" />
```

- `Command` runs with the chosen item, and `ItemClick` gives it with its index. The breadcrumb does not change by itself: set the new way once the app is there.
- When there is no room for all, the first items go into a menu at the start. The last one always shows.

## Data form

`UiDataForm` edits one object, with a field for each property.

```xml
<ui:UiDataForm Item="{Binding SelectedPart, Mode=TwoWay}" ItemsSource="{Binding Parts}" SaveCommand="{Binding Store}" />
```

It has the same editors as the [property grid](property-grid.md#property-grid), reads the same attributes and takes the same `Editors`. Use the property grid in a narrow pane beside a drawing, and the form for filling in something
new, or where the user has to save.

| Attribute | In the form |
|---|---|
| `Required` | A star at the name, and an error without a value |
| `StringLength`, `RegularExpression`, `Range` and others for validation | An error with their message |
| `DataType(DataType.MultilineText)` | A field of several lines, as wide as the form |
| `Description` | Small text under the field |

- The object gets each value as soon as the field takes it, so everything else that shows the object follows. Cancel puts all values back.
- Save is ready after the first edit. It checks all fields and stays with the first that has an error. Then come `Saving`, which can still stop it, `Saved` and `SaveCommand`. Write to a file or a database there.
- Errors also come from setters that throw, `IDataErrorInfo` and `INotifyDataErrorInfo`.
- An object with `IEditableObject` does its own keeping and putting back. Without it, the form remembers the values of all properties. It does not look inside lists and other objects in them.
- `ItemsSource` adds Previous and Next, which save first. The form does not add or delete objects.
- When `Item` changes from outside with edits open, they are saved if they pass the checks. Otherwise the old values come back.
- `Properties="Tag,Kind,Note"` shows only these, in this order.
- `Columns` sets how many fields are next to each other. By default as many as fit with a `ColumnWidth` of 260.
- Enter takes the value of a field, Ctrl+Enter saves, and Esc takes back first what is being typed and then all edits.
