using System.ComponentModel;
using System.Globalization;
using System.Windows.Controls;
using UILibrary.Wpf.Instruments;

namespace UILibrary.Gallery.Pages;

public partial class QualityPage : UserControl
{
    private readonly EnergyUse _use = new();

    public QualityPage()
    {
        InitializeComponent();
        foreach (var box in new[] { Drift, Slip }) box.Click += (_, _) => Measure();
        Measure();

        MakeYear();
        Days.Use = Hours.Use = _use;
        DependencyPropertyDescriptor.FromProperty(UiEnergyCalendar.SelectedDayProperty, typeof(UiEnergyCalendar)).AddValueChanged(Days, (_, _) => ShowDay());
        Days.SelectedDay = new DateOnly(2025, 7, 16);
    }

    // Made-up fillings of 500 g.
    private void Measure()
    {
        var random = new Random(4);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        var values = Enumerable.Range(0, 60).Select(i => 500 + 1.3 * Normal() + (Drift.IsChecked == true && i > 44 ? (i - 44) * 0.3 : 0) + (Slip.IsChecked == true && i == 33 ? -7 : 0)).ToArray();
        Chart.Points.Clear();
        foreach (var value in values) Chart.Points.Add(new(value));
        Spread.Values = values;
    }

    // A made-up cold store: warm days, working hours, defrosting at night, and a week in August with the doors open.
    private void MakeYear()
    {
        var random = new Random(7);
        for (var time = new DateTime(2025, 1, 1); time < new DateTime(2025, 11, 20, 14, 0, 0); time = time.AddHours(1))
        {
            if (time.Date == new DateTime(2025, 4, 9)) continue; // no meter on that day
            var warm = 1 - Math.Cos((time.DayOfYear - 20) / 365.0 * 2 * Math.PI);
            var isWorking = time.Hour is >= 6 and < 18 && time.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
            var energy = 9 + 5 * warm + (isWorking ? 8 + 4 * warm : 0) + (time.Hour is 2 or 3 ? 6 : 0) + random.NextDouble() * 2;
            if (time.Month == 8 && time.Day is >= 11 and <= 17) energy += 8;
            _use.Add(time, time.AddHours(1), energy);
        }
    }

    private void ShowDay()
    {
        if (Days.SelectedDay is not { } day) return;
        OneDay.Label = day.ToString("D", CultureInfo.CurrentCulture);
        OneDay.Items.Clear();
        var hours = _use.HoursOf(day);
        for (var h = 0; h < 24; h++) if (double.IsFinite(hours[h])) OneDay.Items.Add(new BarItem(h.ToString(CultureInfo.CurrentCulture), Math.Round(hours[h], 1)));
    }
}
