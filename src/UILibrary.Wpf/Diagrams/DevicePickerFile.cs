using System.IO;
using System.Text.Json;

namespace UILibrary.Wpf.Diagrams;

/// <summary>Keeps what a <see cref="UiDevicePicker"/> remembers, the favorites, the components used last and the open groups, for the next start of an app.</summary>
public static class DevicePickerFile
{
    /// <summary>Null when there is nothing to go by, or nothing readable: it is a convenience, so a damaged file is no reason to stop.</summary>
    public static DevicePickerMemory? Load(string? path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<DevicePickerMemory>(File.ReadAllText(path)) is { Favorites: not null, Recent: not null, OpenGroups: not null } memory ? memory : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(string? path, DevicePickerMemory memory)
    {
        if (path is null) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(memory));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // the list still works, it only starts afresh next time
    }
}
