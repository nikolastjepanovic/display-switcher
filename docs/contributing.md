# Developer guide

How to build, run, test and extend Display Switcher. For *how to contribute* (issues, pull requests, rules) see [CONTRIBUTING.md](../CONTRIBUTING.md).

## Requirements

- Windows 10 1809+ or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (pinned in `global.json`, newer feature bands are allowed)
- Any editor: Visual Studio 2022 17.14+/2026, JetBrains Rider, or VS Code with C# Dev Kit
- Optional: [Inno Setup 6](https://jrsoftware.org/isinfo.php) to build the installer locally

## Build, run, test

```powershell
dotnet build                                   # whole solution
dotnet run --project src/DisplaySwitcher.App   # start the app
dotnet test                                    # all tests
./build/build.ps1                              # release artifacts in artifacts/release
./build/build.ps1 -Runtimes win-x64 -SkipTests # faster local package
```

> [!TIP]
> If the repository lives in a very deep folder you may hit Windows' 260-character path limit during build. Clone it to a short path such as `C:\src\display-switcher`.

The test project `DisplaySwitcher.Windows.Tests` contains read-only tests against your real displays. They print a diagnostic report (`dotnet test --logger "console;verbosity=detailed"`) and never change your configuration — `SetDisplayConfig` is only called with `SDC_VALIDATE`.

## Repository layout

```
src/
  DisplaySwitcher.Core/            Models, identification, profiles, layout, hotkeys, localization
    Localization/Strings.en.json   English text (default)
    Localization/Strings.hr.json   Croatian text
  DisplaySwitcher.Infrastructure/  JSON stores, paths, logger
  DisplaySwitcher.Windows/         Interop, detection, switching engine, audio keeper
  DisplaySwitcher.App/             WPF app (Views, ViewModels, Services, Themes)
tests/
  DisplaySwitcher.Core.Tests/      Unit tests with mock configurations
  DisplaySwitcher.Windows.Tests/   Interop layout tests + live read-only tests
build/                             build.ps1, icon generator
installer/                         Inno Setup script
docs/                              Documentation
.github/                           CI, release workflow, issue templates
```

See [architecture.md](architecture.md) for how the pieces fit together.

## Conventions

- **MVVM** with [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/) (`[ObservableProperty]`, `[RelayCommand]`). Views have almost no code-behind.
- **All actions go through `DisplayController`** (UI, tray, hotkeys and CLI share one code path).
- **No user-visible string literals in code.** Add a key to *both* `Strings.en.json` and `Strings.hr.json` and use `Loc.T("Key")`, `Loc.F("Key", args)` or `{l:T Key}` in XAML. The localization tests fail if a language is missing a key or a placeholder.
- **Native resources are always released**: implement `IDisposable`, unsubscribe events in `Dispose`, release COM objects with `Marshal.ReleaseComObject`.
- **Central package versions** in `Directory.Packages.props`, shared build settings and the version number in `Directory.Build.props`.
- Warnings are errors in CI (`-warnaserror`).

## Adding a feature: checklist

1. Put decision logic in **Core** and cover it with unit tests.
2. Put Windows calls in **Windows**, behind small, documented methods.
3. Expose the action on `DisplayController`, then wire UI/tray/hotkey/CLI.
4. Add text keys in every language file.
5. Update `CHANGELOG.md` (*Unreleased*) and the relevant docs.

## Debugging display changes

- Turn on *Settings → Detailed diagnostic logging*; every `SetDisplayConfig` call and its Windows error code is logged.
- If you end up without a picture: wait for the automatic revert, press `Ctrl+Alt+0`, or `Win+P → Extend`.
- Useful references: [Connecting and configuring displays](https://learn.microsoft.com/windows-hardware/drivers/display/connecting-and-configuring-displays), [SetDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setdisplayconfig), [QueryDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig).
