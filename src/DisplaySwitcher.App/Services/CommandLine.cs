using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.App.Services;

public enum CliAction
{
    None,
    ApplyProfile,
    EnableAll,
    RestoreLastGood,
    Help,
}

/// <summary>
/// Command-line options. Examples:
///   DisplaySwitcher.exe --minimized
///   DisplaySwitcher.exe --profile "TV Mode"
///   DisplaySwitcher.exe --enable-all
/// </summary>
public sealed record CommandLine(CliAction Action, string? ProfileName, bool StartMinimized)
{
    public static string HelpText => Loc.T("Cli.Help");

    public bool IsOneShot => Action is CliAction.ApplyProfile or CliAction.EnableAll or CliAction.RestoreLastGood;

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        var action = CliAction.None;
        string? profile = null;
        bool minimized = false;

        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i].Trim().ToLowerInvariant();
            switch (a)
            {
                case "--minimized" or "--tray" or "/minimized":
                    minimized = true;
                    break;
                case "--profile" or "-p" or "/profile" when i + 1 < args.Count:
                    action = CliAction.ApplyProfile;
                    profile = args[++i];
                    break;
                case "--enable-all" or "/enable-all":
                    action = CliAction.EnableAll;
                    break;
                case "--restore-last-good" or "/restore-last-good":
                    action = CliAction.RestoreLastGood;
                    break;
                case "--help" or "-h" or "/?" or "-?":
                    action = CliAction.Help;
                    break;
            }
        }

        return new CommandLine(action, profile, minimized);
    }
}
