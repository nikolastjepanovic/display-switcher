# Supported hardware & compatibility matrix

Display Switcher uses only Windows-native APIs that every WDDM display driver implements, so it is **designed** to work with any graphics card that has a normal Windows driver. This page lists what has actually been **tested**. We do not claim compatibility without a report.

**Please add your setup:** open the app → *Graphics & ports* → *Copy diagnostic report*, then open a [hardware report](https://github.com/nikolastjepanovic/display-switcher/issues/new?template=hardware_report.yml).

## Legend

✅ works · ⚠️ works with limitations (see notes) · ❌ does not work · ❔ not tested yet

## Tested configurations

| # | Windows | GPU(s) | Displays & connections | Detect | On/off | Profiles | Refresh kept | Audio keep | Notes | Reporter |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Windows 11 Pro (26300) | NVIDIA GeForce RTX 5070 Ti (driver 32.0.16.2124) + AMD Radeon integrated (no displays) | Acer XV270U 2560×1440 @ 240 Hz (HDMI), AOC Q27G4ZR 2560×1440 (DisplayPort), LG TV 4K (HDMI) | ✅ | ❔ | ❔ | ❔ | ❔ | Detection of 8 NVIDIA + 6 AMD outputs, hybrid GPU, TV without EDID serial. Switching tests pending. | @nikolastjepanovic |

## Test checklist

Use this list when testing a release:

- [ ] Single monitor
- [ ] Two monitors
- [ ] Three or more displays
- [ ] HDMI TV (TV switched off while connected)
- [ ] DisplayPort monitor
- [ ] USB-C / Thunderbolt dock
- [ ] DisplayLink / indirect display
- [ ] Laptop: internal panel + external monitor
- [ ] Hybrid GPU (integrated + dedicated)
- [ ] Mixed resolutions
- [ ] Mixed refresh rates (e.g. 60 Hz + 240 Hz) — rates preserved after on/off
- [ ] HDR display — HDR state unchanged after switching
- [ ] Hot-plug while the app runs (list updates by itself)
- [ ] Two identical monitors without serial numbers
- [ ] Sound stays on the chosen device when the TV turns on/off
- [ ] Global shortcuts while minimised
- [ ] Windows 10 22H2
- [ ] Windows 11 24H2+
- [ ] ARM64

## GPU vendors

| Vendor | Expected | Tested |
|---|---|---|
| NVIDIA GeForce / RTX | ✅ via Display Configuration API | Detection ✅ |
| AMD Radeon | ✅ | Detection ✅ (integrated) |
| Intel integrated / Arc | ✅ | ❔ |
| Qualcomm Adreno (ARM64) | ✅ | ❔ |
| Microsoft Basic Display Adapter | ⚠️ usually a single fixed output | ❔ |
| DisplayLink / USB docks | ⚠️ indirect displays support fewer modes | ❔ |
| Virtual displays (Parsec, VDD, RDP) | ⚠️ shown as virtual | ❔ |
