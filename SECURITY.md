# Security policy

## Supported versions

Only the latest release receives fixes. Please update before reporting.

| Version | Supported |
|---|---|
| Latest release | ✅ |
| Older releases | ❌ |

## Reporting a vulnerability

Please **do not open a public issue** for security problems.

Report privately through GitHub: **[Security → Report a vulnerability](https://github.com/nikolastjepanovic/display-switcher/security/advisories/new)**.

Include what you found, how to reproduce it, and the version. You will get an answer as soon as possible; confirmed issues are fixed in a new release and credited in the changelog (unless you prefer otherwise).

## What Display Switcher does and does not do

To make reviews easier, here is the complete list of system interaction:

| Area | Access |
|---|---|
| Display configuration | `QueryDisplayConfig`, `DisplayConfigGetDeviceInfo` (read), `SetDisplayConfig` (write, only on user action, validated first) |
| GPU information | DXGI adapter enumeration (read) |
| Sound output | Windows audio API (MMDevice): reads the default playback device and, only if *Keep my sound output* is on, sets it back after a display change |
| EDID | `HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\…\Device Parameters\EDID` (**read only**) |
| Autostart | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\DisplaySwitcher` (only when you enable *Start with Windows*) |
| Theme | `HKCU\…\Themes\Personalize\AppsUseLightTheme` (read) |
| Files | `%APPDATA%\DisplaySwitcher`, `%LOCALAPPDATA%\DisplaySwitcher\logs`, or the portable `data` folder |
| Network | **None.** The app never connects to the internet. Links in the About page open in your browser only when you click them. |
| Privileges | Runs as a normal user (`asInvoker`). No service, no driver, no elevation. |

## Verifying releases

Release files are built by GitHub Actions from tagged source, published with SHA256 checksums and signed build-provenance attestations, and scanned by VirusTotal. See [docs/verifying-downloads.md](docs/verifying-downloads.md).
