using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Wpf.Tests;

public class EnvelopeTests
{
    private static EnvelopeZone Box(string name, double left, double low, double right, double high, Tone tone = Tone.Success, params ZoneLimit[] limits)
    {
        var zone = new EnvelopeZone { Name = name, Tone = tone, Points = [new(left, low), new(right, low), new(right, high), new(left, high)] };
        foreach (var limit in limits) zone.Limits.Add(limit);
        return zone;
    }

    private static UiCompressorEnvelope Show(Window window, double width, params EnvelopeZone[] zones)
    {
        var envelope = new UiCompressorEnvelope { Width = width, Height = 440 };
        foreach (var zone in zones) envelope.Zones.Add(zone);
        window.Content = envelope;
        Wpf.Settle();
        return envelope;
    }

    private static void Press(UIElement target, Key key)
    {
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Wpf.Settle();
    }

    [Fact]
    public void The_current_zone_follows_the_operating_point() => Wpf.Run(_ =>
    {
        var envelope = new UiCompressorEnvelope();
        EnvelopeZone low = Box("Low", -30, 20, -10, 60), high = Box("High", -10, 20, 10, 60, Tone.Warning, new ZoneLimit("Speed", "max 60 Hz"), new ZoneLimit("Time", "10 min"));
        envelope.Zones.Add(low);
        envelope.Zones.Add(high);
        var changes = 0;
        envelope.CurrentZoneChanged += (_, _) => changes++;
        Assert.Equal((false, "No signal"), (envelope.IsOutside, envelope.Description));
        (envelope.Evaporating, envelope.Condensing) = (-20, 40);
        Assert.Same(low, envelope.CurrentZone);
        envelope.Evaporating = -15;
        Assert.Equal(1, changes);
        envelope.Evaporating = 5;
        Assert.Same(high, envelope.CurrentZone);
        Assert.Equal("Evaporating 5.0 °C, condensing 40.0 °C, Zone 2, High: Speed max 60 Hz, Time 10 min", envelope.Description);
        envelope.Condensing = 61;
        Assert.True(envelope.IsOutside);
        Assert.EndsWith("Outside the envelope", envelope.Description);
        envelope.Condensing = double.NaN;
        Assert.False(envelope.IsOutside);
        envelope.Condensing = 40;
        envelope.Zones.Remove(high);
        Assert.True(envelope.IsOutside);
    });

    [Fact]
    public void Moving_the_point_reports_no_zone_in_between() => Wpf.Run(_ =>
    {
        var envelope = new UiCompressorEnvelope { Zones = { Box("A", 0, 0, 10, 10), Box("B", 10, 10, 20, 20), Box("Between", 10, 0, 20, 9) } };
        List<string?> seen = [];
        envelope.CurrentZoneChanged += (_, _) => seen.Add(envelope.CurrentZone?.Name);
        envelope.SetOperatingPoint(5, 5);
        envelope.SetOperatingPoint(15, 15);
        Assert.Equal(["A", "B"], seen);
    });

    [Fact]
    public void Edges_belong_to_the_zone_and_later_zones_win() => Wpf.Run(_ =>
    {
        var envelope = new UiCompressorEnvelope { Zones = { Box("A", 0, 0, 10, 10), Box("B", 10, 0, 20, 10), Box("Inner", 2, 2, 4, 4) } };
        string At(double x, double y) { (envelope.Evaporating, envelope.Condensing) = (x, y); return envelope.CurrentZone?.Name ?? "none"; }
        Assert.Equal(["A", "A", "B", "B", "Inner", "none"], new[] { At(0, 0), At(5, 10), At(10, 5), At(20, 10), At(3, 3), At(20.01, 5) });
        var notched = new EnvelopeZone { Points = [new(0, 0), new(10, 0), new(10, 10), new(5, 2), new(0, 10)] };
        Assert.Equal((true, false), (notched.Contains(1, 5), notched.Contains(5, 5)));
    });

