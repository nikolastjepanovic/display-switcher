namespace DisplaySwitcher.Infrastructure;

/// <summary>
/// Where the app keeps its files.
///
/// Installed:  %APPDATA%\DisplaySwitcher (settings, profiles) and %LOCALAPPDATA%\DisplaySwitcher\logs.
/// Portable:   a "data" folder next to the executable. Portable mode is enabled by a file
///             named "portable.txt" next to DisplaySwitcher.exe (shipped in the portable ZIP).
/// </summary>
public sealed class AppPaths
{
    public const string PortableMarker = "portable.txt";

    public AppPaths(string dataDirectory, string logDirectory, bool isPortable)
    {
        DataDirectory = dataDirectory;
        LogDirectory = logDirectory;
        IsPortable = isPortable;
    }

    public string DataDirectory { get; }
    public string LogDirectory { get; }
    public bool IsPortable { get; }

    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public string ProfilesFile => Path.Combine(DataDirectory, "profiles.json");
    public string DisplayMemoryFile => Path.Combine(DataDirectory, "display-memory.json");
    public string LastKnownGoodFile => Path.Combine(DataDirectory, "last-known-good.json");

    public static AppPaths Resolve()
    {
        string exeDir = AppContext.BaseDirectory;
        if (File.Exists(Path.Combine(exeDir, PortableMarker)))
        {
            string data = Path.Combine(exeDir, "data");
            return new AppPaths(data, Path.Combine(data, "logs"), isPortable: true);
        }

        string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DisplaySwitcher");
        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DisplaySwitcher", "logs");
        return new AppPaths(roaming, local, isPortable: false);
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogDirectory);
    }
}
