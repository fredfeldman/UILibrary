using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Tests;

public class FieldTests
{
    private static T Show<T>(System.Windows.Window window, T control) where T : Control
    {
        window.Content = control;
        Wpf.Settle();
        return control;
    }

    private static FieldChrome Chrome(Control control) => (FieldChrome)VisualTreeHelper.GetChild(control, 0);

    [Theory]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("$99.50", 99.5)]
    [InlineData("-3", -3)]
    [InlineData("900", 500)] // clamped to the maximum
    public void Numeric_parses_typed_text(string text, double expected) => Wpf.Run(window =>
    {
        var field = Show(window, new UiNumericField { Maximum = expected == 500 ? 500 : null, Format = "N2" });
        field.Text = text;
        field.Commit();
        Assert.Equal((decimal)expected, field.Value);
    });

    [Fact]
    public void Numeric_reverts_invalid_text_and_clears_on_empty() => Wpf.Run(window =>
    {
        var field = Show(window, new UiNumericField { Value = 5 });
        field.Text = "abc";
        field.Commit();
        Assert.Equal(5m, field.Value);
        Assert.Equal("5", field.Text);
        field.Text = "";
        field.Commit();
        Assert.Null(field.Value);
    });

    [Fact]
    public void Numeric_keeps_precision_hidden_by_the_format() => Wpf.Run(window =>
    {
        var field = Show(window, new UiNumericField { Format = "N1", Value = 1.2345m });
        Assert.Equal("1.2", field.Text);
        field.Commit();
        Assert.Equal(1.2345m, field.Value);
    });

    [Fact]
    public void Numeric_steps_within_range() => Wpf.Run(window =>
    {
        var field = Show(window, new UiNumericField { Value = 9.5m, Step = 0.5m, Maximum = 10 });
        field.Spin(1);
        field.Spin(1);
        Assert.Equal(10m, field.Value);
        field.IsReadOnly = true;
        field.Spin(-1);
        Assert.Equal(10m, field.Value);
    });

    [Fact]
    public void Chrome_shows_error_over_helper_text() => Wpf.Run(window =>
    {
        var field = Show(window, new UiTextField { Label = "Name", HelperText = "Help" });
        Assert.Equal("Help", Chrome(field).Message);
        field.ErrorText = "Wrong";
        Assert.Equal("Wrong", Chrome(field).Message);
        Assert.True(Chrome(field).HasError);
        field.ErrorText = null;
        Assert.Equal("Help", Chrome(field).Message);
        Assert.False(Chrome(field).HasError);
        Assert.Equal("Name", AutomationProperties.GetName(field));
    });

    [Fact]
    public void Chrome_shows_binding_validation_errors() => Wpf.Run(window =>
    {
        var field = new UiTextField();
        field.SetBinding(TextBox.TextProperty, new Binding("Age")
        {
            Source = new Person(), UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, ValidatesOnDataErrors = true,
        });
        Show(window, field);
        field.Text = "-1";
        Wpf.Settle();
        Assert.Equal("Too young", Chrome(field).Message);
        field.Text = "30";
        Wpf.Settle();
        Assert.False(Chrome(field).HasError);
    });

    [Fact]
    public void Password_syncs_both_ways() => Wpf.Run(window =>
    {
        var field = Show(window, new UiPasswordField { Password = "one" });
        var inner = (PasswordBox)field.Template.FindName("PART_Password", field);
        Assert.Equal("one", inner.Password);
        inner.Password = "two";
        Assert.Equal("two", field.Password);
        Assert.False(Chrome(field).IsEmpty);
    });

    private sealed class Person : IDataErrorInfo
    {
        public int Age { get; set; }
        public string Error => "";
        public string this[string column] => Age < 0 ? "Too young" : "";
    }
}
