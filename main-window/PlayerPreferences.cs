using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JellyfinMusic;

// What the user was looking at: the list tab, the library and the album order.
public sealed record ViewPreference(string View, string LibraryId, string Sort);

// Small per-user settings in %LOCALAPPDATA%\JellyfinMusic\preferences.json.
// Every save keeps the fields it does not own.
public static class PlayerPreferences
{
    private sealed record Values(
        bool? TaskbarVisible = null,
        string? View = null,
        string? LibraryId = null,
        string? Sort = null
    );

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static string PathName =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "JellyfinMusic",
            "preferences.json"
        );

    private static Values? Read() =>
        File.Exists(PathName)
            ? JsonSerializer.Deserialize<Values>(File.ReadAllText(PathName))
            : null;

    private static Values ReadOrEmpty()
    {
        try
        {
            return Read() ?? new Values();
        }
        catch
        {
            return new Values();
        }
    }

    private static void Write(Values values)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        string temp = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(values, Options));
            File.Move(temp, PathName, true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    // Unreadable preferences turn the taskbar UI off rather than guessing.
    public static bool LoadTaskbar(bool initial)
    {
        try
        {
            return Read()?.TaskbarVisible ?? initial;
        }
        catch
        {
            return false;
        }
    }

    public static void SaveTaskbar(bool visible) =>
        Write(ReadOrEmpty() with { TaskbarVisible = visible });

    public static ViewPreference? LoadView()
    {
        var values = ReadOrEmpty();
        return values.View is null
            ? null
            : new(values.View, values.LibraryId ?? "", values.Sort ?? "");
    }

    public static void SaveView(ViewPreference view) =>
        Write(
            ReadOrEmpty() with
            {
                View = view.View,
                LibraryId = view.LibraryId,
                Sort = view.Sort,
            }
        );
}
