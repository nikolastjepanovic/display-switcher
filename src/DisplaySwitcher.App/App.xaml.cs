using System.Windows;
using System.Windows.Threading;
using DisplaySwitcher.App.Services;
using DisplaySwitcher.App.ViewModels;
using DisplaySwitcher.App.Views;
using DisplaySwitcher.Core.Localization;
using DisplaySwitcher.Core.Switching;
using DisplaySwitcher.Infrastructure;
using DisplaySwitcher.Windows.Audio;
using DisplaySwitcher.Windows.Detection;
using DisplaySwitcher.Windows.Switching;

namespace DisplaySwitcher.App;

/// <summary>
/// Composition root and application lifetime.
///
/// Startup: parse the command line → load settings and language → one-shot CLI actions
/// or single-instance check → services (message window, hotkeys, tray, audio keeper) →
/// main window → background hardware detection.
///
/// Shutdown: every service that holds a native resource (hotkeys, device notifications,
/// tray icon, COM audio callback, static SystemEvents handler, named mutex/event) is
/// released in <see cref="OnExit"/>, so the process ends completely when the user exits.
/// </summary>
public partial class App : Application
{
    private const string MutexName = @"Local\DisplaySwitcher.SingleInstance.7F3A2C";
    private const string ActivateEventName = @"Local\DisplaySwitcher.Activate.7F3A2C";

    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWait;
    private NativeMessageWindow? _messageWindow;
    private HotkeyService? _hotkeys;
    private TrayIconService? _tray;
    private AudioOutputKeeper? _audioKeeper;
    private DisplayController? _controller;
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;
    private AppUi? _ui;
    private FileLogger? _log;
    private bool _exiting;
    private bool _closingToTray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var cli = CommandLine.Parse(e.Args);

