using System.Globalization;
using System.Windows;
using System.Windows.Media;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Projects;

/// <summary>Draws the mounting plate. The screen and the printed page share it.</summary>
public static class PanelLayoutDrawing
{
    /// <param name="labelOf">The label for the key of an item. One without a label is not drawn.</param>
    /// <param name="scale">Units of the drawing for one millimeter.</param>
    /// <param name="moving">Drawn in place of the item with the same key.</param>
    public static void Draw(DrawingContext context, LayoutState state, Func<string, LayoutLabel?> labelOf, DrawingPalette palette, double scale, string? selected = null, LayoutItem? moving = null, Fixture? movingFixture = null)
    {
        Rect Scaled(Rect r) => new(r.X * scale, r.Y * scale, r.Width * scale, r.Height * scale);
        FormattedText Text(string text, double size, Brush brush, double width, bool bold = false) => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(palette.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, brush, 1.25)
            { MaxTextWidth = Math.Max(10, width), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };

        context.DrawRectangle(palette.Plate, new Pen(palette.Line, 1.5), Scaled(state.Plate));
        foreach (var each in state.Fixtures)
        {
            var fixture = movingFixture?.Id == each.Id ? movingFixture : each;
            var area = Scaled(fixture.Bounds);
            var pen = new Pen(fixture.Id == selected ? palette.Accent : palette.Muted, fixture.Id == selected ? 2 : 0.8);
            context.DrawRectangle(fixture.Kind == FixtureKind.Duct ? palette.Fill : null, pen, area);
            if (fixture.Kind == FixtureKind.Rail)
            {
                context.DrawLine(pen, new Point(area.X, area.Y + area.Height * 0.2), new Point(area.Right, area.Y + area.Height * 0.2));
                context.DrawLine(pen, new Point(area.X, area.Y + area.Height * 0.8), new Point(area.Right, area.Y + area.Height * 0.8));
            }
            else if (fixture.IsVertical)
                for (var y = area.Y + 8; y < area.Bottom; y += 8)
                {
                    context.DrawLine(new Pen(palette.Muted, 0.5), new Point(area.X, y), new Point(area.X + area.Width * 0.25, y));
                    context.DrawLine(new Pen(palette.Muted, 0.5), new Point(area.Right - area.Width * 0.25, y), new Point(area.Right, y));
                }
            else
                for (var x = area.X + 8; x < area.Right; x += 8)
                {
                    context.DrawLine(new Pen(palette.Muted, 0.5), new Point(x, area.Y), new Point(x, area.Y + area.Height * 0.25));
                    context.DrawLine(new Pen(palette.Muted, 0.5), new Point(x, area.Bottom - area.Height * 0.25), new Point(x, area.Bottom));
                }
        }

        // What was deleted stays in the layout for undo, but takes no room.
        var items = state.Items.Select(i => moving?.Key == i.Key ? moving : i).Select(i => (Item: i, Label: labelOf(i.Key))).Where(i => i.Label is not null).ToList();
        foreach (var (item, text) in items)
        {
            var label = text!;
            var bad = !PanelLayout.Inside(state, item) || items.Exists(o => o.Item.Key != item.Key && PanelLayout.Collides(item, o.Item))
                || state.Fixtures.Any(f => f.Kind == FixtureKind.Duct && PanelLayout.Overlap(f.Bounds, item.Bounds));
            var line = bad ? palette.Danger : item.Key == selected ? palette.Accent : palette.Line;
            if (item.ClearAbove + item.ClearBelow > 0)
                context.DrawRectangle(null, new Pen(bad ? palette.Danger : palette.Muted, 0.8) { DashStyle = DashStyles.Dash }, Scaled(Rect.Intersect(item.Clearance, state.Plate) is { IsEmpty: false } c ? c : item.Bounds));
            var area = Scaled(item.Bounds);
            // Dashed while the size is a guess.
            context.DrawRectangle(palette.Fill, new Pen(line, item.Key == selected || bad ? 2 : 1.2) { DashStyle = item.IsGuess ? DashStyles.Dash : DashStyles.Solid }, area);
            context.PushClip(new RectangleGeometry(area));
            var tall = area.Width < 34 && area.Height > area.Width;
            var tag = Text(label.Tag, 11, palette.Text, (tall ? area.Height : area.Width) - 4, bold: true);
            var center = new Point(area.X + area.Width / 2, area.Y + area.Height / 2);
            if (tall) context.PushTransform(new RotateTransform(-90, center.X, center.Y));
            var name = tall ? null : Text(label.Name, 9, palette.Muted, area.Width - 4);
            var size = tall || area.Height < 44 ? null : Text($"{item.Width:0.#} × {item.Height:0.#}", 9, palette.Muted, area.Width - 4);
            var y = center.Y - (tag.Height + (name?.Height ?? 0) + (size?.Height ?? 0)) / 2;
            foreach (var part in new[] { tag, name, size }.OfType<FormattedText>())
            {
                context.DrawText(part, new Point(center.X - part.Width / 2, y));
                y += part.Height;
            }
            if (tall) context.Pop();
            context.Pop();
        }
        var plate = Text($"Mounting plate {state.PlateWidth:0} × {state.PlateHeight:0} mm", 10, palette.Muted, 400);
        context.DrawText(plate, new Point(0, state.PlateHeight * scale + 4));
    }
}
