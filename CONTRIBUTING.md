# Contributing to Display Switcher

Thanks for helping! Display Switcher has to work on a huge variety of graphics cards, monitors, TVs and docks, so **real-world reports are the most valuable contribution of all**.

## Ways to help

### 1. Report your hardware (no coding needed)

1. Open Display Switcher → **Graphics & ports** → **Copy diagnostic report**.
2. Open a [hardware report](https://github.com/nikolastjepanovic/display-switcher/issues/new?template=hardware_report.yml) and paste it.
3. Tell us what worked (turning displays off/on, profiles, shortcuts) and what did not.

Serial numbers are masked in the report. Each report is added to the [compatibility matrix](docs/supported-hardware.md).

### 2. Report a bug

Use the [bug report form](https://github.com/nikolastjepanovic/display-switcher/issues/new?template=bug_report.yml). Please include:

- the diagnostic report,
- what you did, what you expected, what happened,
- the log file from *Settings → Open log folder* (turn on *Detailed diagnostic logging* first and reproduce the problem).

### 3. Suggest a feature

Use the [feature request form](https://github.com/nikolastjepanovic/display-switcher/issues/new?template=feature_request.yml). Check existing issues first.

### 4. Contribute code or documentation

1. Fork the repository and create a branch from `main` (`feature/short-name` or `fix/short-name`).
2. Follow the [developer guide](docs/contributing.md) to build and test.
3. Keep pull requests focused; one change per PR.
4. Add or update unit tests for logic changes (`tests/`).
5. Update `CHANGELOG.md` under **[Unreleased]** and the docs if behaviour changes.
6. Make sure `dotnet build -warnaserror` and `dotnet test` pass.
7. Open the pull request and fill in the template.

## Project principles

These are non-negotiable for code contributions:

1. **Windows-native APIs first.** No NVIDIA/AMD/Intel SDK may become a required dependency. Vendor integrations, if ever added, must be optional extensions.
2. **Never fake capabilities.** Do not claim to physically disconnect HDMI/DisplayPort, do not invent display modes, do not advertise HDR/VRR control that is not implemented.
3. **Never silently downgrade** a resolution or refresh rate. If a saved mode cannot be restored, tell the user.
4. **Safety.** Every configuration change must be validated, verified and rolled back on failure. No destructive registry changes, no driver setting changes, no EDID writes, no driver installs.
5. **No admin rights** for normal operation.
6. **Separation of concerns:** detection, identification, profiles, switching and UI stay in separate classes and projects (see [architecture](docs/architecture.md)).
7. **No compatibility claims without evidence.** The compatibility matrix lists only tested configurations.

## Code style

- C# latest, nullable reference types on, file-scoped namespaces.
- `.editorconfig` is the source of truth for formatting.
- Public types and non-obvious logic get XML doc comments explaining *why*.
- UI text is short, plain language, and explains consequences ("the cable stays connected"). Add every text to both `Strings.en.json` and `Strings.hr.json`; translations to new languages are welcome.

## Code of conduct

Be respectful and constructive. Harassment or personal attacks are not tolerated. Maintainers may remove comments, issues or contributions that do not follow this.

## License

By contributing you agree that your contributions are licensed under the same [PolyForm Noncommercial License 1.0.0](LICENSE) as the project, and that Nikola Stjepanovic may also license them under other terms (for example a commercial license). This keeps the licensing of the project in one hand.
