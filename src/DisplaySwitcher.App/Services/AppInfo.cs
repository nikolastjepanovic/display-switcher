using System.Reflection;

namespace DisplaySwitcher.App.Services;

public static class AppInfo
{
    public const string Name = "Display Switcher";
    public const string Author = "Nikola Stjepanovic";
    public const string AuthorUrl = "https://github.com/nikolastjepanovic";
    public const string RepositoryUrl = "https://github.com/nikolastjepanovic/display-switcher";

    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var info = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(info))
        {
            return Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        int plus = info.IndexOf('+', StringComparison.Ordinal);
        return plus > 0 ? info[..plus] : info;
    }
}
