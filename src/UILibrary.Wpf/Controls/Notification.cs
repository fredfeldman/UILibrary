using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace UILibrary.Wpf.Controls;

/// <summary>A message to the user. It may change while it is on show; its time then starts again.</summary>
public class Notification : INotifyPropertyChanged
{
    private string? _title, _actionText;
    private string _text = "";
    private Tone _tone;
    private Action? _action;
    private TimeSpan? _duration;
    private int _count = 1;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string? Title { get => _title; set => Set(ref _title, value); }
    public string Text { get => _text; set => Set(ref _text, value); }
    /// <summary>Gives the color and the icon.</summary>
    public Tone Tone { get => _tone; set => Set(ref _tone, value); }
    /// <summary>Text of a button that runs <see cref="Action"/> and closes the message.</summary>
    public string? ActionText { get => _actionText; set => Set(ref _actionText, value); }
    public Action? Action { get => _action; set => Set(ref _action, value); }
    /// <summary>
    /// Time on show. Zero or less stays until it is closed. Null, the start value, means that warnings and errors stay, a message with a button
    /// has 10 seconds, and others have 5.
    /// </summary>
    public TimeSpan? Duration { get => _duration; set => Set(ref _duration, value); }
    /// <summary>How often the same message came while it was on show.</summary>
    public int Count { get => _count; internal set => Set(ref _count, value); }

    internal TimeSpan TimeOnShow => Duration ?? (Tone is Tone.Warning or Tone.Danger ? TimeSpan.Zero : TimeSpan.FromSeconds(string.IsNullOrEmpty(ActionText) ? 5 : 10));

    public override string ToString() => string.IsNullOrEmpty(Title) ? Text : $"{Title}: {Text}";

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(name));
    }
}

/// <summary>The messages of a <see cref="UiNotifications"/>, oldest first. A view model can have one. Change it on the thread of the window.</summary>
public class NotificationList : ObservableCollection<Notification>
{
    /// <summary>Shows a message. One that is there already, without a button, is counted instead of shown twice.</summary>
    /// <returns>The message, to change or remove it later.</returns>
    public Notification Show(string text, Tone tone = Tone.Neutral, string? title = null, string? actionText = null, Action? action = null)
    {
        if (action is null && actionText is null
            && this.FirstOrDefault(n => n.Text == text && n.Tone == tone && n.Title == title && n.Action is null && n.ActionText is null) is { } same)
        {
            same.Count++;
            return same;
        }
        var notification = new Notification { Text = text, Tone = tone, Title = title, ActionText = actionText, Action = action };
        Add(notification);
        return notification;
    }
}
