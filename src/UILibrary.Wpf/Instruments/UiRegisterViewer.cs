using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UILibrary.Data.Modbus;
using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>
/// Raw Modbus registers, and what they mean in every type and byte order. For the start-up of a device whose manual leaves that open: enter what its display shows as <see cref="Expected"/>, and the ways that fit are marked.
/// </summary>
/// <remarks>The up and down arrows choose a register, left and right a way to read it, and Ctrl+C copies its address for a file of points.</remarks>
public class UiRegisterViewer : UiInstrument
{
    private static readonly ModbusType[] Types = [ModbusType.UInt16, ModbusType.Int16, ModbusType.Float32, ModbusType.UInt32, ModbusType.Int32, ModbusType.Float64, ModbusType.UInt64, ModbusType.Int64];
    // The letters of the bytes as in many manuals.
    private static readonly (string Name, bool Swapped, bool SwappedBytes)[] Orders = [("ABCD", false, false), ("CDAB", true, false), ("BADC", false, true), ("DCBA", true, true)];

    private static DependencyProperty Add<T>(string name, T value, bool isOwn = false) => DependencyProperty.Register(name, typeof(T), typeof(UiRegisterViewer),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender | (isOwn ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : 0), (d, e) => ((UiRegisterViewer)d).OnChanged(e)));
    public static readonly DependencyProperty BlockProperty = Add<RegisterBlock?>(nameof(Block), null);
    public static readonly DependencyProperty ExpectedProperty = Add(nameof(Expected), double.NaN);
    public static readonly DependencyProperty ToleranceProperty = Add(nameof(Tolerance), 0.05);
    public static readonly DependencyProperty SelectedAddressProperty = Add<ModbusAddress?>(nameof(SelectedAddress), null, true);

    private readonly List<(Rect Place, int Number)> _rows = [];
    private readonly List<(Rect Place, ModbusAddress Address)> _cells = [];
    private readonly HashSet<int> _changed = [];
    private HashSet<ModbusAddress> _matching = [];
    private string _description;
    private int _first; // of the list
    private int _fit = 1;

    static UiRegisterViewer() => FocusableProperty.OverrideMetadata(typeof(UiRegisterViewer), new FrameworkPropertyMetadata(true));

    public UiRegisterViewer() => _description = Description;

    /// <summary>What to show. After a new reading of the same registers, those that changed are marked.</summary>
    public RegisterBlock? Block { get => (RegisterBlock?)GetValue(BlockProperty); set => SetValue(BlockProperty, value); }
    /// <summary>A value that must be in there somewhere, such as the one on the display of the device. NaN, the default, looks for none.</summary>
    public double Expected { get => (double)GetValue(ExpectedProperty); set => SetValue(ExpectedProperty, value); }
    /// <summary>How far off <see cref="Expected"/> may be. 0.05 by default.</summary>
    public double Tolerance { get => (double)GetValue(ToleranceProperty); set => SetValue(ToleranceProperty, value); }
    /// <summary>The register that is chosen, and the way it is read. Its <see cref="ModbusAddress.ToText"/> is the address for a file of points.</summary>
    public ModbusAddress? SelectedAddress { get => (ModbusAddress?)GetValue(SelectedAddressProperty); set => SetValue(SelectedAddressProperty, value); }

    /// <summary>The ways to read the registers that give <see cref="Expected"/>, the likeliest first.</summary>
    public IReadOnlyList<RegisterMatch> Matches { get; private set; } = [];

    /// <summary>After <see cref="SelectedAddress"/> or <see cref="Matches"/> changed.</summary>
    public event EventHandler? Updated;

    protected override Size NaturalSize => new(720, 360);

    private void OnChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property == BlockProperty)
        {
            var (old, now) = ((RegisterBlock?)e.OldValue, (RegisterBlock?)e.NewValue);
            _changed.Clear();
            var isSame = old is not null && now is not null && (old.Area, old.Start, old.Unit, old.Values.Count) == (now.Area, now.Start, now.Unit, now.Values.Count);
            if (isSame) _changed.UnionWith(Enumerable.Range(0, now!.Values.Count).Where(i => now.Values[i] != old!.Values[i]).Select(i => now.Start + i));
            else _first = 0;
            if (now is not null && !(SelectedAddress is { } selected && now.Has(selected with { Type = ModbusType.UInt16 }) && now.Has(selected)))
                SetCurrentValue(SelectedAddressProperty, now.Values.Count > 0 ? new ModbusAddress(now.Area, now.Start) { Unit = now.Unit } : null);
        }
        Matches = Block is { } block && double.IsFinite(Expected) && Expected != 0 && Tolerance >= 0 ? block.Find(Expected, Tolerance) : [];
        _matching = [.. Matches.Select(m => m.Address)];
        if (e.Property == SelectedAddressProperty) Reveal();
        var words = _description;
        _description = Description;
        RaiseDescriptionChanged(words);
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private void Reveal()
    {
        if (Block is not { } block || SelectedAddress is not { } selected) return;
        var row = selected.Number - block.Start;
        if (row < _first) _first = Math.Max(row, 0);
        else if (row >= _first + _fit) _first = row - _fit + 1;
    }

    // Beyond 2^53 not all digits are known.
    private static string Number(double value, ModbusType type) => !double.IsFinite(value) ? UiTexts.Get("no number")
        : Math.Abs(value) > 9007199254740992 ? value.ToString("G10", CultureInfo.CurrentCulture) : value.ToString(type switch { ModbusType.Float32 => "G7", ModbusType.Float64 => "G10", _ => "0" }, CultureInfo.CurrentCulture);

    /// <summary>What the chosen registers hold.</summary>
    private string ValueText => Block is { } block && SelectedAddress is { } selected && block.Has(selected) ? Number(block.Read(selected), selected.Type) : "";

    public override string Description => Block is not { Values.Count: > 0 } ? UiTexts.Get("No registers")
        : (SelectedAddress is { } selected ? $"{selected.ToText()}: {ValueText}" : "")
        + (!double.IsFinite(Expected) || Expected == 0 ? "" : ". " + MatchText);

    private string MatchText => Matches.Count switch
    {
        0 => UiTexts.Fill($"No register gives {Expected.ToString(CultureInfo.CurrentCulture)}"),
        1 => UiTexts.Fill($"1 way to read gives {Expected.ToString(CultureInfo.CurrentCulture)}"),
        _ => UiTexts.Fill($"{Matches.Count} ways to read give {Expected.ToString(CultureInfo.CurrentCulture)}"),
    };

    // ---- Drawing ----

    protected override void Draw(DrawingContext context, Size size)
    {
        _rows.Clear();
        _cells.Clear();
        double top = 0;
        if (!string.IsNullOrEmpty(Label))
        {
            var title = Text(Label, FontSize, Foreground, bold: true, maxWidth: size.Width);
            context.DrawText(title, default);
            top = title.Height + 6;
        }
        if (Block is not { Values.Count: > 0 } block)
        {
            var empty = Text(UiTexts.Get("No registers"), FontSize, SecondaryBrush, maxWidth: size.Width);
            context.DrawText(empty, new Point((size.Width - empty.Width) / 2, (size.Height + top - empty.Height) / 2));
            return;
        }
        var row = Text("0", SmallSize, Foreground).Height + 7;
        var room = new Rect(0, top, size.Width, Math.Max(size.Height - top, 0));
        // Side by side, or the list above where it is narrow.
        if (size.Width >= 600)
        {
            var list = Math.Clamp(size.Width * 0.36, 230, 340);
            DrawList(context, block, new Rect(room.X, room.Y, list, room.Height), row);
            DrawMeanings(context, block, new Rect(list + 20, room.Y, size.Width - list - 20, room.Height), row);
        }
        else
        {
            var meanings = Math.Min(row * (Types.Length + 5), room.Height * 0.7);
            DrawList(context, block, new Rect(room.X, room.Y, room.Width, Math.Max(room.Height - meanings - 10, 0)), row);
            DrawMeanings(context, block, new Rect(room.X, room.Bottom - meanings, room.Width, meanings), row);
        }
    }

    private void DrawList(DrawingContext context, RegisterBlock block, Rect room, double row)
    {
        string[] heads = [UiTexts.Get("Register"), UiTexts.Get("Hex"), UiTexts.Get("Number"), UiTexts.Get("Letters")];
        double[] ends = [0.30, 0.50, 0.76, 1];
        for (var c = 0; c < heads.Length; c++) Cell(c, heads[c], room.Y, SecondaryBrush, false);
        _fit = Math.Max((int)((room.Height - row) / row), 1);
        _first = Math.Clamp(_first, 0, Math.Max(block.Values.Count - _fit, 0));
        for (var i = 0; i < _fit && _first + i < block.Values.Count; i++)
        {
            var number = block.Start + _first + i;
            var value = block.Values[_first + i];
            var place = new Rect(room.X, room.Y + row * (i + 1), room.Width, row);
            if (place.Bottom > room.Bottom + 1) break;
            _rows.Add((place, number));
            if (SelectedAddress is { } selected && number >= selected.Number && number < selected.Number + selected.Length) DrawChosen(context, place, number == selected.Number);
            context.DrawLine(new Pen(TrackBrush, 1), new Point(place.X, Math.Round(place.Y) + 0.5), new Point(place.Right, Math.Round(place.Y) + 0.5));
            var isNew = _changed.Contains(number);
            if (isNew) context.DrawGeometry(AccentBrush, null, Polygon(new(place.X + 3, place.Y + row / 2 - 4), new(place.X + 8, place.Y + row / 2), new(place.X + 3, place.Y + row / 2 + 4)));
            Cell(0, number.ToString(CultureInfo.InvariantCulture), place.Y, Foreground, isNew);
            Cell(1, value.ToString("X4", CultureInfo.InvariantCulture), place.Y, Foreground, isNew);
            Cell(2, value.ToString(CultureInfo.CurrentCulture), place.Y, Foreground, isNew);
            Cell(3, Letter(value >> 8) + Letter(value & 0xFF), place.Y, SecondaryBrush, false);
        }
        // Where in the list this is.
        if (block.Values.Count > _fit)
        {
            var track = new Rect(room.Right - 3, room.Y + row, 3, _fit * row);
            context.DrawRectangle(TrackBrush, null, track);
            context.DrawRectangle(LineBrush, null, new Rect(track.X, track.Y + track.Height * _first / block.Values.Count, 3, Math.Max(track.Height * _fit / block.Values.Count, 6)));
        }

        void Cell(int column, string words, double y, Brush? brush, bool bold)
        {
            var width = room.Width - 14;
            var from = column == 0 ? 10 : ends[column - 1] * width;
            var text = Text(words, SmallSize, brush, bold, Math.Max(ends[column] * width - from, 1));
            context.DrawText(text, new Point(room.X + ends[column] * width - text.Width, y + 3));
        }

        static string Letter(int b) => b is >= 32 and < 127 ? ((char)b).ToString() : "·";
    }

    private void DrawChosen(DrawingContext context, Rect place, bool isFirst)
    {
        context.PushOpacity(isFirst ? 0.22 : 0.12);
        context.DrawRectangle(AccentBrush, null, place);
        context.Pop();
        if (isFirst) context.DrawRectangle(null, new Pen(AccentBrush, 1), new Rect(place.X + 0.5, place.Y + 0.5, Math.Max(place.Width - 1, 0), Math.Max(place.Height - 1, 0)));
    }

    private void DrawMeanings(DrawingContext context, RegisterBlock block, Rect room, double row)
    {
        if (SelectedAddress is not { } selected || !block.Has(selected)) return;
        var y = room.Y;
        context.DrawText(Text(selected.ToText(), FontSize, Foreground, bold: true, maxWidth: room.Width), new Point(room.X, y));
        y += row + 3;

        // The bits, the highest first, as in manuals.
        var bits = block.Values[selected.Number - block.Start];
        var width = Math.Min(room.Width / 16, 26);
        for (var i = 0; i < 16; i++)
        {
            var bit = 15 - i;
            var isOn = (bits >> bit & 1) == 1;
            var box = new Rect(room.X + i * width + 1, y, Math.Max(width - 3, 1), row - 3);
            context.DrawRectangle(isOn ? AccentBrush : null, new Pen(isOn ? AccentBrush : LineBrush, 1), box);
            var number = Text(isOn ? "1" : "0", SmallSize, isOn ? InkOn((AccentBrush as SolidColorBrush)?.Color ?? Colors.Black) : SecondaryBrush);
            context.DrawText(number, new Point(box.X + (box.Width - number.Width) / 2, box.Y + (box.Height - number.Height) / 2));
            if (width < 15 && bit % 4 != 0) continue;
            var name = Text(bit.ToString(CultureInfo.InvariantCulture), Math.Max(SmallSize - 2, 7), SecondaryBrush);
            context.DrawText(name, new Point(box.X + (box.Width - name.Width) / 2, box.Bottom + 1));
        }
        y += row * 2 + 1;

        var first = Types.Max(t => Text(t.ToString().ToLowerInvariant(), SmallSize, Foreground).Width) + 10;
        var cell = (room.Width - first) / Orders.Length;
        for (var o = 0; o < Orders.Length; o++)
        {
            var head = Text(Orders[o].Name, SmallSize, SecondaryBrush, maxWidth: Math.Max(cell - 8, 1));
            context.DrawText(head, new Point(room.X + first + (o + 1) * cell - head.Width - 4, y + 3));
        }
        y += row;
        var bottom = room.Bottom - (double.IsFinite(Expected) && Expected != 0 ? row : 0);
        foreach (var type in Types)
        {
            if (y + row > bottom + 1) break;
            context.DrawLine(new Pen(TrackBrush, 1), new Point(room.X, Math.Round(y) + 0.5), new Point(room.Right, Math.Round(y) + 0.5));
            context.DrawText(Text(type.ToString().ToLowerInvariant(), SmallSize, SecondaryBrush), new Point(room.X, y + 3));
            for (var o = 0; o < Orders.Length; o++)
            {
                if (AddressAt(block, selected.Number, type, o) is not { } address) continue;
                var place = new Rect(room.X + first + o * cell, y, cell, row);
                _cells.Add((place, address));
                if (address == selected) DrawChosen(context, place, true);
                var fits = _matching.Contains(address);
                var text = Text(Number(block.Read(address), type), SmallSize, Foreground, fits, Math.Max(cell - (fits ? 22 : 8), 1));
                context.DrawText(text, new Point(place.Right - text.Width - 4, y + 3));
                // Not by color alone: a mark, and bold.
                if (fits) DrawState(context, Tone.Success, "", new Point(Math.Max(place.Right - text.Width - 20, place.X), y + 3), 20);
            }
            y += row;
        }
        if (bottom < room.Bottom) DrawState(context, Matches.Count == 0 ? Tone.Warning : Tone.Success, MatchText + (Matches.Count > 0 ? $": {FirstMatches}" : ""), new Point(room.X, bottom + 4), room.Width);
    }

    // Two, as a swapped number often fits one register further on without swapping.
    private string FirstMatches => string.Join(", ", Matches.Take(2).Select(m => m.Address.ToText() + (m.Scale == 1 ? "" : $" × {m.Scale.ToString(CultureInfo.CurrentCulture)}"))) + (Matches.Count > 2 ? ", …" : "");

    /// <summary>Null when some of its registers are not there, or when the order means nothing for one register.</summary>
    private static ModbusAddress? AddressAt(RegisterBlock block, int number, ModbusType type, int order)
    {
        var address = new ModbusAddress(block.Area, number) { Type = type, Unit = block.Unit, Swapped = Orders[order].Swapped, SwappedBytes = Orders[order].SwappedBytes };
        return address.Length == 1 && address.Swapped || !block.Has(address) ? null : address;
    }

    // ---- Mouse and keys ----

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        Choose(e.GetPosition(this));
        e.Handled = true;
    }

    internal void Choose(Point at)
    {
        if (_rows.Find(r => r.Place.Contains(at)) is { Place.Width: > 0 } row) SelectRow(row.Number);
        else if (_cells.Find(c => c.Place.Contains(at)) is { Address: not null } cell) SetCurrentValue(SelectedAddressProperty, cell.Address);
    }

    internal IReadOnlyList<(Rect Place, int Number)> Rows => _rows;
    internal IReadOnlyList<(Rect Place, ModbusAddress Address)> Cells => _cells;
    internal bool IsMarkedAsChanged(int number) => _changed.Contains(number);

    // Keeps the way it is read where there are registers enough.
    private void SelectRow(int number)
    {
        if (Block is not { Values.Count: > 0 } block) return;
        number = Math.Clamp(number, block.Start, block.Start + block.Values.Count - 1);
        var next = (SelectedAddress ?? new ModbusAddress(block.Area, number) { Unit = block.Unit }) with { Number = number };
        SetCurrentValue(SelectedAddressProperty, block.Has(next) ? next : new ModbusAddress(block.Area, number) { Unit = block.Unit });
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Block is not { } block || block.Values.Count <= _fit) return;
        _first = Math.Clamp(_first - Math.Sign(e.Delta) * 3, 0, block.Values.Count - _fit);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Block is not { Values.Count: > 0 } block || SelectedAddress is not { } selected) return;
        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) Copy(selected.ToText());
        else if (Keyboard.Modifiers != ModifierKeys.None) return;
        else switch (e.Key)
        {
            case Key.Up: SelectRow(selected.Number - 1); break;
            case Key.Down: SelectRow(selected.Number + 1); break;
            case Key.PageUp: SelectRow(selected.Number - _fit); break;
            case Key.PageDown: SelectRow(selected.Number + _fit); break;
            case Key.Home: SelectRow(block.Start); break;
            case Key.End: SelectRow(block.Start + block.Values.Count - 1); break;
            case Key.Left or Key.Right:
                var ways = Types.SelectMany(t => Enumerable.Range(0, Orders.Length).Select(o => AddressAt(block, selected.Number, t, o))).OfType<ModbusAddress>().ToList();
                SetCurrentValue(SelectedAddressProperty, ways[Math.Clamp(ways.IndexOf(selected) + (e.Key == Key.Left ? -1 : 1), 0, ways.Count - 1)]);
                break;
            default: return;
        }
        e.Handled = true;
    }

    private static void Copy(string text)
    {
        // Another program may have the clipboard open.
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.ExternalException) { }
    }
}
