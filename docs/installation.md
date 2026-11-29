# Installation, updating and uninstalling

Display Switcher runs on **Windows 10 (version 1809 or newer) and Windows 11**, x64 and ARM64.
It is self-contained: you do **not** need to install .NET or any graphics-card software.

## Which download?

| Download | Best for | Where settings are stored |
|---|---|---|
| `DisplaySwitcher-<ver>-win-x64-portable.zip` **(recommended)** | Most people. No installation, nothing left behind when deleted. | `data` folder next to `DisplaySwitcher.exe` |
| `DisplaySwitcher-<ver>-win-x64-setup.exe` | People who prefer a Start-menu entry and an entry in *Installed apps*. | `%APPDATA%\DisplaySwitcher` (logs in `%LOCALAPPDATA%\DisplaySwitcher\logs`) |
| `…-win-arm64-…` | Windows on ARM devices (Snapdragon laptops). | Same as above |

Not sure if your PC is ARM? *Settings → System → About → System type*. "x64-based processor" = x64.

## Portable version (recommended)

1. Download `DisplaySwitcher-<ver>-win-x64-portable.zip` from [Releases](https://github.com/nikolastjepanovic/display-switcher/releases/latest).
2. Optionally [verify the download](verifying-downloads.md).
3. Right-click the ZIP → **Extract All…** and choose any folder (for example `C:\Tools` or a USB stick).
4. Open the `DisplaySwitcher` folder and run **DisplaySwitcher.exe**.

The `portable.txt` file in the folder is what turns on portable mode. Delete it and the app uses your user profile instead.

### Remove the portable version completely

1. If you turned on **Start with Windows**, turn it off in *Settings* first (it is the only thing stored outside the folder).
2. Right-click the tray icon → **Exit**.
3. Delete the `DisplaySwitcher` folder.

Nothing else is left on the PC: no registry entries, no files in `%TEMP%`, no services.

## Installer

1. Run `DisplaySwitcher-<ver>-win-x64-setup.exe`.
2. Choose **Install for me only** (no administrator rights) or **Install for all users**.
3. Optionally tick *Create a desktop shortcut* and *Start Display Switcher with Windows*.

### Uninstall

*Settings → Apps → Installed apps → Display Switcher → ⋯ → Uninstall*.
The uninstaller removes the program and the autostart entry and asks whether to delete your profiles and settings too.

## Updating

- **Portable:** exit the app, extract the new ZIP over the old folder (your `data` folder is kept).
- **Installer:** run the new setup; it updates in place and keeps your settings.

## Windows SmartScreen

Display Switcher is not code-signed yet (code-signing certificates are expensive for a free hobby project).
The first time you run it Windows may show **"Windows protected your PC"**. Click **More info → Run anyway**.
If you want to be sure the file is genuine, [verify it](verifying-downloads.md) first.

## Where are my settings? Why not in Documents?

Microsoft's guidelines reserve *Documents* for files you create and open yourself (photos, text, spreadsheets).
App settings belong in `AppData`, which is also what roaming profiles and backup tools expect. So:

| Mode | Settings & profiles | Logs |
|---|---|---|
| Portable | `<app folder>\data` | `<app folder>\data\logs` |
| Installed | `%APPDATA%\DisplaySwitcher` | `%LOCALAPPDATA%\DisplaySwitcher\logs` |

Files:

| File | Content |
|---|---|
| `settings.json` | Your preferences (language, theme, shortcuts…) |
| `profiles.json` | Your profiles |
| `display-memory.json` | Last resolution/refresh rate/position of each display, used when turning it back on |
| `last-known-good.json` | Last display configuration that worked, for recovery |
| `logs\displayswitcher-YYYYMMDD.log` | Diagnostic log, kept 7 days |

You can open both folders from *Settings → Data & diagnostics*. To back up your profiles use *Profiles → Export* or *Settings → Back up profiles*.

## Language

The app is available in **English** (default) and **Croatian**. Change it in *Settings → Language*; the change is immediate.
