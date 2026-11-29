# Architecture

Display Switcher is a C# / .NET 10 WPF application organised in layers. Each layer only depends on the layers below it, so logic can be tested without Windows and the UI can change without touching the display engine.

```
┌──────────────────────────────────────────────────────────────┐
│ DisplaySwitcher.App            (WPF, MVVM)                   │
│  Views · ViewModels · tray · global hotkeys · CLI · dialogs   │
│  Services/DisplayController  ← single entry point for actions │
├──────────────────────────────────────────────────────────────┤
│ DisplaySwitcher.Infrastructure (no Windows APIs)             │
│  JSON stores (settings, profiles, display memory, backups)    │
│  AppPaths (portable / installed) · FileLogger                 │
├──────────────────────────────────────────────────────────────┤
│ DisplaySwitcher.Windows        (P/Invoke, COM)               │
│  Detection: QueryDisplayConfig + DisplayConfigGetDeviceInfo   │
│             + EDID (registry, read-only) + DXGI               │
│  Switching: SetDisplayConfig engine (validate/apply/verify)   │
│  Audio:     MMDevice API — keeps the default sound output     │
├──────────────────────────────────────────────────────────────┤
│ DisplaySwitcher.Core           (pure .NET, fully unit-tested) │
│  Models · EDID parser · display identification & matching    │
│  Profiles · layout math · hotkey parsing · localization       │
└──────────────────────────────────────────────────────────────┘
```

| Project | Responsibility | Depends on |
|---|---|---|
| `DisplaySwitcher.Core` | Domain model and all decision logic. No I/O except embedded language files. | — |
| `DisplaySwitcher.Infrastructure` | Persistence and logging. | Core |
| `DisplaySwitcher.Windows` | Everything that calls Windows. | Core |
| `DisplaySwitcher.App` | WPF user interface and application lifetime. | all |
| `tests/DisplaySwitcher.Core.Tests` | Unit tests with mock display configurations. | Core, Infrastructure |
| `tests/DisplaySwitcher.Windows.Tests` | Struct layout tests + read-only tests on the real machine. | Windows |

## Design principles

1. **Windows is the source of truth.** The app never caches the desktop layout as authoritative; every action re-reads `QueryDisplayConfig` first.
2. **No vendor SDKs.** Only APIs every WDDM driver implements (Display Configuration API, DXGI, MMDevice). Works the same on NVIDIA, AMD, Intel, Qualcomm, virtual and USB adapters.
3. **Never fake capabilities.** Logical on/off only (no HDMI hot-plug control), no invented display modes, HDR shown read-only.
4. **Safe by construction.** Validate → apply → verify → rollback. Refuse configurations with zero active displays.
5. **No admin rights, no system modifications.** The only writes outside the app's own folder are Windows' display database (through `SetDisplayConfig`, exactly like Windows Settings) and the optional per-user autostart value.

## Hardware detection

`WindowsDisplayDetector.Detect()` builds a `DisplayInventory`:

1. `QueryDisplayConfig(QDC_ALL_PATHS)` lists every *target* (display output) of every adapter and whether a display is connected (`targetAvailable`). The number of distinct *sources* per adapter is the maximum number of simultaneous displays.
2. `QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS)` gives the active desktop: positions, resolutions and exact signal timing.
3. `DisplayConfigGetDeviceInfo` adds the monitor name, connector type, EDID IDs, preferred (native) mode, adapter path, GDI name and HDR state.
4. The EDID that Windows cached in `HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\…` is parsed (read-only) for serial numbers, model name and max refresh rate.
5. DXGI adds GPU name, vendor/device IDs, video memory and driver version. Adapters that only appear in display paths (some USB/indirect drivers) are still listed.

Detection runs on a background thread at startup, on *Refresh*, and when the hidden message window receives `WM_DISPLAYCHANGE` or a monitor `WM_DEVICECHANGE` (debounced 900 ms). There is no polling.

## Display identification

Names are not unique (two identical monitors report the same name), and adapter LUIDs change on every boot. `DisplayKey` therefore builds a stable key:

