using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace UILibrary.Wpf.Instruments;

public sealed class LoopTestEventArgs(LoopTest test) : EventArgs
{
    public LoopTest Test { get; } = test;
}

/// <summary>
/// The sheet for the test of one input or output: what to put in at each point, what should be read, what is read, the error, and whether it is good enough. It ends with a name and a date.
/// </summary>
public class UiLoopCheck : Control
{
    /// <summary>Takes the present reading for the next point.</summary>
    public static readonly RoutedCommand TakeCommand = new(nameof(TakeCommand), typeof(UiLoopCheck));
    /// <summary>Signs the test with <see cref="Tester"/>.</summary>
    public static readonly RoutedCommand FinishCommand = new(nameof(FinishCommand), typeof(UiLoopCheck));
    /// <summary>Forgets all readings.</summary>
    public static readonly RoutedCommand ClearCommand = new(nameof(ClearCommand), typeof(UiLoopCheck));

    public static readonly DependencyProperty TestProperty = DependencyProperty.Register(nameof(Test), typeof(LoopTest), typeof(UiLoopCheck), new PropertyMetadata(null, (_, _) => CommandManager.InvalidateRequerySuggested()));
    public static readonly DependencyProperty TesterProperty = DependencyProperty.Register(nameof(Tester), typeof(string), typeof(UiLoopCheck),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (_, _) => CommandManager.InvalidateRequerySuggested()));
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(UiLoopCheck), new PropertyMetadata(false, (_, _) => CommandManager.InvalidateRequerySuggested()));

    static UiLoopCheck()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiLoopCheck), new FrameworkPropertyMetadata(typeof(UiLoopCheck)));
        FocusableProperty.OverrideMetadata(typeof(UiLoopCheck), new FrameworkPropertyMetadata(false));
    }

    public UiLoopCheck()
    {
        Bind(TakeCommand, test => test.Take(), test => test is { HasReading: true, Next: not null });
        Bind(ClearCommand, test => test.Clear(), test => test.Points.Any(p => p.Result != TestResult.Open));
        Bind(FinishCommand, test =>
        {
            test.Finish(Tester!);
            Finished?.Invoke(this, new(test));
        }, test => test is { Next: null, IsFinished: false } && !string.IsNullOrWhiteSpace(Tester));

        void Bind(ICommand command, Action<LoopTest> run, Func<LoopTest, bool> can) => CommandBindings.Add(new CommandBinding(command,
            (_, _) => run(Test!), (_, e) => e.CanExecute = !IsReadOnly && Test is { } test && can(test)));
    }

    public LoopTest? Test { get => (LoopTest?)GetValue(TestProperty); set => SetValue(TestProperty, value); }
    /// <summary>The name to sign with. It stays for the next test.</summary>
    public string? Tester { get => (string?)GetValue(TesterProperty); set => SetValue(TesterProperty, value); }
    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    /// <summary>After the user signed. The app can store the test and show the next one.</summary>
    public event EventHandler<LoopTestEventArgs>? Finished;
}
