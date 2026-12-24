# Document tabs

[All documentation](README.md)

`UiDocumentTabs` shows open documents as tabs that the user can close. A dot marks unsaved changes, and the app can ask before a tab closes.

```xml
<ui:UiDocumentTabs>
  <ui:UiDocumentTab Header="Start" CanClose="False" ui:UiIcon.Glyph="{x:Static ui:Glyphs.Info}">
    <TextBlock Margin="16" Text="Open a document to begin." />
  </ui:UiDocumentTab>
  <ui:UiDocumentTab Header="Pump control" IsModified="True">
    <TextBox AcceptsReturn="True" />
  </ui:UiDocumentTab>
</ui:UiDocumentTabs>
```

It is a `TabControl`, so `SelectedItem`, `ItemsSource` and the rest work as in WPF. A tab that closes is removed from the items, and the one used before it comes back.

| Property of `UiDocumentTab` | For |
|---|---|
| `Header`, `ui:UiIcon.Glyph` | What the tab shows. A long name ends in dots; give the tab a `ToolTip` with the whole name or the path |
| `IsModified` | Shows the dot. Screen readers say "Unsaved changes" |
| `CanClose` | Whether the user may close it. Code always can |

## Ask first

`TabClosing` comes before a tab closes. Set `Cancel` to keep it:

```csharp
private void OnClosing(object? sender, DocumentClosingEventArgs e)
{
    if (!e.Tab.IsModified) return;
    switch (UiMessage.Ask(this, $"Save the changes to {e.Tab.Header}?", "My app", ["Save", "Do not save", "Cancel"]))
    {
        case 0: e.Cancel = !Save(e.Tab); break; // stays open when saving fails
        case 2: e.Cancel = true; break;
    }
}
```

When several tabs close together, the event comes for each before the first one closes. If one has to stay, all stay. A tab with unsaved changes is selected first, so that the
user sees what the question is about.

When the window closes, ask the same questions:

```csharp
protected override void OnClosing(CancelEventArgs e)
{
    base.OnClosing(e);
    if (!e.Cancel) e.Cancel = !Documents.CloseAllTabs();
}
```

`CloseTab` closes one tab from code and also asks. Both give false when the tabs stay. To close one without a question, remove it from the items.

## Close

| With | Does |
|---|---|
| The button on the tab | Closes it. The selected tab has the button, and others get it under the mouse |
| The middle mouse button on a tab | Closes it |
| Ctrl+F4 | Closes the selected tab, while the keyboard is in the tabs or their content |
| Right click on a tab | A menu with Close, Close others and Close all. A `ContextMenu` of your own on the tab replaces it |

For buttons and menus of the app there are `CloseCommand`, `CloseOthersCommand` and `CloseAllCommand`. Outside the tabs they need a `CommandTarget`:

```xml
<DockPanel>
  <Button DockPanel.Dock="Top" Content="Close all" Command="ui:UiDocumentTabs.CloseAllCommand" CommandTarget="{Binding ElementName=Documents}" />
  <ui:UiDocumentTabs x:Name="Documents" />
</DockPanel>
```

When the tabs do not fit, the mouse wheel moves them, and a button at the right lists them all.

## With view models

```xml
<ui:UiDocumentTabs ItemsSource="{Binding Documents}" SelectedItem="{Binding Current}" DisplayMemberPath="Name">
  <ui:UiDocumentTabs.ItemContainerStyle>
    <Style TargetType="ui:UiDocumentTab" BasedOn="{StaticResource {x:Type ui:UiDocumentTab}}">
      <Setter Property="IsModified" Value="{Binding IsChanged}" />
    </Style>
  </ui:UiDocumentTabs.ItemContainerStyle>
</ui:UiDocumentTabs>
```

A closed document is removed from the list in `ItemsSource`. Use an `ObservableCollection`. If the list cannot change, remove the document yourself in `TabClosed`. `Item` of both
events is the document.

As in every `TabControl` with an `ItemsSource`, all documents share one view, which changes its data context. Text that is not bound, the cursor and the undo steps do not stay
with their document. When they must, add a `UiDocumentTab` with its own content for each document to `Items`.

All members are in the [reference](api/controls.md).
