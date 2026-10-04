# Automatic Update Verification

Verified on Windows on 2026-10-03 before publishing the v1.1.0 release.

## Release discovery and download

- The live `M3RCU3Y/SoundType` latest-release API returned `v1.0` with the
  generated portable ZIP and checksum assets.
- The production checker, using an older simulated current version, resolved
  both assets. The production downloader fetched the actual GitHub files,
  verified their SHA-256 and assembly version, and staged the flat package.
- Tests cover newer/equal/older versions, drafts, prereleases, malformed
  responses, missing or mismatched assets, HTTP errors, damaged downloads,
  version mismatches, cancellation before/during download, and unsafe paths.
- The published `v1.0` source predates the automatic updater. Existing public
  users need a one-time manual upgrade to a build containing this feature.

## Installation and recovery

- Used the installer embedded in the rebuilt app, extracted from its assembly.
- Started from a disposable copy of the actual published flat `v1.0` package,
  under a path with spaces. The helper waited for explicit handoff and process
  exit, migrated to the organized folder layout, and restarted the app.
- All 1,339 installed release files matched the rebuilt package byte for byte.
  Extra custom files and pack-folder contents survived. The restarted app
  consumed its success outcome; the temporary download and backup were removed.
- A forced late copy failure restored all 1,339 original release files, including
  a file deliberately changed earlier in installation. Custom files survived;
  the failure outcome, backup and journal remained available.
- Unit tests additionally cover permission-denied directories, file/directory
  collisions, backup failure before mutation, flat-file retirement and rollback.
- The installation progress window and instance mutex are exercised by the
  packaged installer smoke test. A second launch during an organized update
  exits cleanly, while the updated app starts after the helper releases the mutex.

The earlier migration smoke tests used two builds reporting version `1.0.0`;
newer-release selection was tested separately using higher-version response fixtures. Future
releases must use matching numeric build versions and tags, and attach both
generated assets, as described in [PACKAGING.md](PACKAGING.md).

The final .NET 10 suite passes: 256 tests, including a regression that holds the
recovery journal open for reading while installation proceeds. Windows PowerShell
`Add-Content` previously failed when a reader was present; the installer now uses
UTF-8 `AppendAllText`, which shares reads. The regression failed before the fix
and passes after it; the failure path also verified successful rollback.

Disposable integration scripts
and outputs live under ignored `artifacts`, including `check-update-install.ps1`,
`check-update-rollback.ps1`, and `UpdateQa`.
