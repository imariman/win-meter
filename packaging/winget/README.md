# winget package

These manifests let people install WinMeter with `winget install imariman.WinMeter`.

> [!NOTE]
> The package is not in the winget repository yet. Until [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) accepts it, `winget install imariman.WinMeter` finds nothing.

```text
packaging/winget/
├── manifests/i/imariman/WinMeter/<version>/   Latest release, same path as in microsoft/winget-pkgs
│   ├── imariman.WinMeter.yaml                     Version manifest
│   ├── imariman.WinMeter.installer.yaml           Portable x64 WinMeter.exe, its SHA256, the `winmeter` command
│   └── imariman.WinMeter.locale.en-US.yaml        Name, publisher, license, descriptions, tags, release notes link
└── Update-WingetManifest.ps1                  Writes the manifests for a new release
```

Only the latest version is kept here, in a folder named after it. winget-pkgs keeps every version that was submitted.

The package is `portable`: winget downloads the release's `WinMeter.exe`, checks its SHA256, keeps it as `winmeter.exe` under `%LOCALAPPDATA%\Microsoft\WinGet\Packages`, and adds a `winmeter` command to `PATH`. Nothing runs as administrator. `winget uninstall imariman.WinMeter` removes both.

## Check the manifests

The commands below find the version folder themselves, so they work for whichever version is kept here. Run them from the repository root:

```powershell
$manifest = (Get-ChildItem packaging\winget\manifests\i\imariman\WinMeter -Directory).FullName
winget validate --manifest $manifest
```

To try an install from these files before winget-pkgs has them, winget needs the `LocalManifestFiles` setting. Turning it on needs an elevated terminal and changes a machine-wide winget setting, so turn it off again afterwards:

```powershell
winget settings --enable LocalManifestFiles
winget install --manifest $manifest
winmeter --once
winget uninstall --manifest $manifest
winget settings --disable LocalManifestFiles
```

The install downloads `WinMeter.exe` (about 69 MB) from the GitHub release, which adds one to the release's download count.

## Sign in to wingetcreate

Submitting uses the Windows Package Manager Manifest Creator. Set it up once:

```powershell
winget install Microsoft.WingetCreate
wingetcreate token --store
```

`wingetcreate token --store` opens a GitHub sign-in in the browser and keeps the token in wingetcreate's cache, so later commands need no `--token`. Avoid passing `--token <github-token>` on the command line: it stays in the shell history.

## First submission

Done once, by hand. It forks microsoft/winget-pkgs under your GitHub account and opens a pull request there.

1. Submit the version folder:

   ```powershell
   $manifest = (Get-ChildItem packaging\winget\manifests\i\imariman\WinMeter -Directory).FullName
   wingetcreate submit $manifest
   ```

   Or fork microsoft/winget-pkgs yourself, copy the folder to `manifests/i/imariman/WinMeter/<version>/`, and open the pull request.
2. Wait for the winget-pkgs checks and a moderator to merge it. Answer any comments on the pull request.
3. Once `winget search imariman.WinMeter` finds the package, remove the *pending* note from the winget section of the main [README](../../README.md) and from this file.

## Each release

The example is 0.4.0. Use the version you are releasing.

1. Release as usual: bump `<Version>` in `src/WinMeter/WinMeter.csproj`, merge, and push the `v0.4.0` tag. Wait until the [release workflow](../../.github/workflows/release.yml) has attached `WinMeter.exe` to the release.
2. Write the manifests for the new version:

   ```powershell
   .\packaging\winget\Update-WingetManifest.ps1 -Version 0.4.0
   ```

   The script replaces the folder of the previous version with `0.4.0` and updates `PackageVersion`, `InstallerUrl`, `InstallerSha256`, `ReleaseNotesUrl`, and `ReleaseDate`. It reads the SHA256 that GitHub shows for the release asset, so it downloads nothing. Pass `-InstallerPath <path to WinMeter.exe>` to hash a local copy of the released file instead. `ReleaseDate` is always the date GitHub published the release.

   The release workflow writes the same files from the executable it just published and keeps them with the workflow run, as the `winget-manifests-v0.4.0` artifact. It does not submit them anywhere. Tags that are not a version, such as `v2` or `vnext`, skip this.
3. If the release adds a feature worth naming, update `ShortDescription`, `Description`, or `Tags` in `imariman.WinMeter.locale.en-US.yaml`.
4. Check them:

   ```powershell
   winget validate --manifest packaging\winget\manifests\i\imariman\WinMeter\0.4.0
   ```

5. Commit the change in a small `chore:` pull request to `master`.
6. Submit the new version to winget-pkgs. This opens a pull request under your GitHub account, so it stays a manual step:

   ```powershell
   wingetcreate submit packaging\winget\manifests\i\imariman\WinMeter\0.4.0
   ```

   Once the package is in winget-pkgs, `wingetcreate update` can also write the next version from the one already there. Leave out `--submit` so it only writes the files for you to look at:

   ```powershell
   wingetcreate update imariman.WinMeter --version 0.4.0 --urls https://github.com/imariman/win-meter/releases/download/v0.4.0/WinMeter.exe --out $env:TEMP\winmeter-winget
   ```

   `wingetcreate update` downloads the installer to hash it, which counts as one download of the release. The manifests in this folder stay the source, so copy any change back here.
