<div align="center">

<img src="docs/images/icon.png" width="96" alt="Display Switcher icon" />

# Display Switcher

**Turn monitors and TVs on and off without unplugging cables, switch display profiles with one click or a keyboard shortcut, and stop your mouse from escaping onto a TV that is switched off.**

Free for personal use · Windows 10 & 11 · NVIDIA, AMD, Intel and more · English & Hrvatski · No admin rights

[![CI](https://github.com/nikolastjepanovic/display-switcher/actions/workflows/ci.yml/badge.svg)](https://github.com/nikolastjepanovic/display-switcher/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/nikolastjepanovic/display-switcher?include_prereleases&label=download)](https://github.com/nikolastjepanovic/display-switcher/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/nikolastjepanovic/display-switcher/total)](https://github.com/nikolastjepanovic/display-switcher/releases)
[![License: PolyForm Noncommercial](https://img.shields.io/badge/license-PolyForm%20Noncommercial%201.0.0-blue)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6)

**[Download](#download)** · [Features](#features) · [How it works](#how-it-works) · [Documentation](#documentation) · [FAQ](#faq) · [License](#license)

<img src="docs/images/dashboard.png" width="820" alt="Display Switcher dashboard" />

</div>

---

## Why?

When a TV is connected over HDMI, Windows often keeps treating it as an active display even when the TV is switched off. The result:

- your **mouse disappears** off the edge of your monitor onto an invisible screen,
- **windows and games open on the TV** you cannot see,
- **your sound jumps to the TV** whenever it turns on or off,
- your desktop layout changes every time the TV wakes up.

Display Switcher lets you **logically turn a display off** (the cable stays plugged in) and turn it back on later with exactly the same resolution, refresh rate and position — and it keeps your sound where you want it. Save complete setups as **profiles** like *Two monitors*, *One monitor* or *TV mode* (created for you on first start) and switch between them with one click, from the tray, or with a global shortcut.

## Features

| | |
|---|---|
| 🔍 **Automatic hardware detection** | On every launch, in the background: graphics cards, driver versions, every display output (HDMI, DisplayPort, USB-C, DVI…), how many displays each GPU can drive at once, and which displays are connected and on. Updates by itself when you plug in a monitor or dock. **Refresh** button for a manual check. |
| 🖥️ **Turn any display on or off** | One switch per display. The display leaves the desktop, so the mouse and windows can no longer go there. Turning it back on restores its exact resolution, refresh rate (e.g. 240 Hz) and position. |
| 🔊 **Sound stays put** | When a TV or monitor with speakers turns on or off, Windows switches your sound to it. Display Switcher puts it back on the device you were using. |
| ⭐ **Main display** | Make any display the Windows main (primary) display in one click. |
| 🗂️ **Profiles** | *Two monitors*, *One monitor* and *TV mode* are ready on first start. Each profile has one switch per display, a *Make main* button and a resolution / refresh rate list — no layout to capture by hand. Unsaved changes are clearly marked. Unlimited profiles; rename, duplicate, reorder, delete, import and export. |
| ⌨️ **Global shortcuts** | `Ctrl+Alt+1` Two monitors, `Ctrl+Alt+2` One monitor, `Ctrl+Alt+3` TV mode — or your own. Work while the app is minimised. Duplicates are prevented. |
| 🧷 **System tray** | Switch profiles and turn single displays on/off from the tray without opening the window. |
| 🛟 **Safety first** | Every change is validated, verified afterwards and rolled back automatically if Windows does not end up in the requested state. Risky switches ask *Keep these display settings?* and revert after 15 s without an answer. `Ctrl+Alt+0` turns every display back on. |
| 🔢 **Identify** | Shows a big number on each screen. Works with identical monitors. |
| 🏷️ **Reliable identification** | Displays are recognised by EDID manufacturer, product and serial number plus the connector — not by name — so identical monitors are never mixed up and profiles survive reboots. |
| 🌍 **English & Hrvatski** | Switch the language in Settings; the whole app changes instantly. |
| 🧹 **Leaves nothing behind** | Portable version keeps everything in its own folder. Delete the folder and it is gone. No services, no drivers, no admin rights. |

<details>
<summary><b>More screenshots</b></summary>

| Displays | Graphics & ports |
|---|---|
| <img src="docs/images/displays.png" alt="Display cards with on/off switches" /> | <img src="docs/images/graphics-and-ports.png" alt="Graphics cards and their outputs" /> |
| **Profiles** | **Croatian interface** |
| <img src="docs/images/profiles.png" alt="Profile editor" /> | <img src="docs/images/croatian.png" alt="Croatian interface" /> |

</details>

## Download

Get the latest version from **[Releases](https://github.com/nikolastjepanovic/display-switcher/releases/latest)**.

| You want | Download |
|---|---|
| **Portable** — recommended: no installation, delete the folder to remove it | `DisplaySwitcher-<version>-win-x64-portable.zip` |
| **Installer** — Start-menu entry and uninstall from Windows Settings | `DisplaySwitcher-<version>-win-x64-setup.exe` |
| **Windows on ARM** (Snapdragon laptops) | `…-win-arm64-portable.zip` or `…-win-arm64-setup.exe` |

**Requirements:** Windows 10 version 1809 or newer, or Windows 11. Any graphics card with a normal Windows driver. No .NET, no NVIDIA/AMD/Intel control panel needed.

> [!NOTE]
> The app is not code-signed yet, so Windows SmartScreen may show *"Windows protected your PC"* the first time. Click **More info → Run anyway**. You can [verify the file](#verify-your-download) first.

### Portable (recommended)

1. Extract the ZIP anywhere, e.g. `C:\Tools`.
2. Run `DisplaySwitcher\DisplaySwitcher.exe`.

Settings, profiles and logs are stored in `DisplaySwitcher\data`. **To remove it:** turn off *Start with Windows* if you enabled it, exit from the tray, delete the folder. Nothing else is left on your PC.

### Installer

Run the setup, choose *Install for me only* (no admin rights) or *for all users*. Uninstall from *Settings → Apps → Installed apps*; the uninstaller asks whether to delete your profiles too.

Full details, including where every file lives: [docs/installation.md](docs/installation.md).

### Verify your download

Every release lists the **SHA256** hash of each file (also in `SHA256SUMS.txt`), is built by [GitHub Actions](.github/workflows/release.yml) directly from this source code, carries a **signed build-provenance attestation**, and is scanned on **VirusTotal** (links at the bottom of the release notes).

```powershell
Get-FileHash .\DisplaySwitcher-0.1.0-win-x64-portable.zip -Algorithm SHA256
gh attestation verify .\DisplaySwitcher-0.1.0-win-x64-portable.zip --repo nikolastjepanovic/display-switcher
```

Guide: [docs/verifying-downloads.md](docs/verifying-downloads.md).

## Quick start

1. **Open Display Switcher.** It detects your graphics cards and displays automatically.
2. **Turn the TV off** with its switch on the Dashboard. Your mouse can no longer leave your monitor.
3. Or use the ready-made profiles: **Two monitors** (`Ctrl+Alt+1`), **One monitor** (`Ctrl+Alt+2`) and **TV mode** (`Ctrl+Alt+3`) — on the Dashboard, in the tray, or with the shortcut.
4. To change a profile, open **Profiles**, switch displays on or off, pick the main display and resolution, and click **Save**.

## How it works

Display Switcher talks **only to Windows**, never to GPU vendor software:

```
Windows Display Configuration API + DXGI + EDID (read-only) + Windows audio API
        ↓
Detection → Identification → Profiles → Switching engine (validate → apply → verify → rollback)
        ↓
WPF user interface · tray · global shortcuts · command line
```

- Turning a display **off is logical**: Windows stops using it, exactly like *Disconnect this display* in Windows Settings. The HDMI/DisplayPort cable is **not** physically disconnected (no software can do that), so some TVs may still say a source is connected.
- **No driver settings, no EDID writes, no registry hacks, no driver installs, no internet access.**
- HDR state is **shown** but not changed; Windows keeps HDR settings per display.

Read more in [docs/architecture.md](docs/architecture.md).

## Command line

```powershell
DisplaySwitcher.exe --profile "TV mode"     # apply a profile, then exit
DisplaySwitcher.exe --enable-all            # turn every display on, then exit
DisplaySwitcher.exe --restore-last-good     # restore the last working configuration
DisplaySwitcher.exe --minimized             # start in the tray
```

Great for desktop shortcuts, Stream Deck buttons or Task Scheduler. See [docs/command-line.md](docs/command-line.md).

## Compatibility

Built on Windows-native APIs that every WDDM display driver implements, so it is designed to work with NVIDIA GeForce/RTX, AMD Radeon, Intel integrated and Arc, Qualcomm Adreno, hybrid-GPU laptops, docks, USB-C and Thunderbolt displays. Tested configurations are listed in the **[compatibility matrix](docs/supported-hardware.md)** — please add yours via *Graphics & ports → Copy diagnostic report* and a [hardware report](https://github.com/nikolastjepanovic/display-switcher/issues/new?template=hardware_report.yml).

## FAQ

**My screen went black after switching!** Wait 15 seconds — risky changes revert automatically. Or press `Ctrl+Alt+0` (turns every display on), or `Win+P` → *Extend*.

**Will my 144 Hz / 240 Hz monitor drop to 60 Hz?** No. The exact timing of each display is remembered and restored. If Windows rejects the saved mode, the app tells you instead of silently downgrading.

**My sound keeps switching to the TV.** Make sure *Settings → Sound → Keep my sound output when displays change* is on (default).

**Does it need admin rights?** No.

**Can I use it at work / in a company?** Personal and other noncommercial use is free. For commercial use, please [contact the author](https://github.com/nikolastjepanovic).

More answers in [docs/troubleshooting.md](docs/troubleshooting.md).

## Documentation

- [Installation, update & uninstall](docs/installation.md)
- [Verifying downloads (SHA256, attestations, VirusTotal)](docs/verifying-downloads.md)
- [Command line](docs/command-line.md)
- [Troubleshooting](docs/troubleshooting.md)
- [Supported hardware & compatibility matrix](docs/supported-hardware.md)
- [Architecture](docs/architecture.md)
- [Contributing](CONTRIBUTING.md) · [Developer guide](docs/contributing.md) · [Releasing](docs/releasing.md)
- [Changelog](CHANGELOG.md) · [Security policy](SECURITY.md)

## Building from source

```powershell
git clone https://github.com/nikolastjepanovic/display-switcher.git
cd display-switcher
dotnet test
dotnet run --project src/DisplaySwitcher.App
./build/build.ps1          # portable ZIPs + installers + SHA256SUMS.txt in artifacts/release
```

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). See the [developer guide](docs/contributing.md).

## Contributing

Bug reports, hardware reports, translations and pull requests are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md).

## License

Display Switcher is **source-available** under the [PolyForm Noncommercial License 1.0.0](LICENSE):

- ✅ free to use, study, modify and share for **personal and other noncommercial** purposes (also schools, charities and public institutions),
- ✅ you must keep the author notice: *Copyright (c) 2026 Nikola Stjepanovic*,
- ❌ commercial use requires permission from the author.

© 2026 [Nikola Stjepanovic](https://github.com/nikolastjepanovic)

<div align="center">
<sub>Made by <a href="https://github.com/nikolastjepanovic">Nikola Stjepanovic</a></sub>
</div>
