using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.App.ViewModels;

public enum Page
{
    Dashboard,
    Hardware,
    Profiles,
    Settings,
    About,
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly DispatcherTimer _statusTimer;

    public MainViewModel(DisplayController controller, AppUi ui)
    {
        Dashboard = new DashboardViewModel(controller, ui);
        Hardware = new HardwareViewModel(controller, ui);
        Profiles = new ProfilesViewModel(controller, ui);
        Settings = new SettingsViewModel(controller, ui);
        _currentPage = Dashboard;

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            StatusMessage = null;
        };

        controller.BusyChanged += (_, busy) => IsBusy = busy;
        Loc.Instance.LanguageChanged += (_, _) => OnLanguageChanged();
    }

    /// <summary>Texts bound through {l:T} update by themselves; computed texts are rebuilt here.</summary>
    private void OnLanguageChanged()
    {
        Dashboard.Rebuild();
        Hardware.Rebuild();
        Profiles.Rebuild();
        Settings.RefreshTexts();
        OnPropertyChanged(nameof(VersionText));
        if (Page == Page.About)
        {
            CurrentPage = new AboutViewModel();
        }
    }

    public DashboardViewModel Dashboard { get; }
    public HardwareViewModel Hardware { get; }
    public ProfilesViewModel Profiles { get; }
    public SettingsViewModel Settings { get; }

    public string VersionText => Loc.F("Common.Version", AppInfo.Version);
    public string Author => AppInfo.Author;

    [ObservableProperty] private object _currentPage;
    [ObservableProperty] private Page _page = Page.Dashboard;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string? _statusMessage;

    [ObservableProperty] private bool _statusIsError;
    [ObservableProperty] private bool _isBusy;

    public bool HasStatus => !string.IsNullOrEmpty(StatusMessage);

    partial void OnPageChanged(Page value) => CurrentPage = value switch
    {
        Page.Hardware => Hardware,
        Page.Profiles => Profiles,
        Page.Settings => Settings,
        Page.About => (object)new AboutViewModel(),
        _ => Dashboard,
    };

    public void ShowStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
        _statusTimer.Stop();
        _statusTimer.Interval = TimeSpan.FromSeconds(isError ? 20 : 8);
        _statusTimer.Start();
    }

    [RelayCommand]
    private void DismissStatus() => StatusMessage = null;

    [RelayCommand]
    private void Navigate(Page page) => Page = page;

    [RelayCommand]
    private static void OpenGitHub() => Shell.Open(AppInfo.AuthorUrl);
}

public sealed partial class AboutViewModel : ObservableObject
{
    public string VersionText => Loc.F("Common.Version", AppInfo.Version);
    public string Author => AppInfo.Author;
    public string AuthorUrl => AppInfo.AuthorUrl;
    public string RepositoryUrl => AppInfo.RepositoryUrl;

    [RelayCommand]
    private static void OpenAuthor() => Shell.Open(AppInfo.AuthorUrl);

    [RelayCommand]
    private static void OpenRepository() => Shell.Open(AppInfo.RepositoryUrl);

    [RelayCommand]
    private static void OpenIssues() => Shell.Open(AppInfo.RepositoryUrl + "/issues");

    [RelayCommand]
    private static void OpenReleases() => Shell.Open(AppInfo.RepositoryUrl + "/releases");

    [RelayCommand]
    private static void OpenLicense() => Shell.Open(AppInfo.RepositoryUrl + "/blob/main/LICENSE");
}
