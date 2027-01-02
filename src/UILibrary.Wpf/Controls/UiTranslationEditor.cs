using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using UILibrary.Wpf.Reports;
using UILibrary.Wpf.Table;

namespace UILibrary.Wpf.Controls;

/// <summary>
/// A table to translate the texts of an app: the English text, the translation, and whether it is missing or has a mistake. It reads and writes the files of <see cref="Folder"/>. Export and import send the texts
/// to a translator as an Excel or CSV file and bring them back.
/// </summary>
/// <remarks>The app shows the new texts after its next start.</remarks>
public class UiTranslationEditor : UiTable
{
    private readonly Dictionary<string, TextTable> _tables = new(StringComparer.OrdinalIgnoreCase);
    private readonly ComboBox _languages = new() { MinWidth = 150, VerticalAlignment = VerticalAlignment.Center };
    private readonly DataGridTextColumn _translation;
    private Row[] _rows = [];
    private bool _isFilling;

    public static readonly DependencyProperty FolderProperty = DependencyProperty.Register(nameof(Folder), typeof(string), typeof(UiTranslationEditor),
        new PropertyMetadata(null, (d, _) => ((UiTranslationEditor)d).Reload()));
    public static readonly DependencyProperty TextsProperty = DependencyProperty.Register(nameof(Texts), typeof(IEnumerable<string>), typeof(UiTranslationEditor),
        new PropertyMetadata(null, (d, _) => ((UiTranslationEditor)d).ShowLanguage()));
    public static readonly DependencyProperty TextLanguageProperty = DependencyProperty.Register(nameof(TextLanguage), typeof(string), typeof(UiTranslationEditor),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((UiTranslationEditor)d).ShowLanguage()));
    public static readonly DependencyProperty OnlyOpenProperty = DependencyProperty.Register(nameof(OnlyOpen), typeof(bool), typeof(UiTranslationEditor),
        new PropertyMetadata(false, (d, _) => ((UiTranslationEditor)d).ShowRows()));

    static UiTranslationEditor()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiTranslationEditor), new FrameworkPropertyMetadata(typeof(UiTranslationEditor)));
        AutoGenerateColumnsProperty.OverrideMetadata(typeof(UiTranslationEditor), new FrameworkPropertyMetadata(false));
    }

    public UiTranslationEditor()
    {
        (AutoGenerateColumns, CanUserAddRows, CanUserDeleteRows, ShowExportButton, ShowImportButton, AllowBlockEdit) = (false, false, false, true, true, true);
        EmptyText = UiTexts.Get("No texts");
        // Long texts and those with several lines.
        var wrap = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap), new Setter(VerticalAlignmentProperty, VerticalAlignment.Center), new Setter(MarginProperty, new Thickness(0, 4, 0, 4)) } };
        DataGridTextColumn Text(string header, string path, double width, bool isReadOnly) => new()
        {
            Header = header, Binding = new Binding(path) { Mode = isReadOnly ? BindingMode.OneWay : BindingMode.TwoWay }, Width = new(width, DataGridLengthUnitType.Star), MinWidth = 120, ElementStyle = wrap, IsReadOnly = isReadOnly,
        };
        Columns.Add(Text(UiTexts.Get("English"), nameof(Row.Text), 3, true));
        Columns.Add(_translation = Text(UiTexts.Get("Translation"), nameof(Row.Translation), 3, false));
        var state = new UiStatusColumn { Header = UiTexts.Get("State"), Binding = new Binding(nameof(Row.State)) { Mode = BindingMode.OneWay }, Width = 130 };
        state.Rules.Add(new StatusRule { Value = UiTexts.Get("In the library"), Tone = Tone.Accent });
        state.Rules.Add(new StatusRule { Value = UiTexts.Get("Translated"), Tone = Tone.Success });
        state.Rules.Add(new StatusRule { Value = UiTexts.Get("Missing"), Tone = Tone.Warning });
        state.Rules.Add(new StatusRule { Value = UiTexts.Get("Mistake"), Tone = Tone.Danger });
        Columns.Add(state);
        Columns.Add(Text(UiTexts.Get("Note"), nameof(Row.Note), 2, true));

        _languages.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, UiTexts.Get("Language"));
        _languages.SelectionChanged += (_, _) => { if (!_isFilling && _languages.SelectedItem is LanguageChoice choice) SetCurrentValue(TextLanguageProperty, choice.Name); };
        var onlyOpen = new CheckBox { Content = UiTexts.Get("Only open ones"), ToolTip = UiTexts.Get("Texts that are missing or have a mistake"), Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        onlyOpen.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(nameof(OnlyOpen)) { Source = this, Mode = BindingMode.TwoWay });
        var save = new Button { Content = UiTexts.Get("Save"), Command = ApplicationCommands.Save, CommandTarget = this, VerticalAlignment = VerticalAlignment.Center };
        save.SetResourceReference(StyleProperty, "Ui.Button.Primary");
        ToolbarContent = new StackPanel { Orientation = Orientation.Horizontal, Children = { _languages, onlyOpen, save } };

        CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, (_, _) => SaveOrTell(), (_, e) => e.CanExecute = IsModified || IsEditing));
    }

    /// <summary>The folder with one file for each language, as for <see cref="TextTable"/>. Take the one in your source code, so that the translations get into the next version.</summary>
    public string? Folder { get => (string?)GetValue(FolderProperty); set => SetValue(FolderProperty, value); }
    /// <summary>The texts of the app, such as those from <see cref="TextScanner"/>. Those that are not in the files yet are shown too. Null shows what is in the files, and the texts of the library.</summary>
    public IEnumerable<string>? Texts { get => (IEnumerable<string>?)GetValue(TextsProperty); set => SetValue(TextsProperty, value); }
    /// <summary>The language to translate into, such as <c>de</c>. The first of the folder when it is not set.</summary>
    public string? TextLanguage { get => (string?)GetValue(TextLanguageProperty); set => SetValue(TextLanguageProperty, value); }
    /// <summary>Shows only the texts that are missing or have a mistake. A row that gets its translation stays until the list is filled again.</summary>
    public bool OnlyOpen { get => (bool)GetValue(OnlyOpenProperty); set => SetValue(OnlyOpenProperty, value); }

    /// <summary>Whether a language has changes that are not saved.</summary>
    public bool IsModified => _tables.Values.Any(t => t.IsModified);
    /// <summary>The texts on screen, or null when there is no language.</summary>
    public TextTable? Current { get; private set; }

    /// <summary>After the files were written.</summary>
    public event EventHandler? Saved;

    /// <summary>Reads the files again. Changes that are not saved are lost.</summary>
    public void Reload()
    {
        _tables.Clear();
        ShowLanguages();
        ShowLanguage();
    }

    /// <summary>Starts a new language and shows it. Its file is made by <see cref="Save"/>. One that is there already is shown.</summary>
    public void AddLanguage(string language)
    {
        var name = UiTexts.CultureOf(language)?.Name ?? throw new ArgumentException($"There is no language \"{language}\".", nameof(language));
        if (Folder is null) throw new InvalidOperationException("Set the Folder first.");
        if (!File.Exists(PathOf(name)) && !_tables.ContainsKey(name)) _tables[name] = new TextTable(name);
        ShowLanguages();
        SetCurrentValue(TextLanguageProperty, name);
    }

    /// <summary>Writes the files of all languages that were changed. False when a cell is being edited and does not close.</summary>
    public bool Save()
    {
        if (!CommitEdit(DataGridEditingUnit.Row, true)) return false;
        foreach (var table in _tables.Values.Where(t => t.IsModified).ToList()) table.Save(PathOf(table.Language));
        Saved?.Invoke(this, EventArgs.Empty);
        CommandManager.InvalidateRequerySuggested();
        return true;
    }

    private bool IsEditing => Items is IEditableCollectionView { IsEditingItem: true };

    private void SaveOrTell()
    {
        try { Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowSaveMessage(e.Message); }
    }

    // A test replaces it, because it needs a user.
    protected virtual void ShowSaveMessage(string message) => UiMessage.Show(this, message, UiTexts.Get("Save"), Tone.Danger);

    private string PathOf(string language) => Path.Combine(Folder!, language + ".json");

    private void ShowLanguages()
    {
        _isFilling = true;
        _languages.ItemsSource = Names().Select(n => UiTexts.CultureOf(n)!).Select(LanguageChoice.For).ToList();
        _isFilling = false;
    }

    private IEnumerable<string> Names()
    {
        var names = Folder is not null && Directory.Exists(Folder) ? Directory.EnumerateFiles(Folder, "*.json").Select(f => UiTexts.CultureOf(Path.GetFileNameWithoutExtension(f))?.Name).OfType<string>() : [];
        return names.Concat(_tables.Keys).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
    }

    private void ShowLanguage()
    {
        CommitEdit(DataGridEditingUnit.Row, true);
        var name = Names().FirstOrDefault(n => TextLanguage is null || n.Equals(UiTexts.CultureOf(TextLanguage)?.Name, StringComparison.OrdinalIgnoreCase));
        (Current, _rows) = (null, []);
        EmptyText = UiTexts.Get("No texts");
        if (name is not null)
        {
            try
            {
                if (!_tables.TryGetValue(name, out var table)) _tables[name] = table = TextTable.Load(PathOf(name));
                Current = table;
                var used = Texts?.Concat(UiTexts.BuiltIn).ToHashSet(StringComparer.Ordinal);
                var own = UiTexts.BuiltIn.ToHashSet(StringComparer.Ordinal);
                // The texts of the app itself first, and parts of sentences last.
                var ready = UiTexts.GetTranslations(table.Language);
                _rows = [.. table.Texts.Keys.Concat(used ?? own).Distinct().OrderBy(own.Contains).ThenBy(t => t.Length == 0 || !char.IsLetter(t[0])).ThenBy(t => t, StringComparer.CurrentCultureIgnoreCase).Select(t => new Row(table, t, used is null || used.Contains(t), ready.GetValueOrDefault(t)))];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { EmptyText = $"{name}.json: {e.Message}"; }
        }
        _isFilling = true;
        _languages.SelectedItem = _languages.Items.OfType<LanguageChoice>().FirstOrDefault(c => c.Name == name);
        _isFilling = false;
        ShowRows();
        ClearUndo();
    }

    private void ShowRows()
    {
        CommitEdit(DataGridEditingUnit.Row, true);
        ItemsSource = OnlyOpen ? _rows.Where(r => r.IsOpen).ToArray() : _rows;
    }

    private protected override string? StatusNote => Current is null ? null : UiTexts.Fill($"{_rows.Count(r => r.Translation != "" || r.Ready is not null):N0} of {_rows.Length:N0} translated");

    // ---- Import: the English text tells the row ----

    /// <inheritdoc/>
    public override bool CanImportRows => !IsReadOnly && Current is not null;

    /// <summary>
    /// Takes the translations of a table, as one step of undo. The English text tells which row they belong to. Headings are those of an export, or else the first column is English and the second the
    /// translation. An empty translation leaves what is there.
    /// </summary>
    public override TableEditResult ImportRows(ReportTable data, IReadOnlyDictionary<string, DataGridColumn>? columns = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        int Find(DataGridColumn column, int otherwise) => data.Headers.ToList().FindIndex(h => columns?.GetValueOrDefault(h) == column || columns is null && h.Trim().Equals((string)column.Header, StringComparison.CurrentCultureIgnoreCase)) is >= 0 and var i ? i : otherwise;
        var (text, translation) = (Find(Columns.First(c => c.Header is string h && h == UiTexts.Get("English")), 0), Find(_translation, 1));
        var rows = _rows.ToDictionary(r => r.Text, StringComparer.Ordinal);
        // Programs for tables lose blanks at the ends and change the ends of lines.
        static string Plain(string value) => value.ReplaceLineEndings("\n").Trim();
        var similar = _rows.ToLookup(r => Plain(r.Text), StringComparer.Ordinal);
        var (writes, unknown) = (new List<(object, object?)>(), new List<RejectedCell>());
        foreach (var line in data.Rows)
        {
            string At(int i) => i < line.Length ? Convert.ToString(line[i], Culture) ?? "" : "";
            if (At(text) == "" || At(translation) is not { Length: > 0 } value) continue;
            value = value.ReplaceLineEndings("\n");
            if (rows.TryGetValue(At(text), out var row)) writes.Add((row, value));
            else if (similar[Plain(At(text))].ToList() is { Count: > 0 } others) writes.AddRange(others.Select(o => ((object)o, (object?)value)));
            else unknown.Add(new RejectedCell(null, null, At(text), UiTexts.Get("This text is not in the list")));
        }
        return WriteValues(TableEditKind.Import, _translation, writes, unknown);
    }

    private protected override string NothingImported => UiTexts.Get("The file has no other translations than those that are here.");

    /// <summary>One text on screen.</summary>
    internal sealed class Row(TextTable table, string text, bool isUsed, string? ready) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Text { get; } = text;
        public string Translation
        {
            get => table[Text] ?? "";
            set
            {
                if ((value ?? "") == Translation) return;
                table[Text] = value ?? "";
                PropertyChanged?.Invoke(this, new(null));
            }
        }
        /// <summary>What the app shows without a translation of its own.</summary>
        public string? Ready { get; } = ready;
        public bool IsOpen => Translation == "" && Ready is null || Problem is not null;
        public string State => Problem is not null ? UiTexts.Get("Mistake") : Translation == "" ? Ready is null ? UiTexts.Get("Missing") : UiTexts.Get("In the library") : UiTexts.Get("Translated");
        public string Note => Problem ?? (!isUsed ? UiTexts.Get("Not used any more") : Translation == "" && Ready is not null ? Ready.Trim() : "");
        private string? Problem => TextTable.ProblemOf(Text, Translation);
    }
}
