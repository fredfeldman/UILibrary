using System.Windows;
using System.Windows.Controls;

namespace UILibrary.Wpf.Diagrams;

/// <summary>
/// The settings of what is selected in a <see cref="UiWiringDiagram"/>, the checks, and the sheet when nothing is selected.
/// The diagram has one of its own. To show it elsewhere, such as in a dock pane, set <see cref="UiWiringDiagram.ShowInspector"/> to false.
/// </summary>
public class UiDiagramInspector : Control
{
    static UiDiagramInspector()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDiagramInspector), new FrameworkPropertyMetadata(typeof(UiDiagramInspector)));
        FocusableProperty.OverrideMetadata(typeof(UiDiagramInspector), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty DiagramProperty = DependencyProperty.Register(nameof(Diagram), typeof(UiWiringDiagram), typeof(UiDiagramInspector), new PropertyMetadata(null));

    public UiWiringDiagram? Diagram { get => (UiWiringDiagram?)GetValue(DiagramProperty); set => SetValue(DiagramProperty, value); }
}
