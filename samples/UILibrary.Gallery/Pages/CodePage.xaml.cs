using System.Windows.Controls;
using UILibrary.Wpf.CodeEditing;
using UILibrary.Wpf.Controls;

namespace UILibrary.Gallery.Pages;

public partial class CodePage : UserControl
{
    private const string Program = """
        FUNCTION_BLOCK CompressorStart
        VAR_INPUT
            Suction   : REAL;   (* In bar *)
            Release   : BOOL;
        END_VAR
        VAR_OUTPUT
            Run       : BOOL;
            Fault     : BOOL;
        END_VAR
        VAR
            Delay     : TON;
            Emergency AT %IX0.3 : BOOL;
            LowLimit  : REAL := 1.8;
            Starts    : UDINT;
        END_VAR

        // A compressor that starts too often gets too warm.
        Delay(IN := Release AND NOT Emergency, PT := T#3m);

        IF Suction < LowLimit THEN
            Run := FALSE;
              Fault := TRUE;
        ELSIF Delay.Q THEN
            IF NOT Run THEN
                Starts := Starts + 1;
            END_IF
            Run := TRUE;
            Mesage := 'Runs';
        END_IF
        END_FUNCTION_BLOCK
        """;

    private const string Settings = """
        {
          "panel": "Pump panel",
          "voltage": 400,
          "devices": [
            { "tag": "-Q1", "current": 16.0, "spare": false },
            { "tag": "-K1", "coil": 24, "spare": true }
          ]
        }
        """;

    private const string Script = """
        // Sums up the current of all motors.
        public double Total(IEnumerable<Motor> motors)
        {
            var sum = 0.0;
            foreach (var motor in motors)
            {
                if (motor.IsSpare) continue;
                sum += motor.Current * 1.25;
            }
            return sum;
        }
        """;

    private const string Layout = """
        <panel name="Pump panel">
          <!-- From left to right -->
          <rail length="400">
            <device tag="-Q1" width="45" />
            <device tag="-K1" width="45" />
          </rail>
        </panel>
        """;

    public CodePage()
    {
        InitializeComponent();
        Editor.Suggestions =
        [
            .. "IF THEN ELSE ELSIF END_IF CASE END_CASE FOR END_FOR WHILE END_WHILE TRUE FALSE AND OR NOT".Split(' ').Select(w => new CodeSuggestion(w)),
            new("Suction", "REAL, in bar"), new("Release", "BOOL"), new("Run", "BOOL"), new("Fault", "BOOL"), new("Delay", "TON"), new("Emergency", "BOOL"), new("LowLimit", "REAL"), new("Starts", "UDINT"),
        ];
        Kind.ItemsSource = new[] { "Structured Text", "C#", "Json", "XML" };
        Kind.SelectedIndex = 0;
    }

    private void OnKindChanged(object sender, SelectionChangedEventArgs e)
    {
        var kind = (string)Kind.SelectedItem;
        Editor.LanguageName = kind;
        Editor.Text = kind switch { "C#" => Script, "Json" => Settings, "XML" => Layout, _ => Program };
        Editor.Title = "Sample in " + kind;
        // An app gets these from its compiler.
        CodeMark[] marks = kind != "Structured Text" ? [] : [new(14, 5, 0, "Starts is counted, but nothing uses it", Tone.Warning), new(28, 5, 0, "There is no variable Mesage")];
        (Editor.Marks, Found.ItemsSource) = (marks, marks);
    }

    private void OnSuggesting(object? sender, CodeSuggestingEventArgs e)
    {
        if (!e.Before.EndsWith("Delay.", StringComparison.OrdinalIgnoreCase)) return;
        foreach (var part in new CodeSuggestion[] { new("IN", "BOOL"), new("PT", "TIME"), new("Q", "BOOL"), new("ET", "TIME") }) e.Suggestions.Add(part);
    }

    private void OnFoundChanged(object sender, SelectionChangedEventArgs e)
    {
        if (((ListBox)sender).SelectedItem is not CodeMark mark) return;
        Editor.GoTo(mark.Line, mark.Column);
        Editor.Focus();
        ((ListBox)sender).SelectedItem = null;
    }

    // An app gets both from its compiler. Here the declarations of the sample do.
    private (int Line, string Text)? DeclarationOf(string word)
    {
        var lines = Editor.Text.Split('\n');
        var at = Array.FindIndex(lines, l => l.TrimStart().StartsWith(word + " ", StringComparison.OrdinalIgnoreCase) && l.Contains(" : "));
        return at < 0 ? null : (at + 1, lines[at].Trim());
    }

    private void OnInfoRequested(object? sender, CodeInfoEventArgs e) => e.Info = Editor.LanguageName == "Structured Text" ? DeclarationOf(e.Word)?.Text : null;

    private void OnDefinitionRequested(object? sender, CodeDefinitionEventArgs e)
    {
        if (Editor.LanguageName == "Structured Text" && DeclarationOf(e.Word) is { } found) e.Line = found.Line;
    }
}
