# Changelog

All notable changes to Display Switcher are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.3] - 2026-12-03

### Fixed

- The emergency hotkey (`Ctrl+Alt+0`) did not work: Windows refused the request. It now turns on every connected display, including one that Windows' own *Extend* leaves off, at its highest refresh rate.
- The profile editor offered only 60 Hz for a display that is off (for example a TV that supports 120 Hz). The refresh rates announced by the display itself are now offered as well.
- Changes made in Windows Settings at the same moment as a switch no longer cause "Display detection failed" errors or a failed restore: Display Switcher waits a moment and tries again.

## [0.1.2] - 2026-12-03

### Fixed

- Switching from one monitor to another one (for example from the left monitor alone to the main monitor alone) could fail with "The display driver reported a general failure" and leave the old monitor on.
- A profile now also finds a TV that reports a generic name such as "RTK TV" instead of its own (some TVs do this while starting up or after an input change), as long as it is connected to the same port.
- When a display that was off is turned on, the confirmation countdown is at least 30 seconds, so a TV that is slow to show a picture is not switched back before you can click *Keep changes*.

## [0.1.1] - 2026-12-02

### Added

- **Keep the profile when a display is unplugged or switched off** (Settings, on by default). When a monitor is turned off with its power button or its cable is unplugged, Windows applies its own saved layout for the remaining displays and can turn the main display off. The last applied profile is now put back automatically, as long as every display it turns on is still connected. Layout changes made in Windows Settings are respected.

### Fixed

- Switching from TV mode to a monitor profile could leave the monitors at 60 Hz instead of the refresh rate saved in the profile.
- A display that is already running in the requested resolution and refresh rate is no longer reset when a profile is applied, so it does not go black for a moment.
- A profile that turns a display off can be applied while that display is unplugged or switched off, without asking about the missing display.

## [0.1.0] - 2026-11-29

First public preview.

### Added

- **Automatic hardware detection** on every launch, in the background, and whenever Windows reports a display, monitor or dock change:
  graphics adapters (name, vendor, PCI IDs, driver version, video memory), every display output each adapter reports (HDMI, DisplayPort, USB-C/Thunderbolt, DVI, internal panels…), the maximum number of simultaneous displays per GPU, and every connected display with resolution, refresh rate, position, native mode, EDID details and HDR state.
- **Refresh** button and tray command to detect again on demand.
- **Turn displays on and off logically** while the cable stays connected, so the mouse and windows can no longer move onto a TV that is switched off.
- Turning a display back on restores its **last resolution, exact refresh timing and position**.
- **Make main display** for any active display.
- **Identify**: large number overlay on every display.
- **Profiles**, ready on first start from the connected hardware: *Two monitors*, *One monitor* and *TV mode* (only the TV on; a TV is recognised by its name or size). Unlimited custom profiles: rename, duplicate, reorder, delete, import/export.
- **Simple profile editor**: one on/off switch per display, *Make main* and a resolution / refresh rate list for each display. Changes are shown as *unsaved* until you save or discard them. *Current layout* shows how the displays are right now and can be saved as a profile; the profile that matches the current layout is marked *Active*.
- **Stable display identification** using EDID manufacturer/product/serial, monitor device instance, adapter path and connector, with safe handling of identical monitors and missing serial numbers.
- **Global keyboard shortcuts** (`Ctrl+Alt+1/2/3` for the default profiles, `Ctrl+Alt+0` emergency "turn everything on") with duplicate detection.
- **System tray** with profiles, per-display on/off, turn on all, refresh, settings and exit.
- **Safety**: validate → apply → verify → automatic rollback (verification waits up to 8 s for slow TVs); "Keep these display settings?" confirmation with automatic revert for risky switches (turning a display on and another off, or turning off the main display); last-known-good configuration; refuses to turn off the last display.
- **Settings**: start with Windows, start minimised, close to tray, light/dark/system theme, confirmation timeout, gap closing, detailed logging, profile backup, open data/log folders.
- **Command line**: `--profile`, `--enable-all`, `--restore-last-good`, `--minimized`, `--help`.
- **Diagnostic report** for bug reports and the compatibility matrix.
- **Keep sound output**: when a TV or monitor with speakers is turned on or off, the previously used playback device is restored automatically (can be turned off).
- **English and Croatian** user interface with live switching; all text lives in JSON language files, so new languages are easy to add.
- **Light on memory**: closing the window to the tray frees the user interface, so the app idles at about 10–15 MB of RAM in the tray.
- **Portable mode that leaves nothing behind**: settings, profiles and logs live in a `data` folder next to the app, and no files are extracted to `%TEMP%`.
- Portable ZIP (recommended) and installer (per-user or all users) for **x64 and ARM64**, self-contained (no .NET install required).
- Release pipeline with SHA256 checksums, build-provenance attestations and optional VirusTotal scanning.

### License

- Released under the **MIT License**: free to use.

### Known limitations

- Turning a display off is logical only. The HDMI/DisplayPort hot-plug signal is not changed (this is not possible from software on standard hardware).
- HDR, VRR/G-SYNC/FreeSync and display scaling (DPI) are not changed by profiles. Windows keeps these per display.
- Changing the default sound device uses `IPolicyConfig`, which is undocumented (but stable since Windows 7).
- Saved configurations for rollback contain adapter IDs that change after a reboot; after a reboot the emergency fallback (Windows extend) is used instead.
- Not code-signed yet, so SmartScreen may warn on first launch.

[Unreleased]: https://github.com/nikolastjepanovic/display-switcher/compare/v0.1.3...HEAD
[0.1.3]: https://github.com/nikolastjepanovic/display-switcher/compare/v0.1.2...v0.1.3
[0.1.2]: https://github.com/nikolastjepanovic/display-switcher/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/nikolastjepanovic/display-switcher/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/nikolastjepanovic/display-switcher/releases/tag/v0.1.0
