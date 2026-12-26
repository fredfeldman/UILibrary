using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UILibrary.Data;
using UILibrary.Wpf.Controls;
using UILibrary.Wpf.Instruments;
using UILibrary.Wpf.LiveData;
using UILibrary.Wpf.Reports;

namespace UILibrary.Wpf.Tests;

public class CommissioningTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static T Show<T>(Window window, T control, double width = 640, double height = 400) where T : FrameworkElement
    {
        (control.Width, control.Height) = (width, height);
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static void Press(UIElement control, Key key)
    {
        control.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(control)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Wpf.Settle();
    }

    // ---- Thermocouples ----

    // From the voltage tables of NIST Standard Reference Database 60, all.tab.
    [Theory]
    [InlineData(ThermocoupleType.B, 100, 0.033)]
    [InlineData(ThermocoupleType.B, 500, 1.242)]
    [InlineData(ThermocoupleType.B, 1000, 4.834)]
    [InlineData(ThermocoupleType.B, 1500, 10.099)]
    [InlineData(ThermocoupleType.E, -200, -8.825)]
    [InlineData(ThermocoupleType.E, -100, -5.237)]
    [InlineData(ThermocoupleType.E, 100, 6.319)]
    [InlineData(ThermocoupleType.E, 1000, 76.373)]
    [InlineData(ThermocoupleType.J, -200, -7.890)]
    [InlineData(ThermocoupleType.J, 100, 5.269)]
    [InlineData(ThermocoupleType.J, 500, 27.393)]
    [InlineData(ThermocoupleType.J, 1000, 57.953)]
    [InlineData(ThermocoupleType.K, -200, -5.891)]
    [InlineData(ThermocoupleType.K, -100, -3.554)]
    [InlineData(ThermocoupleType.K, 100, 4.096)]
    [InlineData(ThermocoupleType.K, 300, 12.209)]
    [InlineData(ThermocoupleType.K, 500, 20.644)]
    [InlineData(ThermocoupleType.K, 1000, 41.276)]
    [InlineData(ThermocoupleType.N, -200, -3.990)]
    [InlineData(ThermocoupleType.N, 300, 9.341)]
    [InlineData(ThermocoupleType.N, 1000, 36.256)]
    [InlineData(ThermocoupleType.R, 100, 0.647)]
    [InlineData(ThermocoupleType.R, 1000, 10.506)]
    [InlineData(ThermocoupleType.R, 1500, 17.451)]
    [InlineData(ThermocoupleType.S, 100, 0.646)]
    [InlineData(ThermocoupleType.S, 1000, 9.587)]
    [InlineData(ThermocoupleType.S, 1500, 15.582)]
    [InlineData(ThermocoupleType.T, -200, -5.603)]
    [InlineData(ThermocoupleType.T, -100, -3.379)]
    [InlineData(ThermocoupleType.T, 100, 4.279)]
    [InlineData(ThermocoupleType.T, 300, 14.862)]
    public void A_thermocouple_has_the_voltage_of_the_table(ThermocoupleType type, double celsius, double millivolts) =>
        Assert.InRange(Thermocouple.Millivolts(type, celsius), millivolts - 0.00051, millivolts + 0.00051);

    [Fact]
    public void Voltages_rise_with_the_temperature_and_lead_back_to_it()
    {
        foreach (var type in Enum.GetValues<ThermocoupleType>())
        {
            double low = Thermocouple.LowestClear(type), high = Thermocouple.Maximum(type), last = double.NegativeInfinity;
            for (var t = low; t <= high; t += 0.5)
            {
                var volts = Thermocouple.Millivolts(type, t);
                Assert.True(volts > last, $"{type} at {t}");
                last = volts;
            }
            for (var t = low + 1; t < high; t += 37) Assert.Equal(t, Thermocouple.Celsius(type, Thermocouple.Millivolts(type, t)), 2);
            Assert.True(double.IsNaN(Thermocouple.Millivolts(type, high + 1)));
            Assert.True(double.IsNaN(Thermocouple.Celsius(type, 1000)));
        }
        // The cold end at 25 °C takes its own voltage away.
        Assert.Equal(300, Thermocouple.Celsius(ThermocoupleType.K, Thermocouple.Millivolts(ThermocoupleType.K, 300) - Thermocouple.Millivolts(ThermocoupleType.K, 25), 25), 6);
    }

    // ---- Scales ----

    [Fact]
    public void A_transmitter_tells_a_value_from_a_failure()
    {
        var scale = SignalScale.FourToTwenty(0, 10, "bar");
        Assert.Equal(new(5, SignalState.Good), scale.Read(12));
        Assert.Equal((4, 12, 20), (scale.SignalFor(0), scale.SignalFor(5), scale.SignalFor(10)));
        Assert.Equal(SignalState.Good, scale.Read(3.8).State);
        Assert.Equal(SignalState.Below, scale.Read(3.7).State);
        Assert.True(scale.Read(3.7).HasValue);
        Assert.Equal(SignalState.Good, scale.Read(20.5).State);
        Assert.Equal(SignalState.Above, scale.Read(20.6).State);
        foreach (var (signal, state) in new[] { (3.6, SignalState.FailedLow), (0, SignalState.FailedLow), (21, SignalState.FailedHigh), (double.NaN, SignalState.None) })
        {
            Assert.Equal(state, scale.Read(signal).State);
            Assert.False(scale.Read(signal).HasValue);
        }
        Assert.Equal("4–20 mA, 0–10 bar", scale.ToString());
        Assert.Equal("Failure, or a broken wire", scale.StateText(SignalState.FailedLow));
    }

    [Fact]
    public void A_scale_can_fall_and_can_have_numbers_of_the_input()
    {
        var level = SignalScale.Linear("V", 0, 10, 100, 0);
        Assert.Equal((75, 2.5), (level.Read(2.5).Value, level.SignalFor(75)));
        Assert.Equal(SignalState.Good, level.Read(-0.01).State); // a trace
        Assert.Equal(SignalState.Below, level.Read(-1).State);
        Assert.False(level.HasRaw);
        Assert.True(double.IsNaN(level.SignalForRaw(5)));

        var card = SignalScale.Linear("mA", 4, 20, 0, 10, "bar");
        Assert.True(card.WithValues(0, 5, "bar").IsLinear);
        Assert.Throws<ArgumentException>(() => SignalScale.Linear("V", 10, 0));
        Assert.Throws<ArgumentException>(() => SignalScale.FourToTwenty(5, 5));
        Assert.Throws<InvalidOperationException>(() => SignalScale.Platinum().WithValues(0, 1, ""));
    }

    [Fact]
    public void Platinum_sensors_follow_their_equation()
    {
        var scale = SignalScale.Platinum();
        // 100 × (1 + 0.39083 − 0.005775), and the same by hand for −100 °C with the third term.
        Assert.Equal(138.5055, scale.SignalFor(100), 4);
        Assert.Equal(100 * (1 - 0.39083 - 0.005775 - 4.183E-12 * -200 * -1e6), scale.SignalFor(-100), 9);
        Assert.Equal(60.26, scale.SignalFor(-100), 2);
        Assert.Equal(1385.055, SignalScale.Platinum(1000).SignalFor(100), 3);
        for (var t = -200; t <= 850; t += 25) Assert.Equal(t, scale.Read(scale.SignalFor(t)).Value, 6);
        Assert.Equal("Broken wire", scale.StateText(scale.Read(double.PositiveInfinity).State));
        Assert.Equal("Short circuit", scale.StateText(scale.Read(0).State));
        Assert.True(double.IsNaN(scale.SignalFor(900)));

        var room = SignalScale.Platinum(100, 32, 212, true);
        Assert.Equal((100, 138.5055, "°F"), (room.SignalLow, Math.Round(room.SignalHigh, 4), room.Unit));
        Assert.Equal(212, room.Read(138.5055).Value, 3);
        Assert.Equal(new(double.NaN, SignalState.FailedLow), room.Read(1));
        Assert.Equal(SignalState.Above, room.Read(150).State);
        Assert.Throws<ArgumentException>(() => SignalScale.Platinum(100, 0, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalScale.Platinum(0));
    }

    [Fact]
    public void A_thermocouple_scale_knows_its_cold_end()
    {
        var scale = SignalScale.Thermocouple(ThermocoupleType.K, 0, 500, 25);
        Assert.Equal(0, scale.SignalFor(25), 9);
        Assert.Equal(25, scale.Read(0).Value, 6);
        Assert.Equal("Type K", scale.Name);
        Assert.Equal(SignalState.Above, scale.Read(40).State);
        Assert.Equal(SignalState.FailedHigh, scale.Read(90).State);
        Assert.Equal(77, SignalScale.Thermocouple(ThermocoupleType.K, coldEnd: 77, fahrenheit: true).Read(0).Value, 6);
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalScale.Thermocouple(ThermocoupleType.K, coldEnd: 5000));
    }

    // ---- Converter ----

    private static UiNumericField Field(UiSignalConverter converter, string part) => (UiNumericField)converter.Template.FindName(part, converter);

    [Fact]
    public void Each_number_of_the_converter_sets_the_others() => Wpf.Run(window =>
    {
        var converter = Show(window, new UiSignalConverter { Label = "Pressure", Scale = SignalScale.FourToTwenty(0, 10, "bar") });
        converter.Signal = 12;
        Assert.Equal((12m, 5m, 50m), (Field(converter, "PART_Signal").Value, Field(converter, "PART_Value").Value, Field(converter, "PART_Percent").Value));
        Assert.Equal(("mA", "bar"), (Field(converter, "PART_Signal").Suffix, Field(converter, "PART_Value").Suffix));
        Assert.Equal((Tone.Success, "In the range"), (converter.StateTone, converter.StateText));
        Assert.False(Field(converter, "PART_Raw").IsVisible);

        Field(converter, "PART_Value").Value = 7.5m;
        Assert.Equal(16, converter.Signal, 9);
        Field(converter, "PART_Percent").Value = 0;
        Assert.Equal(4, converter.Signal, 9);
        Field(converter, "PART_High").Value = 16m;
        Assert.Equal(16, converter.Scale!.ValueHigh);
        Field(converter, "PART_Low").Value = 16m; // no range
        Assert.Equal((0, 0m), (converter.Scale.ValueLow, Field(converter, "PART_Low").Value));
        converter.Signal = 2;
        Assert.Equal((Tone.Danger, null), (converter.StateTone, Field(converter, "PART_Value").Value));
        Field(converter, "PART_Signal").Value = null;
        Assert.True(double.IsNaN(converter.Signal));
        Assert.Equal("No signal", converter.StateText);
    });

    [Fact]
    public void The_converter_changes_to_another_signal() => Wpf.Run(window =>
    {
        var converter = Show(window, new UiSignalConverter());
        var kinds = Wpf.Descendants(converter).OfType<ComboBox>().First(c => c.IsVisible);
        Assert.Equal((0, UiSignalConverter.Usual.Count), (kinds.SelectedIndex, kinds.Items.Count));
        Field(converter, "PART_High").Value = 40m;
        Assert.Equal(0, kinds.SelectedIndex); // still the same kind
        converter.Signal = 12;
        kinds.SelectedIndex = 1;
        Assert.Equal(("0–20 mA", 40, 12), (converter.Scale!.Name, converter.Scale.ValueHigh, converter.Signal)); // the range stays, and so does the current
        kinds.SelectedIndex = 5;
        Assert.Equal("Pt100", converter.Scale.Name);
        Assert.True(double.IsNaN(converter.Signal));
        Assert.False(Field(converter, "PART_High").IsVisible);
        converter.Signal = 138.5055;
        Assert.Equal(100, (double)Field(converter, "PART_Value").Value!, 3);

        converter.Scales = [SignalScale.Platinum(1000)];
        Wpf.Settle();
        Assert.Equal("Pt1000", converter.Scale.Name);
        Assert.False(kinds.IsVisible);
        converter.Scales = [];
        converter.Scale = null;
        Wpf.Settle();
        Assert.Equal("", converter.StateText);
    });

    [Fact]
    public void The_converter_shows_the_number_of_the_input() => Wpf.Run(window =>
    {
        var basis = new UiSignalConverter { Scales = [Raw()] };
        var converter = Show(window, basis);
        converter.Signal = 12;
        Assert.True(Field(converter, "PART_Raw").IsVisible);
        Assert.Equal(13824m, Field(converter, "PART_Raw").Value);
        Field(converter, "PART_Raw").Value = 27648m;
        Assert.Equal(20, converter.Signal, 9);
        Field(converter, "PART_High").Value = 6m;
        Assert.True(converter.Scale!.HasRaw); // also for another range

        static SignalScale Raw() => SignalScale.FourToTwenty(0, 10, "bar", 0, 27648);
    });

    // ---- Loop tests ----

    private static LoopTest Pressure() => new(IoKind.AnalogInput, "PT-101", SignalScale.FourToTwenty(0, 10, "bar")) { Detail = "Suction pressure" };

    [Fact]
    public void A_loop_test_compares_what_is_read_with_what_is_wanted()
    {
        var test = Pressure();
        Assert.Equal([4, 8, 12, 16, 20], test.Points.Select(p => p.Applied));
        Assert.Equal([0, 2.5, 5, 7.5, 10], test.Points.Select(p => p.Expected));
        Assert.Equal((TestResult.Open, "0 of 5 tested"), (test.Result, test.ResultText));
        Assert.Same(test.Points[0], test.Next);
        test.Points[0].Measured = 0.05; // 0.5 % of 10 bar, just good
        Assert.Equal((TestResult.Passed, 0.5), (test.Points[0].Result, Math.Round(test.Points[0].Error, 9)));
        Assert.Same(test.Points[1], test.Next);
        test.Points[1].Measured = 2.44;
        Assert.Equal(("-0.60 %", TestResult.Failed), (test.Points[1].ErrorText, test.Result));
        test.Tolerance = 1;
        Assert.Equal((TestResult.Open, "2 of 5 tested"), (test.Result, test.ResultText));
        foreach (var point in test.Points) point.Measured = point.Expected;
        Assert.Equal((TestResult.Passed, null), (test.Result, test.Next));
        Assert.Throws<ArgumentOutOfRangeException>(() => test.Tolerance = -1);
    }

    [Fact]
    public void An_output_is_measured_in_its_signal()
    {
        var valve = new LoopTest(IoKind.AnalogOutput, "CV-1", SignalScale.FourToTwenty(), [0, 50, 100, 50]);
        Assert.Equal(("50 %", "12 mA", "mA"), (valve.Points[1].AppliedText, valve.Points[1].ExpectedText, valve.Points[1].Unit));
        valve.Points[1].Measured = 12.08;
        Assert.Equal((0.5, TestResult.Passed), (Math.Round(valve.Points[1].Error, 9), valve.Points[1].Result));
        var falling = new LoopTest(IoKind.AnalogInput, "LT-1", SignalScale.Linear("V", 0, 10, 100, 0));
        falling.Points[0].Measured = 99;
        Assert.Equal(-1, falling.Points[0].Error, 9); // too low is minus, whichever way the signal goes
    }

    [Fact]
    public void A_digital_loop_is_off_and_on()
    {
        var test = new LoopTest(IoKind.DigitalInput, "XS-1");
        Assert.Equal(["Off", "On"], test.Points.Select(p => p.ExpectedText));
        test.Points[0].MeasuredChoice = 1;
        test.Points[1].MeasuredChoice = 1;
        Assert.Equal((TestResult.Passed, TestResult.Failed, ""), (test.Points[0].Result, test.Points[1].Result, test.Points[1].ErrorText));
        test.Points[1].MeasuredChoice = 0;
        Assert.Equal(TestResult.Open, test.Result);
        Assert.Throws<ArgumentException>(() => new LoopTest(IoKind.DigitalInput, "XS-1", SignalScale.FourToTwenty()));
        Assert.Throws<ArgumentException>(() => new LoopTest(IoKind.AnalogInput, "PT-1"));
        Assert.Throws<ArgumentException>(() => new LoopTest(IoKind.DigitalInput, "XS-1", null, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LoopTest(IoKind.DigitalInput, "XS-1", null, [120]));
    }

    [Fact]
    public void A_signature_goes_away_when_a_reading_changes()
    {
        var test = new LoopTest(IoKind.DigitalInput, "XS-1");
        Assert.False(test.Take()); // nothing to take
        Assert.Throws<InvalidOperationException>(() => test.Finish("Ann"));
        test.Reading = 0;
        Assert.True(test.Take());
        test.Reading = 1;
        Assert.True(test.Take());
        Assert.False(test.Take());
        test.Finish(" Ann ", new DateTime(2026, 1, 2, 3, 4, 0));
        Assert.Equal(("Ann", new DateTime(2026, 1, 2, 3, 4, 0)), (test.TestedBy, test.TestedAt));
        test.Note = "Cable was crossed";
        Assert.True(test.IsFinished);
        test.Points[0].Measured = 1;
        Assert.False(test.IsFinished);
        test.Clear();
        Assert.Equal((TestResult.Open, null), (test.Result, test.TestedAt));
    }

    [Fact]
    public void The_sheet_takes_readings_and_a_name() => Wpf.Run(window =>
    {
        var test = Pressure();
        var sheet = Show(window, new UiLoopCheck { Test = test }, 640, 520);
        var fields = Wpf.Descendants(sheet).OfType<UiNumericField>().Where(f => f.IsVisible).ToArray();
        Assert.Equal(5, fields.Length);
        fields[0].Value = 0.02m;
        Assert.Equal(0.02, test.Points[0].Measured, 9);
        Assert.False(UiLoopCheck.TakeCommand.CanExecute(null, sheet));
        test.Reading = 2.5;
        Assert.True(UiLoopCheck.TakeCommand.CanExecute(null, sheet));
        UiLoopCheck.TakeCommand.Execute(null, sheet);
        Wpf.Settle();
        Assert.Equal((2.5, 2.5m), (test.Points[1].Measured, fields[1].Value));
        foreach (var point in test.Points.Skip(2)) point.Measured = point.Expected;
        Assert.False(UiLoopCheck.FinishCommand.CanExecute(null, sheet)); // no name yet
        LoopTest? finished = null;
        sheet.Finished += (_, e) => finished = e.Test;
        sheet.Tester = "Ann";
        UiLoopCheck.FinishCommand.Execute(null, sheet);
        Assert.Same(test, finished);
        Assert.Equal("Ann", test.TestedBy);
        Assert.False(UiLoopCheck.FinishCommand.CanExecute(null, sheet));
        sheet.IsReadOnly = true;
        Wpf.Settle();
        Assert.True(fields[0].IsReadOnly);
        Assert.False(UiLoopCheck.ClearCommand.CanExecute(null, sheet));

        sheet.IsReadOnly = false;
        sheet.Test = new LoopTest(IoKind.DigitalInput, "XS-1");
        Wpf.Settle();
        var choices = Wpf.Descendants(sheet).OfType<ComboBox>().Where(c => c.IsVisible).ToArray();
        Assert.Equal(2, choices.Length);
        choices[1].SelectedIndex = 2;
        Assert.Equal(1, sheet.Test.Points[1].Measured);
        sheet.Test = null;
        Wpf.Settle();
        Assert.Contains(Wpf.Descendants(sheet).OfType<TextBlock>(), t => t.IsVisible && t.Text == "No test");
    });

    [Fact]
    public void Loop_tests_become_a_record() => Wpf.Run(_ =>
    {
        var test = Pressure();
        foreach (var point in test.Points) point.Measured = point.Expected + 0.01;
        test.Note = "New cable";
        test.Finish("Ann");
        LoopTest[] all = [test, new(IoKind.DigitalInput, "XS-1")];
        var table = LoopRecords.ToTable(all);
        Assert.Equal(7, table.Rows.Count);
        Assert.All(table.Rows, r => Assert.Equal(table.Headers.Count, r.Length));
        Assert.Equal(new object?[] { "PT-101", "Suction pressure", "4 mA", "0 bar", "0.01 bar", 0.1, "Passed", "Ann" }, table.Rows[0][..8]);
        using var excel = new MemoryStream();
        UiExport.WriteExcel([table], excel);
        Assert.True(excel.Length > 1000);
        Assert.True(LoopRecords.CreateReport(all).CreateDocument().Pages.Count >= 1);
        using var word = new MemoryStream();
        LoopRecords.CreateReport(all, "Loops").WriteWord(word);
        Assert.True(word.Length > 1000);
        Assert.Single(LoopRecords.CreateReport([]).CreateDocument().Pages);
        var single = LoopRecords.CreateReport([new LoopTest(IoKind.DigitalInput, "ZS-104")]).CreateDocument().Pages[0].Child;
        Assert.Contains(Wpf.Descendants(single).OfType<System.Windows.Controls.TextBlock>(), t => t.Text == "1 loop: 0 of 2 tested");
    });

    // ---- Causes and effects ----

    private static (CauseEffectMatrix Matrix, Clock Clock, CauseEffectItem Pressure, CauseEffectItem Oil, CauseEffectItem Stop, CauseEffectItem Fan) Trips()
    {
        var clock = new Clock();
        var matrix = new CauseEffectMatrix(clock);
        var (pressure, oil) = (matrix.AddCause("High pressure", "-B1"), matrix.AddCause("No oil pressure", "-B2"));
        var (stop, fan) = (matrix.AddEffect("Compressor stopped", "-M1"), matrix.AddEffect("Fan at full speed", "-M2"));
        matrix.Link(pressure, stop, "S");
        matrix.Link(oil, stop, "S", TimeSpan.FromSeconds(30));
        matrix.Link(pressure, fan);
        return (matrix, clock, pressure, oil, stop, fan);
    }

    [Fact]
    public void An_effect_that_does_not_come_is_found()
    {
        var (matrix, clock, pressure, oil, stop, fan) = Trips();
        Assert.Equal("3 links", matrix.Summary);
        pressure.IsActive = true;
        Assert.Empty(matrix.Missing); // nobody knows about the effects
        (stop.IsActive, fan.IsActive) = (false, false);
        Assert.Empty(matrix.Missing); // it has two seconds
        Assert.Equal(TimeSpan.FromSeconds(2), matrix.NextLook);
        clock.Now += TimeSpan.FromSeconds(1);
        stop.IsActive = true;
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Equal([matrix[pressure, fan]!], matrix.Missing);
        Assert.Equal("3 links, 1 effect did not come", matrix.Summary);
        fan.IsActive = true;
        Assert.Empty(matrix.Missing);

        // With a delay, and through a lost connection.
        (pressure.IsActive, stop.IsActive, oil.IsActive) = (false, false, true);
        clock.Now += TimeSpan.FromSeconds(20);
        oil.IsActive = null;
        oil.IsActive = true;
        clock.Now += TimeSpan.FromSeconds(11);
        Assert.Empty(matrix.Missing);
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Equal([matrix[oil, stop]!], matrix.Missing);
    }

    [Fact]
    public void Links_go_with_their_items_and_keep_their_tests()
    {
        var (matrix, _, pressure, oil, stop, fan) = Trips();
        var changes = 0;
        matrix.Changed += (_, _) => changes++;
        matrix[pressure, stop]!.SetResult(TestResult.Passed, "Ann", new DateTime(2026, 1, 2));
        matrix[pressure, fan]!.SetResult(TestResult.Failed);
        Assert.Equal((2, "3 links, 1 passed, 1 failed"), (changes, matrix.Summary));
        Assert.Contains("-B1 High pressure → -M1 Compressor stopped: S, Passed", matrix[pressure, stop]!.Description);
        Assert.Contains("after 30 s", matrix[oil, stop]!.Description);
        var table = matrix.ToTable();
        Assert.Equal(["Cause", "-M1 Compressor stopped", "-M2 Fan at full speed"], table.Headers);
        Assert.Equal(new object?[] { "-B1 High pressure", "S +", "X -" }, table.Rows[0]);
        Assert.Equal(new object?[] { "-B2 No oil pressure", "S after 30 s", null }, table.Rows[1]);

        Assert.Equal(TestResult.Open, matrix.Link(pressure, stop, "T").Result); // another link was not tested
        matrix.Effects.Remove(stop);
        Assert.Single(matrix.Links);
        Assert.Throws<ArgumentException>(() => matrix.Link(pressure, stop));
        Assert.True(matrix.Unlink(pressure, fan));
        Assert.False(matrix.Unlink(pressure, fan));
    }

    [Fact]
    public void The_table_is_edited_and_tested_with_the_keyboard() => Wpf.Run(window =>
    {
        var (matrix, _, pressure, oil, stop, fan) = Trips();
        var table = Show(window, new UiCauseEffect { Label = "Trips", Matrix = matrix, Tester = "Ann" }, double.NaN, double.NaN);
        Press(table, Key.Right);
        Assert.Equal((pressure, stop), (table.SelectedCause, table.SelectedEffect));
        Assert.Null(table.CreateMenu()); // nothing is allowed yet
        Press(table, Key.Space);
        Press(table, Key.Add);
        Assert.Equal((3, TestResult.Open), (matrix.Links.Count, table.SelectedLink!.Result));

        (table.AllowEdit, table.AllowTest) = (true, true);
        Press(table, Key.Add);
        Assert.Equal((TestResult.Passed, "Ann"), (matrix[pressure, stop]!.Result, matrix[pressure, stop]!.TestedBy));
        Press(table, Key.Subtract);
        Assert.Equal(TestResult.Failed, matrix[pressure, stop]!.Result);
        Assert.Equal(["Passed", "Failed", "Not tested", "Remove link"], table.CreateMenu()!.Items.OfType<MenuItem>().Select(m => (string)m.Header));
        Press(table, Key.Down);
        Press(table, Key.Right);
        Press(table, Key.Right); // the last one
        Assert.Equal((oil, fan), (table.SelectedCause, table.SelectedEffect));
        Press(table, Key.Space);
        Assert.NotNull(matrix[oil, fan]);
        Press(table, Key.Space);
        Assert.Null(matrix[oil, fan]);
        Assert.Contains("No link", table.Description);
        CauseEffectEventArgs? opened = null;
        table.FieldActivated += (_, e) => opened = e;
        Press(table, Key.Enter);
        Assert.Equal((oil, null), (opened!.Cause, opened.Link));
        matrix.Causes.Remove(oil);
        Wpf.Settle();
        Assert.Null(table.SelectedCause);
        var words = ((IValueProvider)UIElementAutomationPeer.CreatePeerForElement(table).GetPattern(PatternInterface.Value)).Value;
        Assert.StartsWith("2 links, 1 failed", words);
    });

    [Fact]
    public void Names_stay_in_view_and_cover_what_is_below_them() => Wpf.Run(window =>
    {
        var matrix = new CauseEffectMatrix();
        for (var i = 0; i < 30; i++) { matrix.AddCause("Cause " + i); matrix.AddEffect("Effect " + i); }
        foreach (var i in Enumerable.Range(0, 30)) matrix.Link(matrix.Causes[i], matrix.Effects[i]);
        var table = new UiCauseEffect { Matrix = matrix, CauseWidth = 150, EffectHeight = 100 };
        var scroll = Show(window, new ScrollViewer { Content = table, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }, 500, 400);
        Assert.Equal(150 + 30 * 40 + 1, table.ActualWidth);
        var field = table.FieldOf(0, 0);
        Assert.Equal((0, 0), table.FieldAt(new Point(field.X + 5, field.Y + 5)));
        table.Select(20, 25);
        Wpf.Settle();
        Assert.True(scroll.HorizontalOffset > 0 && scroll.VerticalOffset > 0);
        Assert.Null(table.FieldAt(new Point(scroll.HorizontalOffset + 20, table.FieldOf(20, 0).Y + 5))); // a name lies there now
        Assert.Equal((20, 25), table.FieldAt(table.FieldOf(20, 25).TopLeft + new Vector(5, 5)));
        // The selected field is to the right of the names and below them.
        Assert.True(table.TranslatePoint(table.FieldOf(20, 25).TopLeft, scroll).X >= 150);
        Assert.True(table.TranslatePoint(table.FieldOf(20, 25).TopLeft, scroll).Y >= 100);
    });

    [Fact]
    public void The_table_looks_again_when_an_effect_is_late() => Wpf.Run(window =>
    {
        var matrix = new CauseEffectMatrix { Grace = TimeSpan.FromMilliseconds(200) };
        var (cause, effect) = (matrix.AddCause("Trip"), matrix.AddEffect("Stopped"));
        matrix.Link(cause, effect);
        effect.IsActive = false;
        var table = Show(window, new UiCauseEffect { Matrix = matrix }, 400, 300);
        cause.IsActive = true;
        Assert.DoesNotContain("did not come", table.Description);
        var frame = new System.Windows.Threading.DispatcherFrame();
        var peer = UIElementAutomationPeer.CreatePeerForElement(table);
        var before = Picture(table);
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        Assert.Contains("did not come", table.Description);
        Assert.NotEqual(before, Picture(table)); // drawn again, though nothing else happened
    });

    private static byte[] Picture(FrameworkElement element)
    {
        var visual = new DrawingVisual();
        var room = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        using (var context = visual.RenderOpen()) context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, room);
        var picture = new RenderTargetBitmap((int)room.Width, (int)room.Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    // ---- Logic analyzer ----

    [Fact]
    public void A_recording_keeps_only_changes()
    {
        var recording = new LogicRecording("Run", "Trip");
        var (run, trip) = (recording.Channels[0], recording.Channels[1]);
        Assert.True(recording.IsEmpty);
        recording.Add(run, 0, false);
        recording.Add(run, 1, false);
        recording.Add(run, 2, true);
        Assert.Equal((2, null, false, true), (run.Changes.Count, run.StateAt(-1), run.StateAt(1.9), run.StateAt(2)));
        Assert.Null(trip.StateAt(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => recording.Add(trip, 1, true));
        Assert.Throws<ArgumentException>(() => recording.Add(new LogicChannel("Other"), 3, true));
        recording.Advance(5);
        Assert.Equal(5, recording.End);
        recording.Clear();
        recording.AddSamples(0, 1000, [0b00, 0b01, 0b11, 0b11, 0b10]);
        recording.AddSamples(0.005, 1000, [0b10, 0b00]);
        Assert.Equal([(0, false), (0.001, true), (0.004, false)], run.Changes.Select(c => (Math.Round(c.Time, 9), c.IsOn!.Value)));
        Assert.Equal([(0, false), (0.002, true), (0.006, false)], trip.Changes.Select(c => (Math.Round(c.Time, 9), c.IsOn!.Value)));
        Assert.Equal(0.007, recording.End, 9);

        var small = new LogicRecording([run = new("Run")], 100);
        for (var i = 0; i < 1000; i++) small.Add(run, i, i % 2 == 0);
        Assert.InRange(run.Changes.Count, 100, 200);
        Assert.False(run.StateAt(999));
    }

    // A pulse of 20 ms each second on the first, and the second follows 5 ms later.
    private static LogicRecording Pulses(int seconds)
    {
        var recording = new LogicRecording("Start", "Contactor");
        foreach (var channel in recording.Channels) recording.Add(channel, 0, false);
        for (var i = 1; i <= seconds; i++)
        {
            recording.Add(recording.Channels[0], i, true);
            recording.Add(recording.Channels[1], i + 0.005, true);
            recording.Add(recording.Channels[0], i + 0.020, false);
            recording.Add(recording.Channels[1], i + 0.030, false);
        }
        recording.Advance(seconds + 0.5);
        return recording;
    }

    [Fact]
    public void The_picture_starts_at_the_trigger() => Wpf.Run(window =>
    {
        var recording = Pulses(3);
        var analyzer = Show(window, new UiLogicAnalyzer { Recording = recording });
        Assert.Equal((ScopeState.Triggered, 3), (analyzer.State, analyzer.TriggerTime));
        Assert.Equal((false, true, false), (analyzer.StateAt(recording.Channels[0], -0.001), analyzer.StateAt(recording.Channels[0], 0.001), analyzer.StateAt(recording.Channels[1], 0.001)));
        analyzer.TriggerChannel = recording.Channels[1];
        analyzer.TriggerSlope = TriggerSlope.Falling;
        Wpf.Settle();
        Assert.Equal(3.030, analyzer.TriggerTime, 9);

        // Not before the whole picture is there.
        analyzer.TriggerMode = TriggerMode.Normal;
        recording.Add(recording.Channels[1], 4, true);
        recording.Add(recording.Channels[1], 4.1, false);
        recording.Advance(4.15);
        Wpf.Settle();
        Assert.Equal(3.030, analyzer.TriggerTime, 9);
        recording.Advance(4.2);
        Wpf.Settle();
        Assert.Equal(4.1, analyzer.TriggerTime, 9);

        // Without a trigger it goes on by itself after a while, but not in the other modes.
        analyzer.TriggerMode = TriggerMode.Auto;
        Wpf.Settle();
        recording.Advance(20);
        Wpf.Settle();
        Assert.Equal(ScopeState.FreeRunning, analyzer.State);
        analyzer.TriggerMode = TriggerMode.Normal;
        analyzer.TriggerSlope = TriggerSlope.Rising;
        Wpf.Settle();
        Assert.Equal(4, analyzer.TriggerTime);
        recording.Clear();
        Wpf.Settle();
        recording.Advance(1);
        Wpf.Settle();
        Assert.Equal(ScopeState.Waiting, analyzer.State);
    });

    [Fact]
    public void One_shot_waits_for_something_new_and_stays() => Wpf.Run(window =>
    {
        var recording = Pulses(2);
        var analyzer = Show(window, new UiLogicAnalyzer { Recording = recording, TriggerMode = TriggerMode.Single });
        Assert.False(analyzer.IsRunning); // the first look takes what is there
        analyzer.IsRunning = true;
        Wpf.Settle();
        Assert.Equal(ScopeState.Waiting, analyzer.State);
        recording.Add(recording.Channels[0], 3, true);
        recording.Advance(4);
        Wpf.Settle();
        Assert.Equal((ScopeState.Stopped, 3), (analyzer.State, analyzer.TriggerTime));
        // The recording goes on, and is even cleared.
        recording.Clear();
        Wpf.Settle();
        Assert.Equal((3, true), (analyzer.TriggerTime, analyzer.StateAt(analyzer.Recording!.Channels[0], 0.5)));
    });

    [Fact]
    public void Cursors_walk_from_change_to_change() => Wpf.Run(window =>
    {
        var recording = Pulses(3);
        var analyzer = Show(window, new UiLogicAnalyzer { Recording = recording, ShowCursors = true, SelectedChannel = recording.Channels[0], IsRunning = false });
        Assert.Equal(3, analyzer.TriggerTime);
        Press(analyzer, Key.Right);
        Assert.Equal(0.02, analyzer.CursorA, 9);
        Press(analyzer, Key.Left);
        Assert.Equal(0, analyzer.CursorA, 9);
        Assert.Contains("Start: On for 20 ms", analyzer.CursorWords);
        Press(analyzer, Key.Down);
        Assert.Same(recording.Channels[1], analyzer.SelectedChannel);
        Press(analyzer, Key.B);
        analyzer.CursorB = 0;
        Press(analyzer, Key.Right);
        Assert.Equal(0.005, analyzer.CursorB, 9);
        Assert.Contains("Between 5 ms = 200 Hz", analyzer.CursorWords);
        // Back by a second, out of the picture: the picture goes along.
        Press(analyzer, Key.Left);
        Assert.Equal(-0.97, analyzer.CursorB, 9);
        Assert.InRange(analyzer.XOf(analyzer.CursorB), analyzer.Plot.Left, analyzer.Plot.Right);
        Press(analyzer, Key.Home);
        Assert.Equal(0, analyzer.Offset);
    });

    [Fact]
    public void The_mouse_moves_cursors_and_picture() => Wpf.Run(window =>
    {
        var recording = Pulses(3);
        var analyzer = Show(window, new UiLogicAnalyzer { Recording = recording, ShowCursors = true, IsRunning = false });
        var second = analyzer.Plot.Bottom - 10;
        analyzer.StartDrag(new Point(analyzer.XOf(0), second));
        analyzer.DragTo(new Point(analyzer.XOf(0.005) + 3, second)); // holds on to the contactor
        Assert.Equal(0.005, analyzer.CursorA, 9);
        analyzer.DragTo(new Point(analyzer.XOf(0.05), second));
        Assert.Equal(0.05, analyzer.CursorA, 9);
        analyzer.StartDrag(new Point(analyzer.XOf(0.07), second));
        analyzer.DragTo(new Point(analyzer.XOf(0.06), second));
        Assert.Equal(0.01, analyzer.Offset, 9);
        var time = analyzer.TimeAt(300);
        analyzer.Zoom(0.5, 300);
        Assert.Equal((0.05, Math.Round(time, 9)), (analyzer.Seconds, Math.Round(analyzer.TimeAt(300), 9)));
    });

    [Fact]
    public void A_burst_is_drawn_quickly() => Wpf.Run(window =>
    {
        var recording = new LogicRecording("Fast", "Slow");
        var words = new uint[1_000_000];
        for (var i = 0; i < words.Length; i++) words[i] = (uint)(i & 1 | (i > words.Length / 2 ? 2 : 0));
        recording.AddSamples(0, 1e6, words);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var analyzer = Show(window, new UiLogicAnalyzer { Recording = recording, Seconds = 0.08 });
        Assert.True(watch.ElapsedMilliseconds < 3000, $"{watch.ElapsedMilliseconds} ms");
        Assert.Equal(ScopeState.Triggered, analyzer.State);
        analyzer.Recording = null;
        Wpf.Settle();
        Assert.Equal("No data", analyzer.Description);
    });

    // ---- Live data ----

    [Fact]
    public void Tests_and_causes_follow_live_points() => Wpf.Run(_ =>
    {
        var source = new PointSource();
        source.AddConnection(new SimulatedConnection("S") { PollInterval = TimeSpan.FromMilliseconds(20) });
        source.AddPoint(new("Pressure", "S", "value 9") { Unit = "bar" });
        var test = Pressure();
        CauseEffectItem high = new("High pressure"), any = new("Pressure there");
        using IDisposable a = test.Follow(source, "Pressure"), b = high.Follow(source, "Pressure", bar => bar > 8), c = any.Follow(source, "Pressure");
        Assert.Equal((false, null), (test.HasReading, high.IsActive));
        source.Start();
        for (var i = 0; i < 500 && !test.HasReading; i++) { Thread.Sleep(10); Wpf.Settle(); }
        Assert.Equal(("9 bar", true, true), (test.ReadingText, high.IsActive, any.IsActive));
        var stopping = source.StopAsync();
        for (var i = 0; i < 500 && test.HasReading; i++) { Thread.Sleep(10); Wpf.Settle(); }
        Assert.Equal((false, null), (test.HasReading, high.IsActive));
        Assert.True(stopping.IsCompleted);
    });
}
