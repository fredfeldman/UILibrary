using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace UILibrary.Wpf.Diagrams;

/// <summary>A small picture of a device's symbol, scaled to fit. A device that is drawn as a box shows its terminals once there is room for them.</summary>
public class UiDeviceSymbol : FrameworkElement
{
    static UiDeviceSymbol() => DefaultStyleKeyProperty.OverrideMetadata(typeof(UiDeviceSymbol), new FrameworkPropertyMetadata(typeof(UiDeviceSymbol)));

    private static DependencyProperty Register(string name, Type type, object? value = null) => DependencyProperty.Register(name, type, typeof(UiDeviceSymbol),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DefinitionProperty = Register(nameof(Definition), typeof(DeviceDefinition));
    public static readonly DependencyProperty SymbolStyleProperty = Register(nameof(SymbolStyle), typeof(SymbolStyle), SymbolStyle.Iec);
    public static readonly DependencyProperty StrokeProperty = Register(nameof(Stroke), typeof(Brush));
    public static readonly DependencyProperty FillProperty = Register(nameof(Fill), typeof(Brush));
    public static readonly DependencyProperty AccentProperty = Register(nameof(Accent), typeof(Brush));
    public static readonly DependencyProperty BackgroundProperty = Register(nameof(Background), typeof(Brush));

    public DeviceDefinition? Definition { get => (DeviceDefinition?)GetValue(DefinitionProperty); set => SetValue(DefinitionProperty, value); }
    public SymbolStyle SymbolStyle { get => (SymbolStyle)GetValue(SymbolStyleProperty); set => SetValue(SymbolStyleProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    /// <summary>For the areas of a picture and for boxes.</summary>
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    /// <summary>For the darker parts of a picture.</summary>
    public Brush? Accent { get => (Brush?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    /// <summary>For terminals and behind accents. The element itself stays transparent.</summary>
    public Brush? Background { get => (Brush?)GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // so that the pointer finds it between the lines
        if (Definition is not { } definition || RenderSize.Width < 1 || RenderSize.Height < 1) return;
        if (definition.DrawingFor(SymbolStyle) is { } symbol) DrawSymbol(context, definition, symbol);
        else DrawBox(context, definition);
    }

    private double Fit(Rect bounds, double most) =>
        Math.Min(most, Math.Min(RenderSize.Width / Math.Max(1, bounds.Width + 2), RenderSize.Height / Math.Max(1, bounds.Height + 2)));

    private Matrix Place(Rect bounds, double scale) => new(scale, 0, 0, scale,
        RenderSize.Width / 2 - (bounds.X + bounds.Width / 2) * scale, RenderSize.Height / 2 - (bounds.Y + bounds.Height / 2) * scale);

    private void DrawSymbol(DrawingContext context, DeviceDefinition definition, SymbolDrawing symbol)
    {
        // The leads of a picture take most of its room, so a small one goes without them.
        var small = RenderSize.Height < 80;
        var path = Geometry.Parse(small && symbol.Body is { } body ? body + symbol.Accent : symbol.Path);
        var bounds = path.Bounds;
        var scale = Fit(bounds, 1.6);
        context.PushTransform(new MatrixTransform(Place(bounds, scale)));
        if (symbol.Body is not null) context.DrawGeometry(Fill, null, Filled(symbol.Body));
        if (symbol.Accent is not null)
        {
            context.DrawGeometry(Background, null, Filled(symbol.Accent));
            context.PushOpacity(0.45);
            context.DrawGeometry(Accent, null, Filled(symbol.Accent));
            context.Pop();
        }
        var pen = new Pen(Stroke, Math.Clamp(1.1 / scale, 0.9, 3.5)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        context.DrawGeometry(null, pen, path);
        // Unreadable when small, and the text of a picture is its name. A caption beside the symbol would leave a small picture.
        var middle = symbol.TextPosition ?? new Point(definition.Size.Width / 2, definition.Size.Height / 2);
        if (symbol.Text is { } caption && scale > 0.5 && !(small && (symbol.Body is not null || !bounds.Contains(middle)))) Write(context, caption, 11, middle);
        context.Pop();

        static Geometry Filled(string data)
        {
            var geometry = PathGeometry.CreateFromGeometry(Geometry.Parse(data));
            geometry.FillRule = FillRule.Nonzero; // areas may overlap
            return geometry;
        }
    }

    private void DrawBox(DrawingContext context, DeviceDefinition definition)
    {
        var bounds = new Rect(definition.Size);
        var scale = Fit(bounds, 1);
        if (scale < 0.25)
        {
            // Its terminals would be specks, so every such box gets the same few.
            var box = new Rect(RenderSize.Width / 2 - 16, RenderSize.Height / 2 - 10, 32, 20);
            context.DrawRoundedRectangle(Fill, new Pen(Stroke, 1), box, 2, 2);
            for (var i = 0; i < 5; i++)
                foreach (var y in new[] { box.Top + 1.5, box.Bottom - 4.5 })
                    context.DrawRectangle(Stroke, null, new Rect(box.X + 4 + i * 5.2, y, 3, 3));
            return;
        }
        context.PushTransform(new MatrixTransform(Place(bounds, scale)));
        var pen = new Pen(Stroke, 1.1 / scale);
        context.DrawRoundedRectangle(Fill, pen, bounds, 4, 4);
        foreach (var terminal in definition.Terminals)
        {
            var at = definition.PositionOf(terminal);
            var cell = terminal.Side switch
            {
                TerminalSide.Top => new Rect(at.X - 8, at.Y, 16, 16), TerminalSide.Bottom => new Rect(at.X - 8, at.Y - 16, 16, 16),
                TerminalSide.Left => new Rect(at.X, at.Y - 8, 16, 16), _ => new Rect(at.X - 16, at.Y - 8, 16, 16),
            };
            context.DrawRectangle(Background, new Pen(Stroke, 0.7 / scale), cell);
        }
        Write(context, definition.Name, Math.Min(13 / scale, 26), new Point(bounds.Width / 2, bounds.Height / 2));
        context.Pop();
    }

    private void Write(DrawingContext context, string caption, double size, Point center)
    {
        var text = new FormattedText(caption, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Stroke, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        context.DrawText(text, center - new Vector(text.Width, text.Height) / 2);
    }
}
