# Portable release verification

Run this from the repository root on Windows after [publishing the portable build](../../docs/PACKAGING.md).
The verifier needs the ZIP, its SHA-256 file, the launch folder and the corresponding
source checkout. By default it uses a local HTTP handler for release discovery and downloads.
It never uploads artifacts or starts SoundType.

```powershell
.\.tools\dotnet\dotnet.exe run --project tools/SoundType.ReleaseVerifier -- --install
```

The default expected version comes from `SoundType.App.csproj`. For a build made
with an explicit version override, add the matching `--version 1.2.0` after `--`.

1. The production updater discovers the simulated release, verifies the checksum,
   checks the archive and assembly version, then extracts the payload.
2. The verifier compares the staged files to the launch folder and the source
   audio and artwork. It checks the launcher binding, every embedded app icon
   frame, the release documents and the embedded PowerShell helper.
3. With `--install`, the verified helper runs twice in disposable installation
   folders. A forced failure at the executable replacement checks rollback.
   A second run checks every upgraded file. Both runs check the 30-second
   preflight deadline, explicit handoff and preservation of custom files.

Omit `--install` for package checks alone. Temporary files live in a unique
directory under `artifacts/release-verifier` and are removed on completion.
Exit code 0 means all requested checks passed.

The rehearsal uses the candidate's helper and a simulated previous installation.
An older installed app uses its own embedded helper. Check that specific migration,
the progress window and restart separately when needed. See [update QA](../../docs/UPDATE_QA.md).

## Check the published release

Run this against the exact archive and launch folder used for publication while the version is marked Latest.

```powershell
.\.tools\dotnet\dotnet.exe run --project tools/SoundType.ReleaseVerifier -- --live
```

The updater contacts GitHub, checks that older versions see the update and the current version does not, and downloads the ZIP and checksum. The verifier compares the downloaded archive and extracted files to the local release. Live mode cannot be combined with `--install`.
