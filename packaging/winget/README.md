# winget package

These manifests let people install WinMeter with `winget install imariman.WinMeter`.

> [!NOTE]
> The package is not in the winget repository yet. Until [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) accepts it, `winget install imariman.WinMeter` finds nothing.

```text
packaging/winget/
├── manifests/i/imariman/WinMeter/0.3.1/   Same path as in microsoft/winget-pkgs
│   ├── imariman.WinMeter.yaml                 Version manifest
│   ├── imariman.WinMeter.installer.yaml       Portable x64 WinMeter.exe, its SHA256, the `winmeter` command
│   └── imariman.WinMeter.locale.en-US.yaml    Name, publisher, license, descriptions, tags, release notes link
└── Update-WingetManifest.ps1              Writes the manifests for a new release
```

Only the latest version is kept here. winget-pkgs keeps every version that was submitted.

The package is `portable`: winget downloads the release's `WinMeter.exe`, checks its SHA256, keeps it as `winmeter.exe` under `%LOCALAPPDATA%\Microsoft\WinGet\Packages`, and adds a `winmeter` command to `PATH`. Nothing runs as administrator. `winget uninstall imariman.WinMeter` removes both.

## Check the manifests

```powershell
winget validate --manifest packaging\winget\manifests\i\imariman\WinMeter\0.3.1
```

To try an install from these files before winget-pkgs has them, winget needs the `LocalManifestFiles` setting. Turning it on needs an elevated terminal and changes a machine-wide winget setting, so turn it off again afterwards:

```powershell
winget settings --enable LocalManifestFiles
winget install --manifest packaging\winget\manifests\i\imariman\WinMeter\0.3.1
winmeter --once
winget uninstall --manifest packaging\winget\manifests\i\imariman\WinMeter\0.3.1
winget settings --disable LocalManifestFiles
```

The install downloads `WinMeter.exe` (about 69 MB) from the GitHub release, which adds one to the release's download count.

## First submission

Done once, by hand. It forks microsoft/winget-pkgs under your GitHub account and opens a pull request there.

1. Install the Windows Package Manager Manifest Creator: `winget install Microsoft.WingetCreate`.
2. Submit the folder:

   ```powershell
   wingetcreate submit --token <github-token> packaging\winget\manifests\i\imariman\WinMeter\0.3.1
   ```

   Or fork microsoft/winget-pkgs yourself, copy the folder to `manifests/i/imariman/WinMeter/0.3.1/`, and open the pull request.
3. Wait for the winget-pkgs checks and a moderator to merge it. Answer any comments on the pull request.
4. Once `winget search imariman.WinMeter` finds the package, remove the *pending* note from the winget section of the main [README](../../README.md) and from this file.

## Each release

The example is 0.4.0. Use the version you are releasing.

1. Release as usual: bump `<Version>` in `src/WinMeter/WinMeter.csproj`, merge, and push the `v0.4.0` tag. Wait until the [release workflow](../../.github/workflows/release.yml) has attached `WinMeter.exe` to the release.
2. Write the manifests for the new version:

   ```powershell
   .\packaging\winget\Update-WingetManifest.ps1 -Version 0.4.0
   ```

   The script replaces the `0.3.1` folder with `0.4.0` and updates `PackageVersion`, `InstallerUrl`, `InstallerSha256`, `ReleaseNotesUrl`, and `ReleaseDate`. It reads the SHA256 that GitHub shows for the release asset, so it downloads nothing. Pass `-InstallerPath <path to WinMeter.exe>` to hash a local copy of the released file instead.

   The release workflow writes the same files from the executable it just published and keeps them with the workflow run, as the `winget-manifests-v0.4.0` artifact. It does not submit them anywhere.
3. If the release adds a feature worth naming, update `ShortDescription`, `Description`, or `Tags` in `imariman.WinMeter.locale.en-US.yaml`.
4. Check them:

   ```powershell
   winget validate --manifest packaging\winget\manifests\i\imariman\WinMeter\0.4.0
   ```

5. Commit the change in a small `chore:` pull request to `master`.
6. Submit the new version to winget-pkgs. This opens a pull request under your GitHub account, so it stays a manual step:

   ```powershell
   wingetcreate submit --token <github-token> packaging\winget\manifests\i\imariman\WinMeter\0.4.0
   ```

   Once the package is in winget-pkgs, `wingetcreate update` can also write the next version from the one already there. Leave out `--submit` so it only writes the files for you to look at:

   ```powershell
   wingetcreate update imariman.WinMeter --version 0.4.0 --urls https://github.com/imariman/win-meter/releases/download/v0.4.0/WinMeter.exe --out $env:TEMP\winmeter-winget
   ```

   `wingetcreate update` downloads the installer to hash it, which counts as one download of the release. The manifests in this folder stay the source, so copy any change back here.