        var paths = AppPaths.Resolve();
        paths.EnsureCreated();
        _log = new FileLogger(paths.LogDirectory);
        var log = _log;
        log.Info($"{AppInfo.Name} {AppInfo.Version} starting (portable: {paths.IsPortable}, args: {string.Join(' ', e.Args)})");
        DispatcherUnhandledException += (_, args) =>
        {
            log.Error("Unhandled UI exception", args.Exception);
            MessageBox.Show(Loc.F("App.Error", args.Exception.Message, paths.LogDirectory), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => log.Error("Unhandled exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            log.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        var engine = new DisplaySwitchingEngine(msg => log.Debug(msg));
        _controller = new DisplayController(
            new WindowsDisplayDetector(),
            engine,
            new ProfileStore(paths, log.Warn),
            new SettingsStore(paths, log.Warn),
            new DisplayMemoryStore(paths, log.Warn),
            new LastKnownGoodStore(paths, log.Warn),
            log,
            paths);
        engine.CloseGapsOnDisable = _controller.Settings.CloseGapsOnDisable;
        Loc.Instance.SetLanguage(_controller.Settings.Language);

        if (cli.Action == CliAction.Help)
        {
            MessageBox.Show(CommandLine.HelpText, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        ThemeManager.Initialize();
        ThemeManager.Apply(_controller.Settings.Theme);
        _ui = new AppUi(_controller);
        _controller.ConfirmChange = _ui.ConfirmChangeAsync;

        // One-shot command-line actions run in this process and exit, even if another instance is open.
        if (cli.IsOneShot)
        {
            await RunOneShotAsync(cli);
            Shutdown();
            return;
        }

        _instanceMutex = new Mutex(true, MutexName, out _ownsMutex);
        if (!_ownsMutex)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ActivateEventName);
                existing.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }

            Shutdown();
            return;
        }

        // A second launch signals this event; a thread-pool wait (no dedicated thread) brings the window forward.
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _activateWait = ThreadPool.RegisterWaitForSingleObject(_activateEvent, (_, _) =>
        {
            if (!_exiting)
            {
                Dispatcher.BeginInvoke(ShowMainWindow);
            }
        }, null, Timeout.Infinite, executeOnlyOnce: false);

        _mainViewModel = new MainViewModel(_controller, _ui);
        _ui.StatusSink = (msg, isError) => _mainViewModel.ShowStatus(msg, isError);
        _ui.IsMainWindowVisible = () => _mainWindow is { IsVisible: true, WindowState: not WindowState.Minimized };

        _controller.SwitchCompleted += OnSwitchCompleted;
        _controller.BusyChanged += OnBusyChanged;

        // Keeps the sound output when a TV/monitor with speakers is turned on or off.
        _audioKeeper = new AudioOutputKeeper(msg => log.Info(msg)) { Enabled = _controller.Settings.KeepAudioDevice };
        _audioKeeper.Restored += OnAudioRestored;
        _ = _audioKeeper.StartAsync();

        _messageWindow = new NativeMessageWindow();
        _messageWindow.RawDisplayEvent += OnRawDisplayEvent;
        _messageWindow.DisplaysChanged += OnDisplaysChanged;
        _hotkeys = new HotkeyService(_messageWindow);
        _controller.ProfilesChanged += OnProfilesOrSettingsChanged;
        _controller.SettingsChanged += OnProfilesOrSettingsChanged;
        RegisterHotkeys();

        _tray = new TrayIconService(_controller, _ui, ShowMainWindow, () => ShowMainWindow(Page.Settings), ExitApplication);

        bool startHidden = cli.StartMinimized || _controller.Settings.StartMinimized;
        if (!startHidden)
        {
            ShowMainWindow();
        }

        // Automatic hardware detection on every launch, in the background.
        await _controller.RefreshAsync();
        if (startHidden)
        {
            MemoryTrimmer.TrimSoon(Dispatcher);
        }
    }

    private void OnSwitchCompleted(object? sender, SwitchResult result)
    {
        string text = result.Message + (result.Warnings.Count > 0 ? " " + string.Join(" ", result.Warnings) : "");
        _ui?.Notify(text, !result.Success);
    }

    private void OnBusyChanged(object? sender, bool busy)
    {
        if (busy)
        {
            _audioKeeper?.NoteDisplayChange();
        }
    }

    private void OnRawDisplayEvent(object? sender, EventArgs e) => _audioKeeper?.NoteDisplayChange();

    private async void OnDisplaysChanged(object? sender, EventArgs e)
    {
        if (_controller is { IsBusy: false } && !_exiting)
        {
            await _controller.OnDisplaysChangedAsync();
        }
    }

    private void OnAudioRestored(object? sender, string deviceName) =>
        Dispatcher.BeginInvoke(() => _ui?.Notify(Loc.F("Audio.Restored", deviceName), false));

    private void OnProfilesOrSettingsChanged(object? sender, EventArgs e)
    {
        if (_audioKeeper is not null && _controller is not null)
        {
            _audioKeeper.Enabled = _controller.Settings.KeepAudioDevice;
        }

        RegisterHotkeys();
    }

    private async Task RunOneShotAsync(CommandLine cli)
    {
        var controller = _controller!;
        await controller.RefreshAsync();
        var result = cli.Action switch
        {
            CliAction.EnableAll => await controller.EnableAllAsync(),
            CliAction.RestoreLastGood => await controller.RestoreLastKnownGoodAsync(),
            _ => await ApplyProfileByNameAsync(controller, cli.ProfileName),
        };

        if (!result.Success)
        {
            MessageBox.Show(result.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static async Task<SwitchResult> ApplyProfileByNameAsync(DisplayController controller, string? name)
    {
        var profile = controller.Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase))
                      ?? controller.Profiles.FirstOrDefault(p => p.Id == name);
        if (profile is null)
        {
            return SwitchResult.Fail(Loc.F("Cli.NoProfile", name, string.Join(", ", controller.Profiles.Select(p => p.Name))));
        }

        return await controller.ApplyProfileAsync(profile.Id);
    }

    private void RegisterHotkeys()
    {
        if (_hotkeys is null || _controller is null || _ui is null)
        {
            return;
        }

        _hotkeys.Clear();
        if (_controller.Settings.HotkeysEnabled)
        {
            foreach (var p in _controller.Profiles.Where(p => !string.IsNullOrWhiteSpace(p.Hotkey)))
            {
                string id = p.Id;
                _hotkeys.Register(p.Hotkey, async () => await _ui.ApplyProfileAsync(id));
            }

            _hotkeys.Register(_controller.Settings.RecoveryHotkey, async () => await _controller.EmergencyEnableAllAsync());
        }

        if (_hotkeys.Failed.Count > 0)
        {
            _controller.Log.Warn($"Hotkeys not registered: {string.Join(", ", _hotkeys.Failed)}");
        }

        _mainViewModel?.Settings.SetHotkeyStatus(_hotkeys.Failed.ToList());
    }

    private void ShowMainWindow() => ShowMainWindow(null);

    private void ShowMainWindow(Page? page)
    {
        if (_mainViewModel is null || _exiting)
        {
            return;
        }

        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow { DataContext = _mainViewModel };
            // "Close to tray" really closes the window: WPF then frees the visual tree, which is
            // most of the memory the app uses. It is rebuilt (quickly) when the window is opened again.
            _mainWindow.Closing += (_, _) => _closingToTray = !_exiting && _controller!.Settings.CloseToTray;
            _mainWindow.StateChanged += (_, _) =>
            {
                if (_mainWindow?.WindowState == WindowState.Minimized)
                {
                    MemoryTrimmer.TrimSoon(Dispatcher);
                }
            };
            _mainWindow.Closed += (_, _) =>
            {
                _mainWindow = null;
                MainWindow = null;
                if (!_exiting && !_closingToTray)
                {
                    ExitApplication();
                    return;
                }

                _closingToTray = false;
                MemoryTrimmer.TrimSoon(Dispatcher);
            };
            MainWindow = _mainWindow;
        }

        if (page is { } p)
        {
            _mainViewModel.Page = p;
        }

        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _controller?.Log.Info("Exiting.");
        foreach (Window w in this.Windows.Cast<Window>().ToList())
        {
            w.Close();
        }

        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        if (_controller is not null)
        {
            _controller.SwitchCompleted -= OnSwitchCompleted;
            _controller.BusyChanged -= OnBusyChanged;
            _controller.ProfilesChanged -= OnProfilesOrSettingsChanged;
            _controller.SettingsChanged -= OnProfilesOrSettingsChanged;
        }

        _tray?.Dispose();
        _hotkeys?.Dispose();
        if (_messageWindow is not null)
        {
            _messageWindow.RawDisplayEvent -= OnRawDisplayEvent;
            _messageWindow.DisplaysChanged -= OnDisplaysChanged;
            _messageWindow.Dispose();
        }

        if (_audioKeeper is not null)
        {
            _audioKeeper.Restored -= OnAudioRestored;
            _audioKeeper.Dispose();
        }

        ThemeManager.Shutdown();
        _activateWait?.Unregister(null);
        _activateEvent?.Dispose();
        if (_instanceMutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }

            _instanceMutex.Dispose();
        }

        _controller?.Dispose();
        _log?.Info("Stopped.");
        base.OnExit(e);
    }
}
