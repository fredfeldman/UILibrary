using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>Lets the user choose which fields of a <see cref="UiPivotTable"/> are in its rows, columns and values, and in what order. Put it beside the table or in a drop-down.</summary>
[TemplatePart(Name = "PART_Fields", Type = typeof(Decorator))]
public class UiPivotFields : Control
{
    private static readonly (PivotArea Area, string Name)[] Areas = [(PivotArea.Row, UiTexts.Get("Rows")), (PivotArea.Column, UiTexts.Get("Columns")), (PivotArea.Value, UiTexts.Get("Values")), (PivotArea.None, UiTexts.Get("Hidden"))];
    private static readonly (SummaryKind Kind, string Name)[] Kinds =
        [(SummaryKind.Sum, UiTexts.Get("Sum")), (SummaryKind.Average, UiTexts.Get("Average")), (SummaryKind.Count, UiTexts.Get("Count")), (SummaryKind.Min, UiTexts.Get("Lowest")), (SummaryKind.Max, UiTexts.Get("Highest"))];

    private readonly HashSet<PivotField> _watched = [];
    private Decorator? _host;
    private bool _queued;
    private (PivotField Field, string Part)? _focus;

    static UiPivotFields()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(UiPivotFields), new FrameworkPropertyMetadata(typeof(UiPivotFields)));
        FocusableProperty.OverrideMetadata(typeof(UiPivotFields), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty TableProperty = DependencyProperty.Register(nameof(Table), typeof(UiPivotTable), typeof(UiPivotFields),
        new PropertyMetadata(null, (d, e) => ((UiPivotFields)d).OnTableChanged((UiPivotTable?)e.OldValue, (UiPivotTable?)e.NewValue)));

    /// <summary>The table that has the fields.</summary>
    public UiPivotTable? Table { get => (UiPivotTable?)GetValue(TableProperty); set => SetValue(TableProperty, value); }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _host = GetTemplateChild("PART_Fields") as Decorator;
        Show();
    }

    private void OnTableChanged(UiPivotTable? old, UiPivotTable? table)
    {
        if (old is not null) CollectionChangedEventManager.RemoveHandler(old.Fields, OnFieldsChanged);
        if (table is not null) CollectionChangedEventManager.AddHandler(table.Fields, OnFieldsChanged);
        Follow();
        Show();
    }

    private void OnFieldsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Follow();
        Queue();
    }

    private void Follow()
    {
        var fields = Table?.Fields.ToArray() ?? [];
        foreach (var gone in _watched.Except(fields).ToArray())
        {
            _watched.Remove(gone);
            PropertyChangedEventManager.RemoveHandler(gone, OnFieldChanged, "");
        }
        foreach (var field in fields)
            if (_watched.Add(field)) PropertyChangedEventManager.AddHandler(field, OnFieldChanged, "");
    }

    private void OnFieldChanged(object? sender, PropertyChangedEventArgs e) => Queue();

    // Later, because the list that the user chooses from goes away with it.
    private void Queue()
    {
        if (_queued) return;
        _queued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, Show);
    }

    private void Show()
    {
        _queued = false;
        if (_host is null) return;
        var panel = new StackPanel();
        FrameworkElement? focus = null;
        foreach (var (area, name) in Areas)
        {
            PivotField[] fields = [.. (Table?.Fields ?? []).Where(f => f.Area == area)];
            if (fields.Length == 0 && area == PivotArea.None) continue;
            var heading = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, panel.Children.Count == 0 ? 0 : 12, 0, 4) };
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level3);
            panel.Children.Add(heading);
            if (fields.Length == 0)
            {
                var none = new TextBlock { Text = area == PivotArea.Value ? UiTexts.Get("None, so the rows are counted") : UiTexts.Get("None"), Margin = new Thickness(0, 4, 0, 4) };
                none.SetResourceReference(TextBlock.ForegroundProperty, "Ui.Brush.TextMuted");
                panel.Children.Add(none);
            }
            for (var i = 0; i < fields.Length; i++) panel.Children.Add(Line(fields[i], fields.ElementAtOrDefault(i - 1), fields.ElementAtOrDefault(i + 1), ref focus));
        }
        _host.Child = panel;
        // The user goes on where they were: the line is a new one, maybe at another place.
        if (_focus is null) return;
        _focus = null;
        if (focus is not null) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (focus.IsVisible) focus.Focus(); });
    }

    private FrameworkElement Line(PivotField field, PivotField? before, PivotField? after, ref FrameworkElement? focus)
    {
        var line = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        FrameworkElement block = line;
        var where = Choice(UiTexts.Fill($"Place of {field.Title}"), 104, Areas.Select(a => a.Name), Array.FindIndex(Areas, a => a.Area == field.Area), i => Change(field, "Area", () => field.Area = Areas[i].Area));
        var up = Move(Glyphs.ChevronUp, UiTexts.Fill($"Move {field.Title} up"), field, before, "Up");
        var down = Move(Glyphs.ChevronDown, UiTexts.Fill($"Move {field.Title} down"), field, after, "Down");
        foreach (var part in new FrameworkElement[] { down, up, where })
        {
            DockPanel.SetDock(part, Dock.Right);
            line.Children.Add(part);
        }
        if (field.Area == PivotArea.Value)
        {
            var kind = Choice(UiTexts.Fill($"What is made of {field.Title}"), 104, Kinds.Select(k => k.Name), Math.Max(0, Array.FindIndex(Kinds, k => k.Kind == field.Summary)), i => Change(field, "Kind", () => field.Summary = Kinds[i].Kind));
            // Below the place, so that the name of the field keeps its room.
            (kind.HorizontalAlignment, kind.Margin) = (HorizontalAlignment.Right, new Thickness(0, 2, 60, 6));
            if (_focus is { Part: "Kind" } k && k.Field == field) focus = kind;
            block = new StackPanel { Children = { line, kind } };
        }
        line.Children.Add(new TextBlock { Text = field.Title, ToolTip = field.Title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        if (_focus is { } f && f.Field == field)
            focus ??= f.Part switch { "Up" => up.IsEnabled ? up : down, "Down" => down.IsEnabled ? down : up, _ => where };
        return block;
    }

    private static ComboBox Choice(string name, double width, IEnumerable<string> texts, int selected, Action<int> choose)
    {
        var box = new ComboBox { ItemsSource = texts.ToArray(), SelectedIndex = selected, Width = width, Margin = new Thickness(6, 0, 0, 0) };
        AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) choose(box.SelectedIndex); };
        return box;
    }

    private Button Move(string glyph, string name, PivotField field, PivotField? other, string part)
    {
        var button = new Button { ToolTip = name, Width = 28, Height = 28, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsEnabled = other is not null };
        button.SetResourceReference(StyleProperty, "Ui.Button.Icon");
        UiIcon.SetGlyph(button, glyph);
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => Change(field, part, () =>
        {
            if (Table is { } table && other is not null) table.Fields.Move(table.Fields.IndexOf(field), table.Fields.IndexOf(other));
        });
        return button;
    }

    private void Change(PivotField field, string part, Action change)
    {
        _focus = (field, part);
        change();
    }
}
