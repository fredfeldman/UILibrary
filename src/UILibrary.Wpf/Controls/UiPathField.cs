using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;

namespace UILibrary.Wpf.Controls;

/// <summary>What a <see cref="UiPathField"/> asks for.</summary>
public enum UiPathKind
{
    /// <summary>A file to read.</summary>
    OpenFile,
    /// <summary>A file to write, which may be new.</summary>
    SaveFile,
    Folder,
}

/// <summary>
/// Text field for the path of a file or folder. The button, F4 and Alt+Down open the dialog of Windows, and a file can be dropped on the field.
/// The path is in Text.
/// </summary>
[TemplatePart(Name = "PART_Browse", Type = typeof(ButtonBase))]
public class UiPathField : UiTextField
{
    private string? _missing; // the error that this field has set itself

    static UiPathField() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPathField), new FrameworkPropertyMetadata(typeof(UiPathField)));

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(UiPathKind), typeof(UiPathField), new PropertyMetadata(UiPathKind.OpenFile, (d, _) => ((UiPathField)d).Check()));
    public static readonly DependencyProperty FilterProperty = DependencyProperty.Register(
        nameof(Filter), typeof(string), typeof(UiPathField), new PropertyMetadata(null));
    public static readonly DependencyProperty DialogTitleProperty = DependencyProperty.Register(
        nameof(DialogTitle), typeof(string), typeof(UiPathField), new PropertyMetadata(null));
    public static readonly DependencyProperty StartFolderProperty = DependencyProperty.Register(
        nameof(StartFolder), typeof(string), typeof(UiPathField), new PropertyMetadata(null));
    public static readonly DependencyProperty MustExistProperty = DependencyProperty.Register(
        nameof(MustExist), typeof(bool), typeof(UiPathField), new PropertyMetadata(false, (d, _) => ((UiPathField)d).Check()));

    public UiPathKind Kind { get => (UiPathKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>File types of the dialog, such as "Drawings (*.dwg)|*.dwg|All files|*.*".</summary>
    public string? Filter { get => (string?)GetValue(FilterProperty); set => SetValue(FilterProperty, value); }
    /// <summary>Title of the dialog. Without it the label is used.</summary>
    public string? DialogTitle { get => (string?)GetValue(DialogTitleProperty); set => SetValue(DialogTitleProperty, value); }
    /// <summary>Where the dialog starts while the field has no path of its own.</summary>
    public string? StartFolder { get => (string?)GetValue(StartFolderProperty); set => SetValue(StartFolderProperty, value); }
    /// <summary>Shows an error for a path that is not there. For a file to write, its folder has to be there.</summary>
    public bool MustExist { get => (bool)GetValue(MustExistProperty); set => SetValue(MustExistProperty, value); }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Browse") is ButtonBase browse) browse.Click += (_, _) => Browse();
    }

    /// <summary>Lets the user choose a path in the dialog of Windows.</summary>
    public void Browse()
    {
        if (IsReadOnly || !IsEnabled) return;
        Focus();
        if (ShowDialog(CreateDialog()) is { } path) Take(path);
    }

    /// <summary>Shows the dialog, and gives the chosen path or null. Override it to change the dialog or to use another one.</summary>
    protected virtual string? ShowDialog(CommonItemDialog dialog)
    {
        var chosen = Window.GetWindow(this) is { } window ? dialog.ShowDialog(window) : dialog.ShowDialog();
        if (chosen != true) return null;
        return dialog is OpenFolderDialog folder ? folder.FolderName : ((FileDialog)dialog).FileName;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled) return;
        if (e.Key == Key.F4 || e.Key == Key.System && e.SystemKey == Key.Down)
        {
            Browse();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter) Commit(); // not handled, so default buttons still work
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Commit();
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        if (IsKeyboardFocused) ShowMissing(null); // no error while typing
        else Check();
    }

    protected override void OnPreviewDragOver(DragEventArgs e)
    {
        base.OnPreviewDragOver(e);
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return; // text is dropped as in any text box
        e.Effects = Dropped(e.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    protected override void OnPreviewDrop(DragEventArgs e)
    {
        base.OnPreviewDrop(e);
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (Dropped(e.Data) is { } path) Take(path);
        e.Handled = true;
    }

    /// <summary>The first dropped file or folder that the field can take.</summary>
    internal string? Dropped(IDataObject data) => IsReadOnly ? null
        : (data.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(path => Directory.Exists(path) == (Kind == UiPathKind.Folder));

    internal CommonItemDialog CreateDialog()
    {
        CommonItemDialog dialog = Kind switch
        {
            UiPathKind.Folder => new OpenFolderDialog(),
            UiPathKind.SaveFile => new SaveFileDialog { Filter = Filter ?? "", AddExtension = true },
            _ => new OpenFileDialog { Filter = Filter ?? "" },
        };
        dialog.Title = DialogTitle ?? Label ?? "";
        var path = Clean(Text);
        // A relative path has no meaning here: what it starts from is up to the app.
        var folder = !Path.IsPathFullyQualified(path) ? null : Kind == UiPathKind.Folder ? path : Path.GetDirectoryName(path);
        while (folder is not null && !Directory.Exists(folder)) folder = Path.GetDirectoryName(folder);
        folder ??= Directory.Exists(StartFolder) ? StartFolder : null;
        if (folder is not null) dialog.InitialDirectory = Path.GetFullPath(folder);
        if (dialog is FileDialog file && Path.GetFileName(path) is { } name && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0) file.FileName = name;
        return dialog;
    }

    private void Take(string path)
    {
        SetCurrentValue(TextProperty, path);
        CaretIndex = path.Length; // the name is at the end
        UpdateSource();
        Check();
    }

    private void Commit()
    {
        var path = Clean(Text);
        if (path != Text)
        {
            SetCurrentValue(TextProperty, path);
            UpdateSource();
        }
        Check();
    }

    /// <summary>Explorer copies a path with quotes around it.</summary>
    private static string Clean(string text)
    {
        text = text.Trim();
        return text.Length > 1 && text[0] == '"' && text[^1] == '"' ? text[1..^1].Trim() : text;
    }

    private void Check()
    {
        var (path, kind) = (Clean(Text), Kind);
        if (!MustExist || path == "")
        {
            ShowMissing(null);
            return;
        }
        // Not on this thread: a server that is off takes many seconds to answer.
        Task.Run(() =>
        {
            var found = Exists(path, kind);
            Dispatcher.BeginInvoke(() =>
            {
                if (!MustExist || path != Clean(Text) || kind != Kind) return; // a later check answers
                ShowMissing(found ? null : kind == UiPathKind.OpenFile ? UiTexts.Get("This file does not exist") : UiTexts.Get("This folder does not exist"));
            });
        });
    }

    private static bool Exists(string path, UiPathKind kind) => kind switch
    {
        UiPathKind.OpenFile => File.Exists(path),
        UiPathKind.SaveFile => Path.GetDirectoryName(path) is { } folder && (folder == "" || Directory.Exists(folder)),
        _ => Directory.Exists(path),
    };

    /// <summary>Leaves an error of the app alone.</summary>
    private void ShowMissing(string? error)
    {
        if (ErrorText == _missing || string.IsNullOrEmpty(ErrorText))
        {
            if (ErrorText != error) SetCurrentValue(ErrorTextProperty, error);
            _missing = error;
        }
        else _missing = null;
    }
}
