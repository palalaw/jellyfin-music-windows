using System.Reflection;

namespace JellyfinMusic;

public static class AppInfo
{
    public const string ClientName = "JellyfinMusic";

    // The <Version> of MainWindow.csproj, without the source revision suffix.
    // Shown in settings and reported to the Jellyfin server as the client version.
    public static string Version { get; } =
        Assembly
            .GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0]
        ?? "";
}
