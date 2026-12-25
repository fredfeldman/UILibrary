using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Planning;

/// <summary>A box in a <see cref="UiFlowChart"/> or a <see cref="UiOrganizationChart"/>.</summary>
public abstract class ChartBox : INotifyPropertyChanged
{
    private string _text;
    private string? _detail;
    private Tone _tone = Tone.Neutral;

    private protected ChartBox(string text, string? detail) => (_text, _detail) = (text, detail);

    public string Text { get => _text; set => Set(ref _text, value); }
    /// <summary>A smaller text below, such as who does it.</summary>
    public string? Detail { get => _detail; set => Set(ref _detail, value); }
    /// <summary>The color, such as Success for a step that is done.</summary>
    public Tone Tone { get => _tone; set => Set(ref _tone, value); }
    /// <summary>Whatever the app wants to find here again.</summary>
    public object? Tag { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>After anything changed that the chart shows.</summary>
    public event EventHandler? Changed;

    private protected void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(name));
        Tell();
    }

    private protected void Tell() => Changed?.Invoke(this, EventArgs.Empty);

    public override string ToString() => Text;
}

/// <summary>The outline of a <see cref="FlowStep"/>.</summary>
public enum FlowShape
{
    /// <summary>Something that is done.</summary>
    Step,
    /// <summary>A question, with a way on for each answer.</summary>
    Decision,
    /// <summary>Where the work starts or ends.</summary>
    Terminal,
    /// <summary>Something that goes in or comes out, such as a drawing or a report.</summary>
    Data,
}

/// <summary>A way from one step to another.</summary>
/// <param name="Text">An answer such as "Yes", or nothing.</param>
public sealed record FlowLink(FlowStep To, string? Text = null);

/// <summary>A step of a <see cref="UiFlowChart"/>.</summary>
public sealed class FlowStep : ChartBox
{
    private FlowShape _shape;

    public FlowStep(string text, FlowShape shape = FlowShape.Step, string? detail = null) : base(text, detail)
    {
        _shape = shape;
        Next.CollectionChanged += (_, _) => Tell();
    }

    public FlowShape Shape { get => _shape; set => Set(ref _shape, value); }
    /// <summary>The ways on from here. A way back to an earlier step is drawn around the chart.</summary>
    public ObservableCollection<FlowLink> Next { get; } = [];

    /// <summary>Adds a way on, and gives the step it goes to, so that calls can follow one another.</summary>
    public FlowStep Then(FlowStep to, string? text = null)
    {
        ArgumentNullException.ThrowIfNull(to);
        Next.Add(new FlowLink(to, text));
        return to;
    }
}

/// <summary>A person, a department or a part in a <see cref="UiOrganizationChart"/>, with the boxes below it.</summary>
public sealed class OrganizationBox : ChartBox
{
    private readonly HashSet<OrganizationBox> _watched = [];
    private bool _isExpanded = true;

    public OrganizationBox(string text, string? detail = null) : base(text, detail) => Items.CollectionChanged += OnItemsChanged;

    public OrganizationBox(string text, string? detail, IEnumerable<OrganizationBox> items) : this(text, detail)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (var item in items) Items.Add(item);
    }

    /// <summary>The boxes below. A box has one place in the chart.</summary>
    public ObservableCollection<OrganizationBox> Items { get; } = [];
    /// <summary>Whether the boxes below are shown.</summary>
    public bool IsExpanded { get => _isExpanded; set => Set(ref _isExpanded, value); }

    /// <summary>All boxes below, closed ones too.</summary>
    internal IEnumerable<OrganizationBox> Descendants() => Items.SelectMany(i => i.Descendants().Prepend(i));

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var gone in _watched.Except(Items).ToArray())
        {
            _watched.Remove(gone);
            gone.Changed -= OnItemChanged;
        }
        foreach (var item in Items)
            if (_watched.Add(item)) item.Changed += OnItemChanged;
        Tell();
    }

    private void OnItemChanged(object? sender, EventArgs e) => Tell();
}
