using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UILibrary.Wpf.Diagrams;

// The menu of the right mouse button.
public partial class WiringDiagramSurface
{
    /// <summary>Selects what is at a point, unless it is selected already, and makes the menu for it.</summary>
    internal ContextMenu MenuAt(Point view)
    {
        var point = ToDiagram(view);
        var id = ItemAt(point);
        if (id is null) _owner!.Select([]);
        else if (!_owner!.Selection.Ids.Contains(id)) _owner.Select(id);
        return MakeMenu(view);
    }

    private ContextMenu MakeMenu(Point view)
    {
        var (owner, document) = (_owner!, _owner!.Document);
        var menu = new ContextMenu { PlacementTarget = this };
        void Add(string header, string keys, Action execute, bool isEnabled = true)
        {
            var item = new MenuItem { Header = header, InputGestureText = keys, IsEnabled = isEnabled };
            item.Click += (_, _) => execute();
            menu.Items.Add(item);
        }

        var isEditable = !IsReadOnly;
        if (isEditable && SelectedText is { } text) Add(UiTexts.Get("Edit text"), "F2", () => EditText(text));
        if (isEditable && document.Devices.Any(d => owner.Selection.Ids.Contains(d.Id)))
        {
            Add(UiTexts.Get("Rotate right"), "R", () => owner.RotateSelection());
            Add(UiTexts.Get("Rotate left"), UiTexts.Get("Shift+R"), () => owner.RotateSelection(-90));
            Add(UiTexts.Get("Rotate 180°"), "", () => owner.RotateSelection(180));
        }
        if (owner.DeviceMenu is { } more && document.Devices.Where(d => owner.Selection.Ids.Contains(d.Id)).ToList() is { Count: > 0 } devices)
            foreach (var item in more(devices)) menu.Items.Add(item);
        if (isEditable && document.Wires.Any(w => w.Path is not null && owner.Selection.Ids.Contains(w.Id)))
            Add(UiTexts.Get("Route automatically"), "", () => document.ResetWirePaths(owner.Selection.Ids));
        if (owner.Selection.Count > 0)
        {
            if (isEditable) Add(UiTexts.Get("Delete"), UiTexts.Get("Del"), owner.DeleteSelection);
            if (owner.Movable > 0)
            {
                if (isEditable) menu.Items.Add(new Separator());
                if (isEditable) Add(UiTexts.Get("Cut"), UiTexts.Get("Ctrl+X"), () => { if (owner.CopySelection()) owner.DeleteSelection(); });
                Add(UiTexts.Get("Copy"), UiTexts.Get("Ctrl+C"), () => owner.CopySelection());
                if (isEditable) Add(UiTexts.Get("Duplicate"), UiTexts.Get("Ctrl+D"), owner.DuplicateSelection);
                if (isEditable && owner.Movable > 1) menu.Items.Add(ArrangeMenu());
            }
            if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        }
        if (owner.Selection.Count == 0 && isEditable)
        {
            if (owner.CanPaste) Add(UiTexts.Get("Paste here"), UiTexts.Get("Ctrl+V"), () => owner.Paste(document.Snap(ToDiagram(view))));
            Add(UiTexts.Get("Add text here"), "", () => NewText(ToDiagram(view), ToDiagram(view)));
            Add(UiTexts.Get("Find and replace"), UiTexts.Get("Ctrl+H"), owner.OpenFinder);
            menu.Items.Add(new Separator());
        }
        Add(UiTexts.Get("Zoom in"), UiTexts.Get("Ctrl+wheel"), () => ZoomAt(view, 1.25), owner.Zoom < UiWiringDiagram.MaxZoom);
        Add(UiTexts.Get("Zoom out"), UiTexts.Get("Ctrl+wheel"), () => ZoomAt(view, 0.8), owner.Zoom > UiWiringDiagram.MinZoom);
        Add(UiTexts.Get("Show the whole diagram"), "", ZoomToFit);
        return menu;
    }

    private MenuItem ArrangeMenu()
    {
        var (owner, menu) = (_owner!, new MenuItem { Header = UiTexts.Get("Arrange") });
        void Add(string header, Action execute, bool isEnabled = true)
        {
            var item = new MenuItem { Header = header, IsEnabled = isEnabled };
            item.Click += (_, _) => execute();
            menu.Items.Add(item);
        }
        foreach (var (header, how) in new[] { (UiTexts.Get("Align left"), DiagramAlignment.Left), (UiTexts.Get("Align centers"), DiagramAlignment.Center), (UiTexts.Get("Align right"), DiagramAlignment.Right) })
            Add(header, () => owner.Document.Align(owner.Selection.Ids, how));
        menu.Items.Add(new Separator());
        foreach (var (header, how) in new[] { (UiTexts.Get("Align top"), DiagramAlignment.Top), (UiTexts.Get("Align middles"), DiagramAlignment.Middle), (UiTexts.Get("Align bottom"), DiagramAlignment.Bottom) })
            Add(header, () => owner.Document.Align(owner.Selection.Ids, how));
        menu.Items.Add(new Separator());
        Add(UiTexts.Get("Space evenly across"), () => owner.Document.Distribute(owner.Selection.Ids, Orientation.Horizontal), owner.Movable > 2);
        Add(UiTexts.Get("Space evenly down"), () => owner.Document.Distribute(owner.Selection.Ids, Orientation.Vertical), owner.Movable > 2);
        return menu;
    }

    private void OpenMenu(ContextMenu menu, Point? at)
    {
        if (at is { } point)
        {
            menu.Placement = PlacementMode.RelativePoint;
            (menu.HorizontalOffset, menu.VerticalOffset) = (point.X, point.Y);
        }
        menu.IsOpen = true;
    }

    // The menu key and Shift+F10: for what is selected.
    private void OpenMenuFromKeyboard()
    {
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var at = State.Devices.Find(d => _owner!.Selection.Ids.Contains(d.Id)) is { } device ? ToView(device.Bounds.BottomLeft) : center;
        if (!new Rect(RenderSize).Contains(at)) at = center;
        OpenMenu(MakeMenu(at), at);
    }
}
