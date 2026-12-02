# Troubleshooting

## I see a black screen after switching

Don't worry — Display Switcher has several safety nets:

1. **Wait 15 seconds** (30 seconds when a display was turned on). Risky switches (one display on, another off) are reverted automatically unless you click *Keep changes*.
2. Press **`Ctrl+Alt+0`** — turns every connected display on using Windows' own *Extend* mode.
3. Press **`Win+P`** and choose *Extend* (built into Windows, works without the app).
4. Run `DisplaySwitcher.exe --restore-last-good` or `--enable-all` from another device's remote session, or from *Win+R*.

## My mouse still moves onto the TV

The TV is probably still **on** in Windows. On the Dashboard, switch the TV's card **Off**. Turned-off displays are removed from the desktop, so the cursor cannot reach them.

If Windows turns the TV back on by itself when the TV wakes up, use the *Two monitors* profile (`Ctrl+Alt+1`), which turns the TV off again.

## My sound switches to the TV/monitor

Turn on *Settings → Sound → Keep my sound output when displays change* (on by default). When Windows switches the default playback device within 10 seconds of a display change, Display Switcher puts your previous device back.

If you *want* sound on the TV, select the TV in the Windows sound settings more than 10 seconds after turning it on, or turn the option off.

## A display is "Connected, turned off" and won't turn on

- Check how many displays your graphics card can drive at once on *Graphics & ports* ("Up to N displays at the same time"). Turn another display off first if the limit is reached.
- Make sure the display itself is powered on and on the right input.
- Some docks and adapters only wake up after the display is power-cycled.
- Look in the log (*Settings → Open log folder*) for the Windows error code and include it in a bug report.

## The refresh rate dropped after turning a display back on

Display Switcher stores the exact timing of every display while it is on and restores it. If Windows refuses the stored mode (for example after a cable change), the app tells you with a warning instead of silently changing it. Set the refresh rate once in *Windows Settings → Display → Advanced display*; the new value is remembered from then on.

## A profile says a display "is not connected" or "several identical displays match"

- **Not connected:** connect and switch on the display, or use **Remap…** on the *Profiles* page to point the entry at another display.
- **Several identical displays match:** two monitors of the same model without serial numbers were moved to different ports. Use **Remap…** once; the profile then follows the connector.

## A keyboard shortcut does nothing

Another program has already registered the same shortcut. *Settings → Keyboard shortcuts* lists shortcuts that could not be registered. Pick a different one on the *Profiles* page.

## HDR / G-SYNC / FreeSync / scaling changed

Display Switcher does not change these settings. Windows remembers them per display and per configuration. Display Switcher only shows the HDR state for information.

## The app doesn't start / crashes

1. Check the log folder: portable `data\logs`, installed `%LOCALAPPDATA%\DisplaySwitcher\logs`.
2. Turn on *Detailed diagnostic logging*, reproduce, and attach the log to a [bug report](https://github.com/nikolastjepanovic/display-switcher/issues/new?template=bug_report.yml).
3. If settings are corrupt, the app keeps a `*.corrupt` copy and starts with defaults.

## Running on Windows 10

Fully supported from version 1809. The interface uses the Segoe MDL2 icon font on Windows 10 and Segoe Fluent Icons on Windows 11; the dark title bar requires Windows 10 20H1 or newer.

## Remote Desktop

Inside a Remote Desktop session Windows reports the virtual remote display, not your physical monitors, and display changes are refused. Use the app locally.
