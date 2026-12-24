# Busy cover, notifications and messages

[All documentation](README.md)

## Busy cover

`UiBusyCover` goes around what must wait: a page, a card or a whole window.

```xml
<ui:UiBusyCover IsBusy="{Binding IsReading}" Message="Reading sheets" Progress="{Binding Percent}" CancelCommand="{Binding Cancel}">
  <ui:UiTable ItemsSource="{Binding Sheets}" />
</ui:UiBusyCover>
```

- The content takes no mouse and no keys as soon as `IsBusy` is true. The cover shows after `Delay`, 0.3 seconds, so short work does not flash.
- `Progress` goes from 0 to 100. Leave it null when it is not known.
- Without `CancelCommand` there is no Cancel button. The command only asks the work to stop: set `IsBusy` to false once it has.
- The focus returns to where it was, unless the user went elsewhere.
- The content fades to the `Background`. Set it to `{DynamicResource Ui.Brush.Surface}` inside a card.

The work itself must not run on the thread of the window, or nothing can draw. Set `IsBusy` back in a `finally`:

```csharp
Cover.IsBusy = true;
try { await Task.Run(() => project.Read(path)); }
finally { Cover.IsBusy = false; }
```

Everything outside the cover keeps working, and so do the shortcuts of the window once the cover shows.

## Notifications

`UiNotifications` shows short messages in the lower right corner. Put it last in the grid it lies over. The mouse goes through beside the messages.

```xml
<Grid>
  <ContentPresenter />
  <ui:UiNotifications x:Name="Messages" />
</Grid>
```

```csharp
Messages.Show("Pump panel is saved.", Tone.Success);
Messages.Show("The controller does not answer.", Tone.Danger, "No connection");
Messages.Show("Contactor -K1 is deleted.", actionText: "Undo", action: Undo);
```

| Message | Stays for |
|---|---|
| `Warning` and `Danger` | Until it is closed |
| With a button | 10 seconds |
| Others | 5 seconds |

- `Duration` of the `Notification` that `Show` returns sets another time. Zero or less stays.
- No time runs out while the mouse or the focus is on a message, or while the messages are out of sight.
- The same message again, without a button, is counted on the one that is there.
- The newest four show, or as many as `MaxShown` says. The others are counted above them, with a button that closes all.
- Change the `Text` or `Tone` of a message while it shows to say how something went on.
- Esc closes the message with the focus.

A view model can own the messages. Make a `NotificationList`, call `Show` on it from the thread of the window, and bind it:

```xml
<ui:UiNotifications Messages="{Binding Notifications}" />
```

A message can be missed, so do not use one for alarms: those belong in a [`UiAlarmPanel`](instruments.md). Both controls tell screen readers what they show.

## Message window

`UiMessage` shows a message or asks a question in a window with the theme of the app, and waits for the answer. Use it instead of `MessageBox`, which ignores the theme.

```csharp
UiMessage.Show(this, "The controller does not answer.", "No connection", Tone.Warning);

if (UiMessage.Confirm(this, "Remove the sheet with its 14 devices?", "Pump panel", "Remove sheet", tone: Tone.Danger)) Remove();

switch (UiMessage.Ask(this, "Save the changes?", "Pump panel", ["Save", "Do not save", "Cancel"]))
{
    case 0: Save(); break;
    case 2: return;
}
```

- The first argument is the window or a control in it. The message is over that window and has its theme.
- `Ask` gives the index of the button. The last one counts as cancel: Escape and closing the window choose it.
- Enter chooses the first button. Where a mistake cannot be undone, set `defaultButton` to the last one.
- The tone gives the icon. With `Danger` and more than one button, the first button is red.
- Name the buttons after what they do, not Yes and No.
- Long text scrolls. Ctrl+C copies all of it.
