# Command line

```text
DisplaySwitcher.exe [options]
```

| Option | What it does |
|---|---|
| *(none)* | Starts the app (or brings the running one to the front). |
| `--minimized` | Starts hidden in the system tray. Used by *Start with Windows*. |
| `--profile "<name>"` | Applies the profile with that name (case-insensitive), then exits. |
| `--enable-all` | Turns on every connected display, then exits. |
| `--restore-last-good` | Restores the last configuration that worked, then exits. |
| `--help` | Shows the list of options. |

Notes:

- `--profile`, `--enable-all` and `--restore-last-good` run once and exit. They work even while the app is already running in the tray.
- Risky profile switches still show the *Keep these display settings?* dialog and revert automatically without an answer.
- If something fails, a message box explains why (for example a profile name that does not exist).

## Examples

Desktop shortcut that switches to TV mode:

1. Right-click the desktop → *New → Shortcut*.
2. Location: `"C:\Tools\DisplaySwitcher\DisplaySwitcher.exe" --profile "TV mode"`
3. Name it *TV mode*.

Stream Deck / macro keyboards: use a *System → Open* action with the same command.

Task Scheduler (for example "turn everything on when I log in"): action *Start a program*, program `DisplaySwitcher.exe`, arguments `--enable-all`.
