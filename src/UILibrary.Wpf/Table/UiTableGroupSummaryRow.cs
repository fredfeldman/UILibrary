using System.Windows;
using System.Windows.Data;

namespace UILibrary.Wpf.Table;

/// <summary>The totals of a group of a <see cref="UiTable"/>, in its heading. For a group style of your own: its data context is the group.</summary>
public class UiTableGroupSummaryRow : UiTableSummaryRow
{
    private const double Gap = 12;

    public static readonly DependencyProperty CaptionWidthProperty = DependencyProperty.Register(
        nameof(CaptionWidth), typeof(double), typeof(UiTableGroupSummaryRow), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsArrange));

    // A group that comes into view can get the element of one that went out of it.
    public UiTableGroupSummaryRow() => DataContextChanged += (_, _) => { if (Table is not null) Rebuild(); };

    /// <summary>Width of the name of the group at the left, which the totals leave free.</summary>
    public double CaptionWidth { get => (double)GetValue(CaptionWidthProperty); set => SetValue(CaptionWidthProperty, value); }

    // The heading scrolls sideways together with the rows.
    private protected override double Offset => Table?.HorizontalOffset ?? 0;

    private protected override double CaptionEnd => CaptionWidth + Gap;

    private protected override IReadOnlyList<SummaryCell> Summaries() => DataContext is CollectionViewGroup group ? Table!.SummariesOf(group) : [];
}
