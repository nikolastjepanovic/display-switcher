# Releasing (maintainers)

Releases are fully automated by [`.github/workflows/release.yml`](../.github/workflows/release.yml).

## One-time setup

1. **VirusTotal (optional, recommended):** create a free account at [virustotal.com](https://www.virustotal.com/), copy your API key from your profile, and add it to the repository as a secret named `VT_API_KEY` (*Settings → Secrets and variables → Actions → New repository secret*). Without it, everything else still works and the scan step is skipped.
2. *Settings → Actions → General → Workflow permissions*: **Read and write permissions** (needed to create releases).

## Making a release

1. Update `CHANGELOG.md`: move items from **[Unreleased]** into a new section `## [x.y.z] - YYYY-MM-DD` and update the links at the bottom.
2. Update `<Version>` in `Directory.Build.props` (keeps local builds in sync).
3. Commit, then tag and push:

   ```powershell
   git tag v0.2.0
   git push origin main --tags
   ```

4. The workflow then:
   - builds and runs all tests,
   - publishes self-contained x64 and ARM64 builds,
   - creates portable ZIPs and Inno Setup installers,
   - writes `SHA256SUMS.txt`,
   - creates signed build-provenance attestations,
   - publishes the GitHub release with notes taken from `CHANGELOG.md` plus a checksum table,
   - uploads all files to VirusTotal and appends the scan links to the release notes.

Versions with a suffix (`v0.2.0-beta.1`) are published as **pre-releases**. *Run workflow* manually with a version number to create a **draft** release for testing.

## Local dry run

```powershell
./build/build.ps1 -Version 0.2.0
```

Produces the same files in `artifacts/release` (the installer only if Inno Setup 6 is installed).