1. EDID manufacturer + product + **serial** → survives port changes;
2. otherwise EDID manufacturer + product + monitor **device instance** (per connector);
3. otherwise adapter device path + target ID.

Profiles store the full `DisplayIdentity`. `DisplayMatcher` scores every live display against it (model must match, a different serial is a hard "no", connector and adapter add confidence) and assigns each live display at most once. Ties are reported as *ambiguous* and never guessed; the user can remap.

## Switching engine

`DisplaySwitchingEngine` builds configurations with `SDC_USE_SUPPLIED_DISPLAY_CONFIG` — never blind clone/extend flags for custom layouts:

```
read active + all paths → backup
build plan (keep active paths, remove disabled, add enabled with a free source)
compose modes (primary at 0,0, close gaps, resolve overlaps)
SetDisplayConfig(SDC_VALIDATE)        ← nothing changes yet
SetDisplayConfig(SDC_APPLY | SAVE_TO_DATABASE | ALLOW_CHANGES)
re-read and verify every display's state and the primary
mismatch → restore backup
```

Modes are tried in three strategies: **saved** (exact remembered timing, e.g. 2560×1440 @ 240 Hz) → **preferred** (driver's native mode) → **Windows chooses**. A warning is reported whenever the saved mode could not be used.

The application layer (`DisplayController`) adds: serialisation of operations, the *Keep these display settings?* confirmation for risky switches, the last-known-good backup, and display memory updates.

## Audio keeper

Turning on a TV or monitor with speakers makes Windows move the default playback device to it. `AudioOutputKeeper` listens to `IMMNotificationClient.OnDefaultDeviceChanged`. During a 10-second window after any display change, a change of the default device is reverted to the previously used device (if it still exists) through `IPolicyConfig::SetDefaultEndpoint` — the same mechanism the Windows Sound control panel uses. Outside that window changes are treated as the user's choice.

## Localization

All user-visible text is in `src/DisplaySwitcher.Core/Localization/Strings.<lang>.json` (embedded resources). `Loc` looks up the current language, falls back to English, then to the key. XAML uses `{l:T Key}`, which binds to `Loc`'s indexer so the UI switches language live. Unit tests check that every language has exactly the English keys and the same `{0}` placeholders.

**Adding a language:** copy `Strings.en.json` to `Strings.<code>.json`, translate the values, add the language to `Loc.Languages`, add a radio button in `SettingsView.xaml`. The tests tell you if anything is missing.

## Lifetime and resources

`App.OnExit` disposes every native resource: hotkeys (`UnregisterHotKey`), device notifications, the hidden message window, the tray icon and its menu/fonts, the COM audio callback, the static `SystemEvents` handler, the single-instance mutex and activation event. A soak test (200 refreshes, 75 page changes) shows stable handle, GDI and USER object counts, memory that levels off, and a clean exit with code 0.

Memory: the single-file exe is published **uncompressed** (a compressed single-file app unpacks the whole runtime into RAM on every start). With *Close to tray*, closing the window really closes it, so WPF releases the visual tree; `MemoryTrimmer` then compacts the managed heap once and trims the working set. The app idles in the tray at roughly 10–15 MB of working set; with the window open it uses about 150–250 MB, which is normal for a WPF app.

## Persistence

JSON files written atomically (write to `*.tmp`, then replace). Corrupt files are kept as `*.corrupt` and defaults are used. See [installation.md](installation.md#where-are-my-settings-why-not-in-documents) for locations.

## Known Windows API limitations

| Topic | Limitation |
|---|---|
| Physical disconnect | Software cannot drop the HDMI/DP hot-plug signal on standard GPUs. Turning off is logical. |
| Display power state | Windows does not report whether a TV is powered on if it keeps the HDMI link up. |
| HDR / VRR / scaling | Not part of `SetDisplayConfig` path data; Windows keeps them per display. Shown, not changed. |
| Backups after reboot | Saved configurations contain adapter LUIDs, which change on reboot; restore then falls back to Windows' extend topology. |
| Default audio device | No documented API; `IPolicyConfig` is undocumented but stable since Windows 7. |
| Remote Desktop | Only the virtual remote display is visible; changes are refused. |
