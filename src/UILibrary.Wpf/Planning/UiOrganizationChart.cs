using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UILibrary.Wpf.Planning;

/// <summary>Who or what belongs under whom: the people of a department, or the parts of a machine. The boxes find their places by themselves.</summary>
public class UiOrganizationChart : UiBoxChart
{
    private const double Knob = 9;

    public static readonly DependencyProperty StacksLastProperty = DependencyProperty.Register(nameof(StacksLast), typeof(bool), typeof(UiOrganizationChart),
        new PropertyMetadata(false, (d, _) => ((UiOrganizationChart)d).Refresh()));

    public UiOrganizationChart() => Roots.CollectionChanged += OnBoxesChanged;

    /// <summary>The boxes at the top, mostly one.</summary>
    public ObservableCollection<OrganizationBox> Roots { get; } = [];
    /// <summary>Puts the last boxes of a branch in a column below one another, which makes a wide chart narrower.</summary>
    public bool StacksLast { get => (bool)GetValue(StacksLastProperty); set => SetValue(StacksLastProperty, value); }

    public void ExpandAll() => SetAll(true);
    /// <summary>Leaves only the boxes at the top.</summary>
    public void CollapseAll() => SetAll(false);

    private void SetAll(bool isExpanded)
    {
        foreach (var box in AllBoxes.OfType<OrganizationBox>().ToList()) if (box.Items.Count > 0) box.IsExpanded = isExpanded;
    }

    private protected override IEnumerable<ChartBox> AllBoxes => Roots.SelectMany(r => r.Descendants().Prepend(r));
    private protected override string KindName => UiTexts.Get("organization chart");
    private protected override BoxLayout MakeLayout(PlanInk ink) => OrganizationLayout.Make(Roots, StacksLast, ink);

    private OrganizationBox? ParentOf(ChartBox box) => AllBoxes.OfType<OrganizationBox>().FirstOrDefault(b => b.Items.Contains(box));

    private protected override ChartBox? Above(ChartBox box)
    {
        // Up to the first one that is shown: not inside a closed one.
        var way = new List<OrganizationBox>();
        for (var above = ParentOf(box); above is not null; above = ParentOf(above)) way.Add(above);
        way.Reverse();
        return way.Find(b => !b.IsExpanded) ?? way.LastOrDefault();
    }

    private protected override string Explain(ChartBox box)
    {
        var (own, words) = ((OrganizationBox)box, new List<string>());
        if (ParentOf(box) is { } above) words.Add(UiTexts.Fill($"Below {above.Text}"));
        if (own.Items.Count > 0) words.Add(UiTexts.Fill($"{own.Items.Count} below"));
        return string.Join(", ", words);
    }

    private protected override bool? IsOpen(ChartBox box) => box is OrganizationBox { Items.Count: > 0 } own ? own.IsExpanded : null;
    private protected override void SetOpen(ChartBox box, bool isOpen) => ((OrganizationBox)box).IsExpanded = isOpen;

    private static Point KnobOf(Rect place) => new(place.X + place.Width / 2, place.Bottom + 5);

    private protected override void DrawMore(DrawingContext context, PlanInk ink, BoxLayout.Placed box)
    {
        if (IsOpen(box.Box) is not { } isOpen) return;
        var at = KnobOf(box.Place);
        var mark = isOpen ? null : ink.Text(((OrganizationBox)box.Box).Descendants().Count().ToString(System.Globalization.CultureInfo.CurrentCulture), size: 10.5, bold: true);
        // A closed box says how many are hidden.
        var half = Math.Max(Knob, mark is null ? 0 : mark.Width / 2 + 5);
        context.DrawRoundedRectangle(ink["Surface"], new Pen(ink["BorderStrong"], 1), new Rect(at.X - half, at.Y - Knob, 2 * half, 2 * Knob), Knob, Knob);
        if (mark is null) context.DrawLine(new Pen(ink["Text"], 1.4), at - new Vector(4, 0), at + new Vector(4, 0));
        else context.DrawText(mark, new Point(at.X - mark.Width / 2, at.Y - mark.Height / 2));
    }

    private OrganizationBox? KnobAt(Point at) => Layout.Boxes.Find(b => IsOpen(b.Box) is not null && (at - KnobOf(b.Place)).Length <= Knob + 3)?.Box as OrganizationBox;

    protected override Cursor? CursorAt(Point at) => base.CursorAt(at) ?? (KnobAt(at) is null ? null : Cursors.Hand);

    protected override void Click(Point at)
    {
        if (KnobAt(at) is not { } box)
        {
            base.Click(at);
            return;
        }
        SetCurrentValue(SelectedBoxProperty, box);
        box.IsExpanded = !box.IsExpanded;
    }

    internal override bool Press(Key key, ModifierKeys modifiers)
    {
        if (key != Key.Space || modifiers != ModifierKeys.None) return base.Press(key, modifiers);
        if (SelectedBox is not { } box || IsOpen(box) is not { } isOpen) return false;
        SetOpen(box, !isOpen);
        return true;
    }
}
