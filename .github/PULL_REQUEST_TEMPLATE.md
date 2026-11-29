## What does this change?

<!-- Short description and the reason for the change. Link the issue: Fixes #… -->

## How was it tested?

- [ ] `dotnet build -warnaserror` and `dotnet test` pass
- [ ] Tried in the app on real hardware (describe GPU / displays below)
- [ ] New logic in `DisplaySwitcher.Core` has unit tests

Hardware used:

## Checklist

- [ ] No GPU-vendor SDK added as a required dependency
- [ ] Every new user-visible text is in **both** `Strings.en.json` and `Strings.hr.json`
- [ ] Native resources are released (`Dispose`, events unsubscribed, COM released)
- [ ] `CHANGELOG.md` updated under **[Unreleased]**
- [ ] Docs updated if behaviour changed
