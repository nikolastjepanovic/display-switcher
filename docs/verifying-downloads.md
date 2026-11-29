# Verifying downloads

Every release is built automatically by [GitHub Actions](../.github/workflows/release.yml) from the tagged source code — nobody uploads files by hand. You can check three things before running a download.

## 1. SHA256 checksum — "is this exactly the file that was published?"

Each release page lists the SHA256 hash of every file, and the same list is attached as `SHA256SUMS.txt`.

PowerShell:

```powershell
Get-FileHash .\DisplaySwitcher-0.1.0-win-x64-portable.zip -Algorithm SHA256
```

Command Prompt:

```bat
certutil -hashfile DisplaySwitcher-0.1.0-win-x64-portable.zip SHA256
```

The result must match the hash on the release page **exactly** (letter case does not matter). If it does not match, delete the file and download it again from the official release page only.

Check all files at once (run in the download folder, with `SHA256SUMS.txt` next to the files):

```powershell
Get-Content .\SHA256SUMS.txt | ForEach-Object {
    $hash, $file = $_ -split '\s+', 2
    if (Test-Path $file) {
        $ok = (Get-FileHash $file -Algorithm SHA256).Hash -eq $hash
        "{0}  {1}" -f ($(if ($ok) { 'OK  ' } else { 'FAIL' }), $file)
    }
}
```

## 2. Build provenance — "was this built from this repository?"

Releases carry a signed [artifact attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations) that proves the file was produced by this repository's release workflow. With the [GitHub CLI](https://cli.github.com/):

```powershell
gh attestation verify .\DisplaySwitcher-0.1.0-win-x64-portable.zip --repo nikolastjepanovic/display-switcher
```

A successful result shows the repository, the workflow and the commit the file was built from.

## 3. VirusTotal — "do antivirus engines flag it?"

Every executable and ZIP is uploaded to [VirusTotal](https://www.virustotal.com/) by the release workflow, and the links are added to the bottom of the release notes. You can also search VirusTotal for the SHA256 hash yourself.

> [!NOTE]
> Brand-new, unsigned programs occasionally get one or two generic "suspicious" results from machine-learning engines.
> That is common for small open projects. If a well-known engine reports a specific detection, please [open an issue](https://github.com/nikolastjepanovic/display-switcher/issues).

## Why is the app not code-signed?

A code-signing certificate costs money every year and requires a registered identity, which is not practical for a free hobby project. The checks above give the same guarantee that a file is genuine. Signing may be added later.
