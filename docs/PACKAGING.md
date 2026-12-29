# Packaging

SoundType ships as a self-contained portable Windows zip with an in-app portable updater. It does not produce an installer or MSIX package yet.

## Requirements

- Windows 10/11.
- .NET 10 SDK for building from source. End users do not need to install .NET when using the release zip.
- Use `.\.tools\dotnet\dotnet.exe` when a local SDK is available, or `dotnet` from `PATH`.

## Build

```powershell
.\.tools\dotnet\dotnet.exe build .\SoundType.sln -c Release
```

Or, with `dotnet` on `PATH`:

```powershell
dotnet build .\SoundType.sln -c Release
```

## Test

```powershell
.\.tools\dotnet\dotnet.exe test .\SoundType.sln
```

Or, with `dotnet` on `PATH`:

```powershell
dotnet test .\SoundType.sln
```

## Verify the packaged app

After publishing, run the offline release verifier from the repository root. Its full instructions are in `tools/SoundType.ReleaseVerifier/README.md` in the source tree.

```powershell
.\.tools\dotnet\dotnet.exe run --project tools/SoundType.ReleaseVerifier -- --install
```

This checks the staged ZIP against the launch folder, validates all icon frames and embedded update code, and exercises upgrade and rollback in disposable folders. The packaged `Documentation/README.md` comes from `docs/PORTABLE_README.md` in the source tree. The Windows build workflow runs the verifier before uploading an artifact.

## Publish Portable Zip

If the local portable build is running, choose **Exit** from its tray menu first. The script checks for that running copy before clearing the output folder.

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\publish-portable.ps1
```

The script defaults to `Release` and `win-x64`. Override them when needed:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\publish-portable.ps1 -Configuration Debug -Runtime win-x64
```

The script publishes `src\SoundType.App\SoundType.App.csproj` as a self-contained Windows x64 app to:

```text
artifacts\publish\SoundType
```

For local smoke testing and debugging without extracting the zip, run:

```text
artifacts\publish\SoundType\SoundType.exe
```

It then creates the portable archive and checksum:

```text
artifacts\SoundType-win-x64-Release-portable.zip
artifacts\SoundType-win-x64-Release-portable.sha256
```

The extracted folder has one file at the top level, so the app is easy to find:

```text
SoundType/
  SoundType.exe
  App/             Assemblies, .NET runtime and native dependencies
  Assets/          Built-in packs, sounds and artwork
  Documentation/   README, source license, privacy, packaging and notices
```

Extract the entire zip, keep these folders together, and double-click `SoundType.exe`.
No .NET installation is needed. The executable is the SDK's native apphost, bound
to `App/Runtime-<build hash>/SoundType.dll`; it runs the app directly without a second launcher process.
The runtime loads from its build folder inside `App`, and resource paths resolve from the release root
independently of the current working directory. Source builds retain their usual
flat output layout.

The SDK's `CreateAppHost` task builds the root executable after publishing. This
uses the runtime's supported relative managed-assembly path (see the
[.NET apphost implementation](https://github.com/dotnet/runtime/blob/v10.0.12/src/native/corehost/corehost.cpp)).

## Portable Packaging Notes

This package is a portable folder zip only. Users extract the archive and run `SoundType.exe`. SoundType can detect newer GitHub releases that include the portable zip and replace its portable folder after the app exits. A signed installer, MSIX package, and desktop shortcuts are future release work. Because SoundType uses a local keyboard hook, public releases should be distributed with the SHA-256 checksum and signed when a signing certificate is available.

The current updater accepts both flat and organized packages. When moving a flat
installation to the organized layout, it backs up and removes old files identified
by the new runtime paths and old dependency manifest. Unlisted custom files and
custom packs are preserved, and a failed installation rolls back both replaced
and removed files. Builds with the older flat-only package validator need a fresh
extraction to adopt this layout (or an intermediate flat build containing the
updated validator).

## Upgrading from 1.1.0

Version 1.1.0 gives its update helper 30 seconds to check the destination before SoundType exits. A slow drive or a synced temporary directory can exceed that limit. If the check times out, the existing installation stays in place. Retry when the disk is quiet or use the manual upgrade steps below.

1. Use **Tray menu → Exit**. Keep a backup of the current folder.
2. Extract the entire new ZIP into a fresh folder. Copy any custom pack folders into `Assets\packs` before the first launch. Use the new versions of the bundled packs.
3. Run the new `SoundType.exe`. Settings stay in `%APPDATA%\SoundType`. If the executable moved and you use **Start with Windows**, turn that option off and back on to update its path.

## Publishing An Update

Use a higher numeric version for each release, and use the same version in the
build and GitHub tag. Use the repository packaging script with the intended version.

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\publish-portable.ps1 -Version 1.2.0
```

Attach both `SoundType-win-x64-Release-portable.zip` and
`SoundType-win-x64-Release-portable.sha256` to that GitHub release. Publish it as
a stable release and mark it Latest; a draft, prerelease, or bare Git tag is not
offered by the stable update checker. The checker reads GitHub's
[`releases/latest` endpoint](https://docs.github.com/en/rest/releases/releases#get-the-latest-release).
An incomplete newer release shows that it is being prepared, rather than
incorrectly telling users they are up to date.

The app downloads with progress and cancellation, checks the SHA-256 checksum,
archive paths, and app assembly version, and probes destination directories
before it exits. It saves current settings, hands the install to a hidden helper,
backs up files, applies the update, and restarts. Successful updates remove the
temporary download and backup. Failed installs retain their backup and journal,
restore the previous files, and report the failure after reopening. Update outcome
files under `%LOCALAPPDATA%\SoundType\Updates` are isolated by installation path.
An install progress window stays visible while the main app is closed, and the
helper holds SoundType's instance mutex while replacing/restoring files so a
second app instance cannot run during installation.
Each new app build uses its own runtime folder. The helper keeps the previous
runtime intact, installs the complete new build, and atomically replaces the
root executable last. It then retires old runtime files. A failed commit keeps
the old executable and runtime usable; a later failure restores retired files
before restoring the old executable. This also avoids half-written assemblies
when someone launches the app during installation.

The already-published `v1.0` source does not include this automatic installer;
those users need a one-time manual download of a build containing the updater.
Subsequent releases can then install through the app.