    [Fact]
    public void It_takes_fifteen_good_zones() => Wpf.Run(_ =>
    {
        var envelope = new UiCompressorEnvelope();
        Assert.Throws<ArgumentException>(() => envelope.Zones.Add(new EnvelopeZone { Points = [new(0, 0), new(1, 1)] }));
        Assert.Throws<ArgumentException>(() => envelope.Zones.Add(Box("Bad", 0, double.NaN, 1, 1)));
        for (var i = 0; i < 15; i++) envelope.Zones.Add(Box("Z" + i, i, 0, i + 1, 1));
        Assert.Throws<InvalidOperationException>(() => envelope.Zones.Add(Box("16th", 0, 0, 1, 1)));
        Assert.Throws<ArgumentException>(() => envelope.Zones[0] = envelope.Zones[1]);
        envelope.Zones[0] = Box("New", 0, 0, 1, 1);
        Assert.Equal(15, envelope.Zones.Count);
    });

    [Theory]
    [InlineData(1100)]
    [InlineData(420)]
    public void Every_number_is_inside_the_visible_part_of_its_zone(double width) => Wpf.Run(window =>
    {
        var zones = Enumerable.Range(0, 15).Select(i => Box("Z" + i, i % 5 * 10, i / 5 * 10, i % 5 * 10 + 10, i / 5 * 10 + 10)).ToArray();
        zones[14] = Box("Over", 1, 1, 7, 9); // covers most of the first
        var envelope = Show(window, width, zones);
        for (var i = 0; i < 15; i++)
        {
            var at = envelope.Labels[i];
            var evaporating = envelope.EvaporatingAxis.Min + (at.X - envelope.Plot.Left) / envelope.Plot.Width * (envelope.EvaporatingAxis.Max - envelope.EvaporatingAxis.Min);
            var condensing = envelope.Axis.Min + (envelope.Plot.Bottom - at.Y) / envelope.Plot.Height * (envelope.Axis.Max - envelope.Axis.Min);
            Assert.Same(zones[i], envelope.Zones.Last(z => z.Contains(evaporating, condensing)));
        }
        if (width > 1000) Assert.Equal(15, envelope.Rows.Count);
        Assert.All(envelope.Rows, r => Assert.False(r.Area.IntersectsWith(envelope.Plot)));
        Assert.All(envelope.Rows, r => Assert.True(r.Area.Bottom <= envelope.ActualHeight + 0.5));
    });

    [Fact]
    public void Arrow_keys_go_through_the_zones() => Wpf.Run(window =>
    {
        var envelope = Show(window, 900, Box("A", 0, 0, 10, 10), Box("B", 10, 0, 20, 10), Box("C", 20, 0, 30, 10));
        (envelope.Evaporating, envelope.Condensing) = (15, 5);
        Press(envelope, Key.Right);
        Assert.Equal(1, envelope.Pointer);
        Press(envelope, Key.Right);
        Press(envelope, Key.Right);
        Assert.Equal(2, envelope.Pointer);
        Press(envelope, Key.Escape);
        Assert.Null(envelope.Pointer);
        Press(envelope, Key.Left);
        envelope.Zones.Clear();
        Wpf.Settle();
        Assert.Null(envelope.Pointer);
    });

    [Fact]
    public void Odd_points_and_axes_do_no_harm() => Wpf.Run(window =>
    {
        var envelope = Show(window, 700, Box("A", 0, 0, 10, 10), Box("Flat", 5, 5, 5, 5));
        foreach (var value in new[] { 1e300, -1e300, double.PositiveInfinity, double.NaN, 5 })
        {
            (envelope.Evaporating, envelope.Condensing) = (value, value);
            Wpf.Settle();
        }
        (envelope.EvaporatingMinimum, envelope.EvaporatingMaximum) = (10, -10);
        foreach (var size in new[] { 10.0, 80, 200, 599, 601 }) { envelope.Width = envelope.Height = size; Wpf.Settle(); }
    });

    [Fact]
    public void A_published_envelope_makes_new_zones_each_time() => Wpf.Run(_ =>
    {
        var published = new CompressorEnvelope(["C1", "C2"], ["R410A"], "400 V", "Sheet 7, page 3", "", () => [Box("Normal", 0, 20, 10, 40), Box("High", 0, 40, 10, 60)]);
        Assert.Equal("C1, C2 | R410A | 400 V", published.Name);
        Assert.NotSame(published.CreateZones()[0], published.CreateZones()[0]);
        var envelope = new UiCompressorEnvelope();
        envelope.ShowZones(published.CreateZones());
        envelope.SetOperatingPoint(5, 50);
        Assert.Equal("High", envelope.CurrentZone?.Name);
    });
}
